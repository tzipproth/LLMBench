using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using LLMBench.Core.Runs;

namespace LLMBench.Core.Llama;

public sealed class ThinkingProbeResult
{
    /// <summary>True when the run's thinking setting is effective (off: no reasoning; on: reasoning).</summary>
    public bool Verified { get; set; }
    public string? Status { get; set; }
    public bool? RequestedModeVerified { get; set; }
    public bool? SwitchVerified { get; set; }
    public JsonObject? OnRequest { get; set; }
    public JsonObject? OffRequest { get; set; }
    public bool OnInferredFromTokenCount { get; set; }
    [JsonIgnore]
    public string Outcome => Status == "skipped" ? "skipped" : Verified ? "verified" : "NOT verified";
    public bool OnThinks { get; set; }
    public bool OffThinks { get; set; }
    public string Note { get; set; } = "";
    public int OnReasoningChars { get; set; }
    public int OffReasoningChars { get; set; }
    public int? OnCompletionTokens { get; set; }
    public int? OffCompletionTokens { get; set; }
    public bool OnThinkInContent { get; set; }
    public bool OffThinkInContent { get; set; }
    public string? OnError { get; set; }
    public string? OffError { get; set; }
    public double ElapsedSeconds { get; set; }
}

/// <summary>
/// Checks the requested thinking behavior and, when there are two comparable responses, the ON/OFF switch.
/// The returned reasoning cannot identify which native effort level was applied.
/// </summary>
public static class ThinkingProbe
{
    public const string Question =
        "How many times does the letter r occur in the word \"strawberry\"? End your reply with one line: Final Answer: <number>";

    public static async Task<ThinkingProbeResult> RunAsync(LlamaClient client, RunDefinition def, CancellationToken ct, JsonObject? props = null)
    {
        if (def.ServerDefaults || def.NoThinkingProbe)
            return new ThinkingProbeResult { Status = "skipped", Note = def.ServerDefaults ? "--server-defaults" : "--no-thinking-probe" };

        var timeout = TimeSpan.FromSeconds(Math.Max(def.TimeoutSeconds, 300));
        string? effort = def.ReasoningEffort;
        bool effortInTemplate = effort != null && ChatTemplateInfo.UsesTemplateEffort(props);
        bool wantedOff = effort != null ? ChatTemplateInfo.IsOffEffort(effort) : def.Thinking == "off";
        string? counterEffort = effortInTemplate ? ChatTemplateInfo.FindCounterEffort(props, off: !wantedOff) : null;
        var r = new ThinkingProbeResult();

        JsonObject Build(string mode, string? probeEffort)
        {
            var probe = def.Clone();
            probe.Thinking = mode;
            probe.ReasoningEffort = probeEffort;
            return RequestBuilder.Build(probe, null, Question, def.Seed, effortInTemplate: effortInTemplate);
        }

        if (effort == null)
        {
            r.OnRequest = Build("on", null);
            r.OffRequest = Build("off", null);
        }
        else if (wantedOff)
        {
            r.OffRequest = Build(def.Thinking, effort);
            if (counterEffort != null) r.OnRequest = Build("on", counterEffort);
        }
        else
        {
            r.OnRequest = Build(def.Thinking, effort);
            if (counterEffort != null) r.OffRequest = Build("off", counterEffort);
        }

        var resOn = r.OnRequest != null ? await client.ChatAsync(r.OnRequest, timeout, ct).ConfigureAwait(false) : null;
        var resOff = r.OffRequest != null ? await client.ChatAsync(r.OffRequest, timeout, ct).ConfigureAwait(false) : null;
        r.ElapsedSeconds = (resOn?.ElapsedSeconds ?? 0) + (resOff?.ElapsedSeconds ?? 0);
        r.OnError = resOn?.Error;
        r.OffError = resOff?.Error;
        r.OnReasoningChars = resOn?.ReasoningContent?.Length ?? 0;
        r.OffReasoningChars = resOff?.ReasoningContent?.Length ?? 0;
        r.OnCompletionTokens = resOn?.CompletionTokens;
        r.OffCompletionTokens = resOff?.CompletionTokens;
        r.OnThinkInContent = HasThink(resOn?.Content);
        r.OffThinkInContent = HasThink(resOff?.Content);

        bool onOk = resOn?.Success == true, offOk = resOff?.Success == true;
        r.OnThinks = r.OnReasoningChars > 0 || r.OnThinkInContent;
        r.OffThinks = r.OffReasoningChars > 0 || r.OffThinkInContent;
        int tOn = r.OnCompletionTokens ?? 0, tOff = r.OffCompletionTokens ?? 0;
        r.OnInferredFromTokenCount = onOk && offOk && !r.OnThinks && !r.OffThinks && tOn > 2 * tOff + 50;
        // Retain the token-count heuristic for the legacy probe, where some servers return reasoning as plain text.
        bool onThinks = r.OnThinks || (effort == null && r.OnInferredFromTokenCount);
        r.Status = onOk && offOk ? "completed" : onOk || offOk ? "partial" : "failed";
        if (onOk && offOk) r.SwitchVerified = onThinks && !r.OffThinks;
        bool hasRequestedMode = effort != null || def.Thinking is "on" or "off";
        if (hasRequestedMode && (wantedOff ? offOk : onOk))
            r.RequestedModeVerified = wantedOff ? !r.OffThinks : onThinks;
        r.Verified = (hasRequestedMode ? r.RequestedModeVerified : r.SwitchVerified) == true;

        string Describe(ChatResult? response, bool thinks, int chars) => response switch
        {
            null => "skipped (no known compatible counterprobe)",
            { Success: false } => $"request failed: {response.Error}",
            _ => $"{(thinks ? "reasoning observed" : "no reasoning observed")} ({chars} chars, {response.CompletionTokens?.ToString() ?? "?"} tokens)",
        };
        r.Note = $"ON: {Describe(resOn, r.OnThinks, r.OnReasoningChars)}. OFF: {Describe(resOff, r.OffThinks, r.OffReasoningChars)}. " +
                 $"Switch: {r.SwitchVerified switch { true => "verified", false => "not verified", _ => "unknown" }}.";
        if (r.OnInferredFromTokenCount) r.Note += " ON used substantially more tokens.";
        if (effort != null) r.Note += $" Native effort requested: '{effort}' (application of the level was not verified).";
        return r;
    }

    private static bool HasThink(string? s) =>
        s != null && (s.Contains("<think>", StringComparison.OrdinalIgnoreCase) || s.Contains("</think>", StringComparison.OrdinalIgnoreCase));
}
