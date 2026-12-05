using System.Text.Json;
using System.Text.Json.Nodes;
using LLMBench.Core.Llama;
using LLMBench.Core.Scoring;

namespace LLMBench.Core.Runs;

/// <summary>Validates an interrupted run and locates the byte boundary after its last retained record.</summary>
internal sealed record RunCheckpoint(RunHeader Header, List<ItemRecord> Items, int End, bool EndsWithNewline, int TrailingErrors, bool PartialTail)
{
    private static readonly string[] InferenceProps =
        ["default_generation_settings", "chat_template", "chat_template_caps", "chat_template_tool_use", "chat_template_kwargs",
         "default_chat_template_kwargs", "generation_settings", "sampling", "enable_thinking", "reasoning", "reasoning_effort",
         "reasoning_format", "reasoning_budget", "reasoning_budget_tokens", "model_config", "model_metadata"];

    public static string? DifferentInferenceProperty(JsonObject original, JsonObject current) =>
        InferenceProps.FirstOrDefault(key => !JsonNode.DeepEquals(original[key], current[key]));

    public static RunCheckpoint Load(Workspace ws, FileStream stream, RunDefinition def, RunPlan plan)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var data = buffer.GetBuffer().AsMemory(0, (int)buffer.Length);
        RunHeader? header = null;
        RunSummary? summary = null;
        var items = new List<ItemRecord>();
        bool partialTail = false;
        int keepEnd = 0, keepCount = 0;
        int offset = data.Span.StartsWith("\uFEFF"u8) ? 3 : 0;

        while (offset < data.Length)
        {
            int newline = data.Span[offset..].IndexOf((byte)'\n');
            int end = newline < 0 ? data.Length : offset + newline + 1;
            var line = data[offset..end];
            offset = end;
            if (line.Span.IndexOfAnyExcept(" \t\r\n"u8) < 0) continue;
            if (summary != null) throw new BenchException("Cannot resume: data follows the run summary.");

            try
            {
                using var doc = JsonDocument.Parse(line);
                var row = doc.RootElement;
                if (row.ValueKind != JsonValueKind.Object || !row.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String)
                    throw new BenchException("Cannot resume: unexpected record in the run log.");
                switch (type.GetString())
                {
                    case "run" when header == null:
                        header = row.Deserialize<RunHeader>(Json.Compact)!;
                        if (header.TruncationRetry != null)
                            throw new BenchException("Cannot resume a result assembled from existing runs. Use its source runs.");
                        CheckPlan(ws, header, def, plan);
                        keepEnd = end;
                        break;
                    case "item" when header != null:
                        var item = row.Deserialize<ItemRecord>(Json.Compact)!;
                        CheckItem(item, row, def, plan, items.Count, header.VisionAvailable == true, header.ReasoningEffortInTemplate == true);
                        items.Add(item);
                        if (item.Status != ItemStatus.Error) (keepEnd, keepCount) = (end, items.Count);
                        break;
                    case "summary" when header != null:
                        summary = row.Deserialize<RunSummary>(Json.Compact)!;
                        break;
                    default:
                        throw new BenchException("Cannot resume: unexpected record order in the run log.");
                }
            }
            catch (JsonException)
            {
                if (header != null && data.Span[end..].IndexOfAnyExcept(" \t\r\n"u8) < 0)
                {
                    partialTail = true;
                    break;
                }
                throw new BenchException("Cannot resume: unreadable JSON before the end of the run log.");
            }
        }

        if (header == null) throw new BenchException("Cannot resume: the run log has no intact header.");
        int errors = items.Count - keepCount;
        if (summary is { Completed: true } && errors == 0)
            throw new BenchException($"Run '{def.Name}' is already completed.");
        items.RemoveRange(keepCount, errors);
        return new RunCheckpoint(header, items, keepEnd, data.Span[keepEnd - 1] == (byte)'\n', errors, partialTail);
    }

    private static void CheckPlan(Workspace ws, RunHeader header, RunDefinition def, RunPlan plan)
    {
        if (header.RunName != def.Name || !JsonNode.DeepEquals(JsonSerializer.SerializeToNode(header.Definition, Json.Compact),
                                                               JsonSerializer.SerializeToNode(def, Json.Compact)))
            throw new BenchException("Cannot resume: run.json differs from the original run definition.");
        if (header.PlannedItems != plan.Items.Count ||
            (!string.IsNullOrEmpty(header.QuestionSetHash) && header.QuestionSetHash != QuestionSet.FromPlan(plan).Hash))
            throw new BenchException("Cannot resume: the question set or planned item count has changed.");
        if (header.CatalogSha256 != plan.Catalog.Sha256)
        {
            // A Git checkout on another OS can change line endings without changing the catalog.
            var lf = File.ReadAllText(ws.Resolve(def.CatalogFile)).Replace("\r\n", "\n");
            if (header.CatalogSha256 != Json.Sha256(lf) && header.CatalogSha256 != Json.Sha256(lf.Replace("\n", "\r\n")))
                throw new BenchException("Cannot resume: the catalog differs from the original run.");
        }
        if (header.SystemPrompt != plan.SystemPrompt)
            throw new BenchException("Cannot resume: the system prompt has changed.");
    }

    private static void CheckItem(ItemRecord item, JsonElement row, RunDefinition def, RunPlan plan, int index, bool vision, bool effortInTemplate)
    {
        if (item.Index != index || index >= plan.Items.Count || !row.TryGetProperty("status", out _) || !Enum.IsDefined(item.Status))
            throw new BenchException($"Cannot resume: invalid result at index {index}.");
        var expected = plan.Items[index];
        if (item.Key != expected.Key || item.Repetition != expected.Repetition || item.Seed != expected.Seed ||
            item.SystemMessage != expected.SystemMessage || item.UserMessage != expected.UserMessage || item.Expected != expected.Expected ||
            item.Image != expected.Variant.Image || !item.DisplayedOptions.SequenceEqual(expected.DisplayedOptions))
            throw new BenchException($"Cannot resume: the saved result at index {index} does not match the question plan.");

        if (item.Status == ItemStatus.Skipped && item.Image != null && !vision) return;
        if (item.Request is not JsonObject request ||
            (item.Image == null && !JsonNode.DeepEquals(request, RequestBuilder.Build(def, expected.SystemMessage, expected.UserMessage,
                                                                                      expected.Seed, effortInTemplate: effortInTemplate))))
            throw new BenchException($"Cannot resume: the saved request at index {index} does not match the question plan.");
    }

    public void CheckServer(RunHeader current)
    {
        if (Header.ModelPath is not { Length: > 0 } || Header.ServerProps is not JsonObject original || current.ServerProps is not JsonObject props)
            throw new BenchException("Cannot resume: server model and settings could not be verified via /props.");
        if (Header.ModelAlias != current.ModelAlias || Header.ModelPath != current.ModelPath ||
            Header.ContextSize != current.ContextSize || Header.VisionAvailable != current.VisionAvailable)
            throw new BenchException("Cannot resume: the server model, context size or vision support differs from the original run.");
        foreach (var key in new[] { "build_info", "model_ftype", "total_slots", "chat_template", "chat_template_caps", "default_generation_settings" })
            if (!JsonNode.DeepEquals(original[key], props[key]))
                throw new BenchException($"Cannot resume: the server reports different settings for '{key}'.");
        if (Header.ReasoningEffortInTemplate != current.ReasoningEffortInTemplate)
            throw new BenchException("Cannot resume: the server uses a different reasoning-effort request format.");
        if (Header.Definition.ServerDefaults && original["default_generation_settings"] is not JsonObject)
            throw new BenchException("Cannot resume: /props did not report the original generation defaults.");
        if ((Header.Definition.ServerDefaults || Header.Definition.ReasoningEffort != null) &&
            DifferentInferenceProperty(original, props) is { } changed)
            throw new BenchException($"Cannot resume: the server reports different settings for '{changed}'.");
    }
}
