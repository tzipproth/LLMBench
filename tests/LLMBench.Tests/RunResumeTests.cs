using LLMBench.Core;
using LLMBench.Core.Llama;
using LLMBench.Core.Runs;
using LLMBench.Core.Scoring;

namespace LLMBench.Tests;

public sealed class RunResumeTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("llmbench-resume-");
    private readonly RunDefinition _def = new() { Name = "interrupted", Model = "test-model", Limit = 5 };
    private readonly Workspace _ws;
    private readonly BenchRunner _runner;
    private readonly RunPlan _plan;
    private string Results => _ws.Runs.ResultsPath(_def.Name);

    public RunResumeTests()
    {
        var source = Workspace.Find();
        _temp.CreateSubdirectory("catalogs");
        _temp.CreateSubdirectory("prompts");
        _ws = new Workspace(_temp.FullName);
        File.Copy(source.Resolve(_def.CatalogFile), _ws.Resolve(_def.CatalogFile));
        File.Copy(source.Resolve(_def.SystemPromptFile!), _ws.Resolve(_def.SystemPromptFile!));
        _ws.Runs.Save(_def);
        _runner = new BenchRunner(_ws);
        _plan = _runner.Prepare(_def);
    }

    public void Dispose() => _temp.Delete(recursive: true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Finds_checkpoint_after_scored_answers_and_retries_only_trailing_errors(bool torn)
    {
        using (var writer = StartLog())
        {
            writer.Write(Item(0, ItemStatus.Correct));
            writer.Write(Item(1, ItemStatus.Error));
            writer.Write(Item(2, ItemStatus.Incorrect));
            writer.Write(Item(3, ItemStatus.Truncated));
            writer.Write(Item(4, ItemStatus.Error));
            writer.Write(Item(5, ItemStatus.Error));
            if (!torn) writer.Write(new RunSummary { Aborted = true });
        }
        if (torn)
        {
            using var stream = File.Open(Results, FileMode.Append, FileAccess.Write);
            stream.Write("{\"type\":\"item\",\"content\":\""u8);
            stream.WriteByte(0xC3); // power loss in the middle of a UTF-8 character
        }

        var original = File.ReadAllBytes(Results);
        Assert.Equal((4, 2, torn), _runner.PreviewResume(_def, _plan));
        Assert.Equal(original, File.ReadAllBytes(Results));
    }

    [Fact]
    public void Keeps_a_complete_final_record_without_a_line_ending()
    {
        using (var writer = StartLog()) writer.Write(Item(0, ItemStatus.Invalid));
        File.WriteAllText(Results, File.ReadAllText(Results).TrimEnd('\r', '\n'));

        Assert.Equal((1, 0, false), _runner.PreviewResume(_def, _plan));
    }

    [Fact]
    public void Refuses_corruption_in_the_middle()
    {
        using (var writer = StartLog())
        {
            writer.Write(Item(0, ItemStatus.Correct));
            writer.Write(Item(1, ItemStatus.Correct));
        }
        var lines = File.ReadAllLines(Results);
        File.WriteAllLines(Results, [lines[0], "{", lines[2]]);

        var error = Assert.Throws<BenchException>(() => _runner.PreviewResume(_def, _plan));
        Assert.Contains("unreadable JSON before the end", error.Message);
    }

    [Fact]
    public void Refuses_changed_run_settings()
    {
        using (var writer = StartLog()) writer.Write(Item(0, ItemStatus.Correct));
        _def.Temperature = 1;
        var plan = _runner.Prepare(_def);

        var error = Assert.Throws<BenchException>(() => _runner.PreviewResume(_def, plan));
        Assert.Contains("differs from the original run definition", error.Message);
    }

    private ResultWriter StartLog()
    {
        var writer = new ResultWriter(Results);
        writer.Write(new RunHeader
        {
            RunName = _def.Name, Definition = _def, CatalogSha256 = _plan.Catalog.Sha256,
            PlannedItems = _plan.Items.Count, QuestionSetHash = QuestionSet.FromPlan(_plan).Hash, SystemPrompt = _plan.SystemPrompt,
        });
        return writer;
    }

    private ItemRecord Item(int index, ItemStatus status)
    {
        var item = _plan.Items[index];
        return new ItemRecord
        {
            Index = item.Index, QuestionId = item.Question.Id, VariantId = item.Variant.Id,
            Repetition = item.Repetition, Seed = item.Seed, DisplayedOptions = item.DisplayedOptions,
            SystemMessage = item.SystemMessage, UserMessage = item.UserMessage, Expected = item.Expected,
            Status = status, Request = RequestBuilder.Build(_def, item.SystemMessage, item.UserMessage, item.Seed),
        };
    }
}
