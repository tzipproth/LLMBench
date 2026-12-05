using System.Text.Json.Nodes;
using LLMBench.Cli;
using LLMBench.Core;
using LLMBench.Core.Runs;
using LLMBench.Core.Stats;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace LLMBench.Tests;

public sealed class InferenceOptionsTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("llmbench-inference-");

    [Theory]
    [InlineData("--temperature", "0")]
    [InlineData("--thinking", "on")]
    [InlineData("--reasoning-effort", "high")]
    [InlineData("--extra", "{}")]
    public void Server_defaults_rejects_explicit_overrides(string flag, string value)
    {
        var error = Assert.Throws<UsageException>(() => Definition(flag, value, "--server-defaults"));
        Assert.Contains(flag, error.Message);
        Assert.Contains("--server-defaults", error.Message);
    }

    [Fact]
    public void Conflicting_thinking_and_effort_are_rejected()
    {
        var def = Definition("--thinking", "off", "--reasoning-effort", "high");
        Assert.Contains(def.CheckInference(), p => p.Contains("--thinking off conflicts with --reasoning-effort high"));
    }

    [Fact]
    public async Task Legacy_run_sends_the_same_sampling_and_thinking_requests()
    {
        await using var server = await FakeServer.Start();
        await Run(server, Definition());

        var requests = server.ChatRequests;
        Assert.Equal(4, requests.Count);
        Assert.False(requests[0]["cache_prompt"]!.GetValue<bool>());
        Assert.Equal(0.0, requests[0]["temperature"]!.GetValue<double>());
        Assert.Equal(0.95, requests[0]["top_p"]!.GetValue<double>());
        Assert.Equal(42, requests[0]["seed"]!.GetValue<int>());
        Assert.Equal(7000, requests[0]["max_tokens"]!.GetValue<int>());
        Assert.True(ThinkingEnabled(requests[1]));
        Assert.False(ThinkingEnabled(requests[2]));
        Assert.All(requests, r =>
        {
            Assert.False(r.ContainsKey("reasoning_effort"));
            Assert.False(r["chat_template_kwargs"]!.AsObject().ContainsKey("reasoning_effort"));
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Server_defaults_uses_an_allowlist_for_warmup_and_items(bool propsAvailable)
    {
        await using var server = await FakeServer.Start();
        server.PropsAvailable = propsAvailable;
        var def = Definition("--server-defaults", "--max-tokens", "456");
        def.ExtraRequest = Json.ParseObject("""{"cache_prompt":false,"frequency_penalty":0,"reasoning_budget_tokens":12,"chat_template_kwargs":{"reasoning_effort":"high"}}""");
        var results = await Run(server, def);

        Assert.Equal(2, server.ChatRequests.Count);
        Assert.All(server.ChatRequests, r =>
        {
            Assert.Equal(new[] { "max_tokens", "messages", "model", "stream" }, r.Select(p => p.Key).Order(StringComparer.Ordinal));
            Assert.Equal(456, r["max_tokens"]!.GetValue<int>());
        });
        var header = results.Header!;
        Assert.Equal("skipped", header.ThinkingProbe?.Status);
        Assert.Null(header.ThinkingVerified);
        Assert.Equal(propsAvailable, header.ServerProps != null);
        Assert.True(JsonNode.DeepEquals(server.ChatRequests[0], header.Warmup?.Request));
        Assert.True(JsonNode.DeepEquals(server.ChatRequests[1], Assert.Single(results.Items).Request));
        if (propsAvailable)
        {
            Assert.Equal("[redacted]", header.ServerProps?["api_key"]?.ToString());
            Assert.Equal("1", header.ServerProps?["default_generation_settings"]?["params"]?["temperature"]?.ToString());
        }
        else Assert.Contains(header.Warnings, w => w.Contains("/props"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Native_effort_sends_compatible_Qwen_requests(bool skipProbe)
    {
        await using var server = await FakeServer.Start();
        var def = skipProbe ? Definition("--thinking", "on", "--reasoning-effort", "high", "--no-thinking-probe")
            : Definition("--thinking", "on", "--reasoning-effort", "high");
        var results = await Run(server, def);
        var requests = server.ChatRequests;

        Assert.Equal(skipProbe ? 2 : 4, requests.Count);
        foreach (var request in requests.Where(r => ThinkingEnabled(r)))
        {
            Assert.Equal("high", request["chat_template_kwargs"]?["reasoning_effort"]?.ToString());
            Assert.False(request.ContainsKey("reasoning_effort"));
        }
        if (skipProbe)
        {
            Assert.Equal("skipped", results.Header?.ThinkingProbe?.Status);
            Assert.Null(results.Header?.ThinkingVerified);
        }
        else
        {
            var off = Assert.Single(requests, r => !ThinkingEnabled(r));
            Assert.Equal("off", off["chat_template_kwargs"]?["reasoning_effort"]?.ToString());
            Assert.True(results.Header?.ThinkingProbe?.RequestedModeVerified);
            Assert.True(results.Header?.ThinkingProbe?.SwitchVerified);
        }
    }

    [Fact]
    public async Task Failed_off_request_does_not_invalidate_observed_on_reasoning()
    {
        await using var server = await FakeServer.Start();
        server.InheritedEffort = "high";
        var results = await Run(server, Definition("--thinking", "on"));
        var probe = results.Header?.ThinkingProbe;
        Assert.Equal("partial", probe?.Status);
        Assert.True(probe?.OnThinks);
        Assert.True(probe?.RequestedModeVerified);
        Assert.Null(probe?.SwitchVerified);
        Assert.Contains("HTTP 500", probe?.OffError);
    }

    [Fact]
    public async Task Explicit_off_selects_a_known_on_level_for_the_counterprobe_only()
    {
        await using var server = await FakeServer.Start();
        var results = await Run(server, Definition("--reasoning-effort", "off"));
        Assert.Equal(4, server.ChatRequests.Count);
        Assert.Equal("high", results.Header?.ThinkingProbe?.OnRequest?["chat_template_kwargs"]?["reasoning_effort"]?.ToString());
        Assert.False(ThinkingEnabled(server.ChatRequests[3]));
        Assert.Equal("off", server.ChatRequests[3]["chat_template_kwargs"]?["reasoning_effort"]?.ToString());
        Assert.True(results.Header?.ThinkingProbe?.SwitchVerified);
    }

    [Fact]
    public void Compare_distinguishes_reported_defaults_from_request_settings()
    {
        var controlled = Definition("--thinking", "on", "--reasoning-effort", "low");
        var inherited = Definition("--server-defaults");
        var settings = Json.ParseObject("""{"default_generation_settings":{"params":{"temperature":1}}}""");
        var diff = ParameterDiff.Diff(controlled, new RunHeader(), inherited, new RunHeader { ServerProps = settings });
        Assert.Contains(diff, d => d.Name == "serverDefaults" && d.B == "true");
        Assert.Contains(diff, d => d.Name == "reasoningEffort" && d.B == null);
        Assert.Contains(diff, d => d.Name == "temperature" && d.A == "0" && d.B == null);
        Assert.Contains(diff, d => d.Name == "server.defaults.temperature" && d.A == null && d.B == "1");
    }

    [Fact]
    public async Task Without_template_metadata_effort_uses_the_API_field_and_skips_the_unknown_counterprobe()
    {
        await using var server = await FakeServer.Start();
        server.PropsAvailable = false;
        var results = await Run(server, Definition("--reasoning-effort", "high"));
        Assert.Equal(3, server.ChatRequests.Count);
        Assert.All(server.ChatRequests, r =>
        {
            Assert.Equal("high", r["reasoning_effort"]?.ToString());
            Assert.False(r.ContainsKey("chat_template_kwargs"));
        });
        Assert.Null(results.Header?.ThinkingProbe?.SwitchVerified);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Resume_reuses_the_saved_request_settings_and_refuses_changed_server_defaults(bool serverDefaults)
    {
        await using var server = await FakeServer.Start();
        var def = serverDefaults ? Definition("--server-defaults") : Definition("--thinking", "on", "--reasoning-effort", "high", "--no-thinking-probe");
        def.Repetitions = 4;
        server.FailAfter = 2; // Warm-up and the first benchmark item succeed.
        var results = await Run(server, def, expectComplete: false);
        Assert.True(results.Summary?.Aborted);

        var (ws, runner) = OpenWorkspace();
        var stored = ws.Runs.Load(def.Name);
        var plan = runner.Prepare(stored);
        Assert.Equal((1, 3, false), runner.PreviewResume(stored, plan));
        server.Props["reasoning_effort"] = "medium";
        var error = await Assert.ThrowsAsync<BenchException>(() => runner.ResumeAsync(stored, plan, null, CancellationToken.None));
        Assert.Contains("reasoning_effort", error.Message);
        server.Props.Remove("reasoning_effort");

        server.FailAfter = int.MaxValue;
        int previous = server.ChatRequests.Count;
        var summary = await runner.ResumeAsync(stored, plan, null, CancellationToken.None);
        Assert.True(summary.Completed);
        var resumedRequests = server.ChatRequests.Skip(previous).ToList();
        Assert.True(JsonNode.DeepEquals(server.ChatRequests[0], resumedRequests[0]));
        Assert.True(JsonNode.DeepEquals(server.ChatRequests[2], resumedRequests[1]));
        var resumed = RunResults.Load(ws.Runs.ResultsPath(def.Name));
        Assert.True(JsonNode.DeepEquals(results.Items[0].Request, resumed.Items[0].Request));
    }

    private static RunDefinition Definition(params string[] args)
    {
        var def = new RunDefinition { Name = "inference", Model = "test-model", Limit = 1, Variants = ["mcq"] };
        RunOptions.Apply(def, Args.Parse(args));
        return def;
    }

    private static bool ThinkingEnabled(JsonObject request) =>
        request["chat_template_kwargs"]?["enable_thinking"]?.GetValue<bool>() == true;

    private (Workspace Ws, BenchRunner Runner) OpenWorkspace()
    {
        var ws = new Workspace(_temp.FullName);
        return (ws, new BenchRunner(ws));
    }

    private async Task<RunResults> Run(FakeServer server, RunDefinition def, bool expectComplete = true)
    {
        def.ServerUrl = server.Url;
        var source = Workspace.Find();
        _temp.CreateSubdirectory("catalogs");
        _temp.CreateSubdirectory("prompts");
        var (ws, runner) = OpenWorkspace();
        File.Copy(source.Resolve(def.CatalogFile), ws.Resolve(def.CatalogFile));
        File.Copy(source.Resolve(def.SystemPromptFile!), ws.Resolve(def.SystemPromptFile!));
        var summary = await runner.RunAsync(def, runner.Prepare(def), null, CancellationToken.None);
        Assert.Equal(expectComplete, summary.Completed);
        return RunResults.Load(ws.Runs.ResultsPath(def.Name));
    }

    public void Dispose() => _temp.Delete(recursive: true);

    private sealed class FakeServer(WebApplication app) : IAsyncDisposable
    {
        public string Url => app.Urls.Single();
        public bool PropsAvailable { get; set; } = true;
        public string? InheritedEffort { get; set; }
        public int FailAfter { get; set; } = int.MaxValue;
        public List<JsonObject> ChatRequests { get; } = [];
        public JsonObject Props { get; } = Json.ParseObject("""
            {
                "model_alias": "test-model",
                "model_path": "test.gguf",
                "build_info": "test-build",
                "chat_template": "{% if reasoning_effort in ['off', 'high'] %}{% endif %}",
                "default_generation_settings": { "n_ctx": 8192, "params": { "temperature": 1 } },
                "api_key": "test-secret"
            }
            """);

        public static async Task<FakeServer> Start()
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            var app = builder.Build();
            var server = new FakeServer(app);
            app.MapGet("/health", () => Results.Json(new { status = "ok" }));
            app.MapGet("/props", () => server.PropsAvailable ? Results.Json(server.Props) : Results.NotFound());
            app.MapPost("/v1/chat/completions", server.Chat);
            await app.StartAsync();
            return server;
        }

        private async Task<IResult> Chat(HttpRequest request)
        {
            var body = (await JsonNode.ParseAsync(request.Body))!.AsObject();
            ChatRequests.Add(body);
            if (ChatRequests.Count > FailAfter) return Results.StatusCode(503);

            var kwargs = body["chat_template_kwargs"];
            string? effort = (kwargs?["reasoning_effort"] ?? body["reasoning_effort"])?.ToString() ?? InheritedEffort;
            if (kwargs?["enable_thinking"]?.GetValue<bool>() == false && effort == "high")
                return Results.Text("Conflicting thinking settings", statusCode: 500);

            string? reasoning = ThinkingEnabled(body) || effort == "high" ? "Reasoned answer." : null;
            return Results.Json(new
            {
                choices = new[] { new { message = new { content = "Final Answer: A", reasoning_content = reasoning }, finish_reason = "stop" } },
                usage = new { prompt_tokens = 10, completion_tokens = 20 }
            });
        }

        public ValueTask DisposeAsync() => app.DisposeAsync();
    }
}
