using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LLMBench.Core.Runs;
using LLMBench.Core.Stats;

namespace LLMBench.Heatmap;

/// <summary>
/// The public leaderboard: one self-contained HTML page with the key columns, a score chart inside the table and
/// plain explanations of every column and of the method. No external files, fonts or libraries.
/// </summary>
public static class LeaderboardHtml
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Render(HeatmapData data, string heatmapFile, string gpu, int vramGb, string system,
                                IReadOnlyDictionary<string, ModelInfo> info)
    {
        var group = data.Group;
        var rows = data.Rows;
        var first = rows[0];
        var def = first.Definition;
        var cal = group.Calibration;

        var sb = new StringBuilder();
        sb.Append(Head);
        sb.Append($"<main>\n<header class=\"top\">\n<p class=\"eyebrow\">LLMBench</p>\n<h1>LLM general intelligence leaderboard for {vramGb} GB graphics cards</h1>\n");
        int ExpertCacheMiB(LeaderboardEntry entry) =>
            info.GetValueOrDefault(entry.Model)?.ExpertCacheMiBByRun?
                .GetValueOrDefault(entry.Header.TruncationRetry?.BaselineRun ?? entry.RunName) ?? 0;
        bool anyRamOffload = rows.Any(e => e.ExpertsInRam);
        bool anyExpertCache = rows.Any(e => ExpertCacheMiB(e) > 0);
        bool anyRam = anyRamOffload || anyExpertCache;
        bool anyNativeThinking = rows.Any(e => e.UsesNativeThinking);
        bool anyServerDefaults = rows.Any(e => e.Definition.ServerDefaults);
        bool anyTruncationRetry = rows.Any(e => e.Header.TruncationRetry != null);
        sb.Append($"<p class=\"lede\">Which local LLM thinks best on a graphics card with {vramGb} GB? " +
                  (anyRam
                      ? $"Dense models fit entirely into {vramGb} GB of VRAM. Some MoE runs keep expert weights in system RAM. "
                      : $"Every model here fits completely into {vramGb} GB of VRAM. ") +
                  $"All {rows.Count} answer the same {group.QuestionCount} reasoning questions on the same {H(gpu)}. " +
                  "Spatial and physical reasoning, keeping track of objects, altered classic puzzles, logic, math, time and social reasoning: " +
                  "tasks where a model has to think, not recall.</p>\n");
        sb.Append("<dl class=\"facts\">");
        Fact(sb, first.Header.CatalogQuestions.ToString(Inv), "questions");
        Fact(sb, group.QuestionCount.ToString(Inv), "question variants");
        Fact(sb, rows.Count.ToString(Inv), "models");
        Fact(sb, gpu, $"GPU, {vramGb} GB VRAM");
        sb.Append("</dl>\n</header>\n");

        // ---- table -------------------------------------------------------------------------------------
        sb.Append("<section class=\"board\">\n<p class=\"note scroll-hint\" id=\"lb-overflow\" hidden>Scroll right to see the remaining columns.</p>\n" +
                  "<p class=\"note table-note\">Ranked by net points per 100 scored tasks. Correct answers earn points, wrong answers lose points, and unanswered tasks earn zero.</p>\n" +
                  "<div class=\"scroll\" tabindex=\"0\" role=\"region\" aria-label=\"Model results\"><table id=\"lb\">\n<thead><tr>");
        Th(sb, "Position", "num", "pos", "Position by net score");
        Th(sb, "Model", "", "model", null);
        Th(sb, "Net score", "num", "net", "Net points per 100 scored tasks", "descending");
        sb.Append("<th class=\"plot\" aria-hidden=\"true\"><div class=\"axis\"><span>−100</span><span>0</span><span>100</span></div></th>");
        Th(sb, "Quality per time", "num", "npm", $"Net points per minute on the {gpu}");
        Th(sb, "Accuracy", "num", "acc", "Share of correct answers, 95 % range");
        Th(sb, "Correct", "num", "correct", "Correct answers / scored answers");
        Th(sb, "s / answer", "num", "spa", $"Mean seconds per answer on the {gpu}");
        Th(sb, "Invalid answers", "num", "invalid", "Share of scored answers with no usable final answer");
        Th(sb, "Token limit reached", "num", "truncated", "Share of scored answers cut off at the output token limit");
        sb.Append("</tr></thead>\n<tbody>\n");

        for (int i = 0; i < rows.Count; i++)
        {
            var e = rows[i];
            var s = e.Summary;
            var b = s.Budget;
            bool flagged = e.UsabilityNote.Length > 0;
            sb.Append($"<tr{(i == 0 && b != null ? " class=\"top1\"" : "")}>");
            Td(sb, b != null ? (i + 1).ToString(Inv) : "—", i + 1, "num muted");
            // only ".gguf" is cut: an EXL3 model is a folder whose name has dots ("Qwen3.8-27B-exl3-4bpw")
            var file = e.ModelFile.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase) ? e.ModelFile[..^5] : e.ModelFile;
            var thinkingBadge = e.UsesNativeThinking
                ? " <span class=\"badge\" title=\"Uses native-thinking.txt with thinking enabled or left to the server\">Native thinking</span>"
                : "";
            var serverBadge = "";
            if (e.Definition.ServerDefaults)
            {
                var props = e.Header.ServerProps as JsonObject;
                var generation = props?["default_generation_settings"] as JsonObject;
                var parameters = generation?["params"] as JsonObject;
                var temperature = parameters?["temperature"] is JsonValue t && t.TryGetValue<double>(out var value)
                    ? $" Server-reported temperature {value.ToString("0.0###", Inv)}."
                    : "";
                serverBadge = $" <span class=\"badge\" title=\"Sampling and thinking come from the server.{temperature}\">Server defaults</span>";
            }
            var tokenBadge = e.Header.TruncationRetry is { } retry
                ? $" <span class=\"badge\" title=\"Up to {retry.RetryMaxTokens.ToString("N0", Inv)} output tokens\">{(retry.RetryMaxTokens / 1000.0).ToString("0.#", Inv)}K</span>"
                : "";
            var ramBadge = "";
            int cacheMiB = ExpertCacheMiB(e);
            if (cacheMiB > 0)
                ramBadge = $" <span class=\"badge\" title=\"Expert weights in system RAM with a {cacheMiB.ToString("N0", Inv)} MiB GPU cache\">MoE · RAM + GPU cache</span>";
            else if (e.ExpertsInRam)
                ramBadge = $" <span class=\"badge\" title=\"MoE model: {(e.RamSharePercent is { } rp ? rp + " % of the weights" : "part of the experts")} in system RAM ({H(system)}), the rest in VRAM\">MoE · {(e.RamSharePercent is { } rs ? rs + " % " : "")}RAM</span>";
            Td(sb, $"<span class=\"name\">{H(e.Model)}{(flagged ? "<sup class=\"flag\" title=\"" + H(e.UsabilityNote) + "\">†</sup>" : "")}" +
                   $"{ramBadge}{thinkingBadge}{serverBadge}{tokenBadge}</span>" +
                   $"<span class=\"sub\">{H(file)}</span>", e.Model, "model");
            Td(sb, HeatmapData.NetScoreText(e), b?.NetScore ?? -2, "num strong");
            if (b != null)
            {
                string width = (50 * Math.Abs(b.NetScore)).ToString("0.##", Inv);
                string side = b.NetScore < 0 ? "right" : "left";
                sb.Append($"<td class=\"plot\" aria-hidden=\"true\"><div class=\"track\"><span style=\"{side}:50%;width:{width}%\"></span></div></td>");
            }
            else sb.Append("<td class=\"plot\"></td>");
            Td(sb, b?.NetPerMinute is { } npm ? npm.ToString("0.0", Inv).Replace("-", "−") + "<span class=\"pm\">/ min</span>" : "-", b?.NetPerMinute ?? -9, "num");
            Td(sb, s.Accuracy is { } acc ? $"{Pct(acc)}<span class=\"sub\">{(s.CiLow ?? 0) * 100:0}–{(s.CiHigh ?? 0) * 100:0} %</span>" : "-", s.Accuracy ?? -1, "num");
            Td(sb, $"{s.Correct}<span class=\"muted\"> / {s.Scored}</span>", s.Correct, "num");
            Td(sb, e.SecondsPerAnswer is { } spa ? spa.ToString("0.0", Inv) : "-", e.SecondsPerAnswer ?? 1e9, "num");
            TdAnswerShare(sb, s.Invalid, s.Scored);
            TdAnswerShare(sb, s.Truncated, s.Scored);
            sb.Append("</tr>\n");
        }
        sb.Append("</tbody></table></div>\n");
        if (rows.Any(e => e.UsabilityNote.Length > 0))
            sb.Append("<p class=\"note\"><span class=\"flag\">†</span> Run warning. A combined share of 5 % or more truncated or invalid answers triggers this flag. " +
                      "Hover over the symbol for the reason.</p>\n");
        if (anyRamOffload)
            sb.Append($"<p class=\"note\"><span class=\"badge\">MoE · xx % RAM</span> Mixture-of-experts model too large for {vramGb} GB: xx % of its weights " +
                      $"(experts that do not fit) stay in system RAM ({H(system)}), everything else in VRAM. Why this is allowed: see “MoE · RAM” below.</p>\n");
        if (anyExpertCache)
            sb.Append("<p class=\"note\"><span class=\"badge\">MoE · RAM + GPU cache</span> Expert weights are stored in system RAM and cached on the GPU as needed.</p>\n");
        sb.Append("<p class=\"note\">Click a column header to sort.</p>\n</section>\n");

        // ---- explanations ------------------------------------------------------------------------------
        sb.Append("<section class=\"explain\">\n<h2>How to read the columns</h2>\n<dl class=\"cols\">\n");
        Col(sb, "Position", "Order by net score before rounding. Small gaps can occur by chance.");
        Col(sb, "Net score", "Net points per 100 scored tasks. A correct answer earns 1 point, a wrong free answer loses 1, " +
                             "and a wrong choice among <em>k</em> options loses 1/(<em>k</em>−1). Random choices average zero. " +
                             "Invalid and truncated replies earn zero. A negative score means wrong answers cost more points than correct answers earned.");
        Col(sb, "Model", "The model name and below it the exact model file (quantization), so the result can be reproduced.");
        if (anyNativeThinking)
            Col(sb, "Native thinking", "The system prompt asks for an accurate final answer. The model's chat template handles the " +
                                       "thinking instructions and any effort setting. The badge identifies the run configuration.");
        if (anyServerDefaults)
            Col(sb, "Server defaults", "Sampling and thinking use the server configuration. The benchmark still sets the output token limit. " +
                                       "The badge tooltip shows the server-reported temperature when available.");
        if (anyTruncationRetry)
            Col(sb, "Output cap", "14K indicates an output allowance of up to 14,000 tokens. The run files record per-request settings.");
        if (anyRamOffload)
            Col(sb, "MoE · RAM", $"A mixture-of-experts (MoE) model consists of many small expert networks, but uses only a few of them for each token " +
                                 $"(e.g. 3 of 35 billion parameters). Dense models have to fit completely into the {vramGb} GB of VRAM. A MoE model that is too large " +
                                 $"may keep the experts that do not fit in system RAM, where the CPU computes them: since only a few experts are needed per token, " +
                                 $"it stays fast, and this is how many people with a {vramGb} GB card run these models. The percentage is the share of the weights " +
                                 $"in RAM; the speed of these models also depends on RAM and CPU ({H(system)}). Quality per time shows the cost of it.");
        if (anyExpertCache)
            Col(sb, "MoE · RAM + GPU cache", "Expert weights are stored in system RAM. The GPU cache holds experts as they are loaded for inference. " +
                                            "Hover over the badge to see the configured cache size in MiB.");
        Col(sb, "Quality per time", $"Total net points divided by the minutes spent answering on the {H(gpu)}." +
                                    (anyRam ? " System memory and the offload setup also affect speed for runs that use system RAM." : ""));
        Col(sb, "Accuracy", "The share of scored tasks answered correctly, with a 95 % Wilson interval. " +
                            "Use <code>llmbench compare</code> for a paired comparison of accuracy on the same questions.");
        Col(sb, "Correct", "Correct answers out of all scored answers.");
        Col(sb, "s / answer", $"Mean time per answer in seconds on the {H(gpu)}. Depends on the speed of the model and on how much it writes before it answers.");
        Col(sb, "Invalid answers", "Share of scored answers with no usable final answer. These count as wrong in accuracy.");
        Col(sb, "Token limit reached", "Share of scored answers cut off at the output token limit. These count as wrong in accuracy.");
        sb.Append("</dl>\n");
        sb.Append(AbortedRuns).Append('\n');
        Makers(sb, rows, info);

        sb.Append($"<a class=\"callout\" href=\"{H(heatmapFile)}\"><span class=\"callout-title\">Every single answer of every model</span>" +
                  "<span class=\"callout-text\">Heatmap of all results: one square per question and model, with the question, the answer and the time on hover.</span>" +
                  "<span class=\"callout-arrow\" aria-hidden=\"true\">→</span></a>\n");
        sb.Append("<h2>How the benchmark works</h2>\n<div class=\"method\">\n");
        sb.Append($"<p><strong>Questions.</strong> {first.Header.CatalogQuestions} questions, many of them in two forms (free answer and multiple choice), " +
                  $"{group.QuestionCount} variants in total. Some are well-known puzzles with a twist that changes the answer, so a memorized solution is wrong. " +
                  "The options of multiple-choice questions are shuffled the same way for every model.</p>\n");
        sb.Append($"<p><strong>Hardware and settings.</strong> Each model runs locally on one {H(gpu)} with {vramGb} GB of VRAM using " +
                  "llama-server (llama.cpp) or TabbyAPI / ExLlamaV3 for EXL3 quantizations. " +
                  (anyRam ? $"MoE models can keep expert weights in system RAM ({H(system)}). " : "") +
                  "Every question is sent on its own. ");
        if (rows.All(e => !e.Definition.ServerDefaults && e.Definition.Temperature == def.Temperature &&
                          e.Definition.Seed == def.Seed && e.Definition.MaxTokens == def.MaxTokens))
        {
            string limit = def.MaxTokens is { } max ? $"an output limit of {max.ToString("#,0", Inv)} tokens" : "unlimited output";
            sb.Append($"These runs share temperature {N(def.Temperature)}, seed {N(def.Seed)} and {limit}.");
        }
        else sb.Append("Sampling settings and output limits are recorded for each run in the repository.");
        sb.Append("</p>\n");
        if (anyNativeThinking)
            sb.Append("<p><strong>Thinking.</strong> Runs marked Native thinking use the model's chat template for reasoning with the " +
                      "native-thinking system prompt. The original v5 setup uses neutral with thinking off where supported or left to the server.</p>\n");
        foreach (var prompt in rows.Where(e => e.Header.SystemPrompt is not null).GroupBy(e => e.Header.SystemPrompt!).OrderByDescending(g => g.Count()))
            sb.Append($"<p><strong>System prompt</strong> <code>{H(prompt.First().SystemPrompt)}</code></p>\n<blockquote>{H(prompt.Key)}</blockquote>\n");
        sb.Append("<p><strong>Scoring.</strong> Only the final answer counts: the line starting with “Final Answer:”, compared with the solution " +
                  "(numbers as numbers, options by letter or text). A reply cut off at the output limit earns zero net points and counts as a miss for accuracy.</p>\n");
        if (cal != null)
            sb.Append($"<p><strong>Rasch scale.</strong> Question difficulties were estimated from the first {cal.Runs.Count} runs on {cal.CreatedAt:yyyy-MM-dd}. " +
                      "The calibration fixes those difficulties, so later runs can be scored on the same point scale.</p>\n");
        sb.Append("</div>\n</section>\n");

        sb.Append($"<footer>Generated {DateTime.Now:yyyy-MM-dd} by LLMBench {H(BenchRunner.Version)} · {H(string.Join(", ", group.CatalogFiles))} · question set {H(group.QuestionSetHash[..8])}</footer>\n");
        sb.Append("</main>\n");
        sb.Append(Script);
        sb.Append("</body></html>\n");
        return sb.ToString();
    }

    private static string H(string s) => WebUtility.HtmlEncode(s);
    private static string Pct(double v) => (v * 100).ToString("0.0", Inv).Replace("-", "−") + " %";
    private static string N(double? v) => v?.ToString(Inv) ?? "default";
    private static string N(long? v) => v?.ToString(Inv) ?? "random";

    private static void Fact(StringBuilder sb, string value, string label) =>
        sb.Append($"<div><dt>{H(label)}</dt><dd>{H(value)}</dd></div>");

    private static void Th(StringBuilder sb, string text, string cls, string key, string? title, string sort = "none") =>
        sb.Append($"<th class=\"{cls}\" data-key=\"{key}\"{(title != null ? $" title=\"{H(title)}\"" : "")} tabindex=\"0\" aria-sort=\"{sort}\">{H(text)}</th>");

    private static void Td(StringBuilder sb, string html, object sortValue, string cls)
    {
        var v = sortValue switch
        {
            double d => d.ToString("R", Inv),
            int i => i.ToString(Inv),
            string s => H(s.ToLowerInvariant()),
            _ => "",
        };
        sb.Append($"<td class=\"{cls}\" data-v=\"{v}\">{html}</td>");
    }

    private static void TdAnswerShare(StringBuilder sb, int count, int scored)
    {
        if (scored == 0)
        {
            Td(sb, "-", -1, "num");
            return;
        }

        var share = (double)count / scored;
        Td(sb, $"{Pct(share)}<span class=\"sub\">{count} / {scored}</span>", share, "num");
    }

    /// <summary>
    /// Who made the models: one row per maker, grouped by country. Sort countries, makers and models by their best score.
    /// Models without an entry in model-info.json are left out.
    /// </summary>
    private static void Makers(StringBuilder sb, IList<LeaderboardEntry> rows, IReadOnlyDictionary<string, ModelInfo> info)
    {
        static double? Key(LeaderboardEntry e) => e.Summary.Budget?.NetScore;
        var known = rows.Where(e => info.ContainsKey(e.Model) && info[e.Model].Maker.Length > 0).ToList();
        if (known.Count == 0) return;
        var makers = known
            .GroupBy(e => (info[e.Model].Maker, info[e.Model].Country))
            .Select(g => (g.Key.Maker, g.Key.Country, Models: g.OrderByDescending(Key).ToList()))
            .GroupBy(m => m.Country)
            .OrderByDescending(c => c.Max(m => Key(m.Models[0])))
            .SelectMany(c => c.OrderByDescending(m => Key(m.Models[0])))
            .ToList();

        var columns = "Net score · quantized by";
        sb.Append("<h2>Who made the models</h2>\n<div class=\"scroll\"><table class=\"makers\">\n<thead><tr><th>Company</th><th>Country</th>" +
                  $"<th>Models <span class=\"muted\">({columns})</span></th></tr></thead>\n<tbody>\n");
        string? lastCountry = null;
        foreach (var (maker, country, models) in makers)
        {
            bool first = country != lastCountry;
            lastCountry = country;
            sb.Append($"<tr{(first ? " class=\"country-start\"" : "")}><td class=\"name\">{H(maker)}</td><td>{(first ? H(country) : "")}</td><td>");
            foreach (var e in models)
            {
                var gguf = info[e.Model].Gguf;
                var score = e.Summary.Budget != null ? $" <b>{HeatmapData.NetScoreText(e)}</b>" : "";
                sb.Append($"<span class=\"chip\">{H(e.Model)}{score}{(gguf.Length > 0 ? $" <span class=\"muted\">· {H(gguf)}</span>" : "")}</span>");
            }
            sb.Append("</td></tr>\n");
        }
        sb.Append("</tbody></table></div>\n");
    }

    private static void Col(StringBuilder sb, string name, string html) =>
        sb.Append($"<div><dt>{H(name)}</dt><dd>{html}</dd></div>\n");

    private const string AbortedRuns = """
<section class="aborted" aria-labelledby="aborted-runs">
  <h2 id="aborted-runs">Aborted Benchmark Runs</h2>
  <p>The following models were tested, but their benchmark runs were aborted due to persistent issues during inference.</p>
  <div class="aborted-runs">
    <article>
      <h3>Olala-v1.0-mini-7A1B</h3>
      <p class="model-file">Model file <code>Olala-v1.0-mini-7A1B-bf16.gguf</code></p>
      <p>The model spent long stretches reasoning, repeatedly fell into repetition loops, and often reached the output token limit before producing a final answer. The server also reported output parsing errors. Multiple attempts to resolve these issues were unsuccessful. The test required a dedicated llama.cpp fork, so further evaluation was postponed pending official llama.cpp support.</p>
    </article>
    <article>
      <h3>ZAYA1-8B</h3>
      <p class="model-file">Model file <code>ZAYA1-8B-Q8_0.gguf</code></p>
      <p>The model often kept reasoning and repeating itself after it had found the correct solution. It repeatedly deliberated over the required <code>Final Answer:</code> format, sometimes spending thousands of tokens on formatting alone. Frequent truncation and unreliable response termination persisted after several attempts to resolve the issues.</p>
    </article>
  </div>
  <p>These observations describe the behavior encountered during testing. The inference implementation or chat template may have contributed to it.</p>
</section>
""";

    private const string Head = """
<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>LLMBench Leaderboard</title>
<meta name="description" content="Reasoning leaderboard for local open-weight LLMs that run on a 16 GB graphics card.">
<style>
:root {
  color-scheme: light;
  --bg: #f6f6f4; --surface: #fcfcfb; --line: #e4e3df; --line-strong: #cfcdc7;
  --text: #0b0b0b; --text-2: #52514e; --text-3: #7a7974;
  --accent: #2a78d6; --accent-soft: #2a78d61f; --top: #2a78d60f;
  --track: #ecebe7; --flag: #b2560f; --green: #1e8c32;
}
@media (prefers-color-scheme: dark) {
  :root {
    color-scheme: dark;
    --bg: #121211; --surface: #1a1a19; --line: #2c2c2a; --line-strong: #3d3d3a;
    --text: #f0efec; --text-2: #c3c2b7; --text-3: #8f8e86;
    --accent: #3987e5; --accent-soft: #3987e52e; --top: #3987e514;
    --track: #262624; --flag: #e8914a; --green: #3fb450;
  }
}
* { box-sizing: border-box; }
body { margin: 0; background: var(--bg); color: var(--text);
  font: 15px/1.55 system-ui, -apple-system, "Segoe UI", Roboto, "Helvetica Neue", Arial, sans-serif; }
main { max-width: 1240px; margin: 0 auto; padding: 48px 16px 40px; }
a { color: var(--accent); }
.eyebrow { margin: 0 0 6px; font-size: 13px; font-weight: 600; letter-spacing: .08em; text-transform: uppercase; color: var(--accent); }
h1 { margin: 0 0 12px; font-size: clamp(26px, 4vw, 38px); line-height: 1.15; letter-spacing: -.01em; }
h2 { margin: 48px 0 16px; font-size: 21px; }
.lede { margin: 0; max-width: 760px; font-size: 17px; color: var(--text-2); }
.facts { display: flex; flex-wrap: wrap; gap: 12px; margin: 28px 0 0; padding: 0; }
.facts div { background: var(--surface); border: 1px solid var(--line); border-radius: 10px; padding: 10px 18px; min-width: 120px; }
.facts dt { font-size: 12px; color: var(--text-3); text-transform: uppercase; letter-spacing: .05em; }
.facts dd { margin: 0; font-size: 24px; font-weight: 650; font-variant-numeric: tabular-nums; }
.board { margin-top: 32px; }
.scroll { overflow-x: auto; background: var(--surface); border: 1px solid var(--line); border-radius: 12px; }
table { border-collapse: collapse; width: 100%; min-width: 980px; font-variant-numeric: tabular-nums; }
table.makers { min-width: 640px; }
table.makers th { cursor: default; padding-bottom: 12px; }
table.makers td { white-space: normal; vertical-align: top; }
table.makers td:first-child { white-space: nowrap; }
table.makers tr.country-start td { border-top: 2px solid var(--line-strong); }
table.makers tbody tr:first-child td { border-top: 0; }
.chip { display: inline-block; margin: 2px 6px 2px 0; padding: 2px 8px; border-radius: 6px; background: var(--track); font-size: 13px; white-space: nowrap; }
th { position: relative; padding: 12px 10px 30px; font-size: 12px; font-weight: 600; color: var(--text-2); text-align: left;
  white-space: nowrap; border-bottom: 1px solid var(--line-strong); cursor: pointer; user-select: none; vertical-align: top; }
th:hover, th:focus-visible { color: var(--text); outline: none; }
th[aria-sort="ascending"]::after { content: " ▲"; font-size: 9px; }
th[aria-sort="descending"]::after { content: " ▼"; font-size: 9px; }
th.plot { cursor: default; min-width: 110px; }
td { padding: 11px 10px; border-bottom: 1px solid var(--line); vertical-align: middle; white-space: nowrap; }
tbody tr:last-child td { border-bottom: 0; }
tbody tr:hover td { background: var(--accent-soft); }
tr.top1 td { background: var(--top); }
.num { text-align: right; }
th.num { text-align: right; }
.muted { color: var(--text-3); }
.strong { font-weight: 650; font-size: 16px; }
.pm { margin-left: 4px; font-size: 12px; font-weight: 400; color: var(--text-3); }
.sub { display: block; font-size: 12px; color: var(--text-3); font-weight: 400; }
.name { font-weight: 600; }
.model .sub { max-width: 260px; overflow: hidden; text-overflow: ellipsis; }
#lb th, #lb td { padding-inline: 8px; }
#lb th, #lb .model { white-space: normal; }
#lb th[data-key="invalid"], #lb th[data-key="truncated"] { width: 86px; }
#lb .model .sub { white-space: nowrap; }
.badge { display: inline-block; margin-left: 4px; padding: 0 6px; border-radius: 4px; font-size: 10px; font-weight: 700;
  letter-spacing: .04em; line-height: 16px; vertical-align: 2px; color: var(--text-2); border: 1px solid var(--line-strong); cursor: help; }
.flag { color: var(--flag); font-weight: 700; margin-left: 2px; cursor: help; }
#lb .plot { padding-inline: 14px; }
.axis { position: absolute; left: 14px; right: 14px; bottom: 9px; display: flex; justify-content: space-between;
  font-size: 10px; font-weight: 400; color: var(--text-3); }
.axis span:nth-child(2) { position: absolute; left: 50%; transform: translateX(-50%); }
.track { position: relative; height: 22px; background:
  linear-gradient(var(--line-strong), var(--line-strong)) center / 1px 14px no-repeat,
  linear-gradient(var(--track), var(--track)) center / 100% 2px no-repeat; }
.track span { position: absolute; top: 8px; height: 6px; background: var(--accent); }
.note { margin: 10px 2px 0; font-size: 13px; color: var(--text-3); }
.scroll-hint, .table-note { margin: 0 2px 8px; }
.cols { display: grid; grid-template-columns: repeat(auto-fit, minmax(320px, 1fr)); gap: 14px; margin: 0; }
.cols div { background: var(--surface); border: 1px solid var(--line); border-radius: 10px; padding: 14px 18px; }
.cols dt { font-weight: 650; margin-bottom: 4px; }
.cols dd { margin: 0; color: var(--text-2); font-size: 14px; }
.aborted p { color: var(--text-2); font-size: 14px; }
.aborted-runs { display: grid; grid-template-columns: minmax(0, 1fr); gap: 14px; }
.aborted article { padding: 14px 18px; background: var(--surface); border: 1px solid var(--line); border-radius: 10px; }
.aborted h3 { margin: 0; font-size: 16px; }
.aborted .model-file { margin: 4px 0 12px; color: var(--text-3); overflow-wrap: anywhere; }
.aborted article p:last-child { margin: 0; }
.callout { display: grid; grid-template-columns: 1fr auto; column-gap: 16px; align-items: center; margin: 32px 0 0;
  padding: 18px 22px; background: var(--surface); border: 1px solid var(--line); border-left: 4px solid var(--green);
  border-radius: 10px; color: var(--text); text-decoration: none; }
.callout:hover, .callout:focus-visible { background: var(--accent-soft); outline: none; }
.callout-title { font-size: 17px; font-weight: 650; color: var(--green); }
.callout-text { grid-row: 2; font-size: 14px; color: var(--text-2); }
.callout-arrow { grid-row: 1 / 3; grid-column: 2; font-size: 26px; color: var(--green); }
.method { max-width: 820px; color: var(--text-2); }
.method strong { color: var(--text); }
blockquote { margin: 12px 0 16px; padding: 12px 16px; border-left: 3px solid var(--accent); background: var(--surface);
  border-radius: 0 8px 8px 0; font-family: ui-monospace, "Cascadia Mono", Consolas, monospace; font-size: 13px; color: var(--text); }
footer { margin-top: 48px; padding-top: 16px; border-top: 1px solid var(--line); font-size: 12px; color: var(--text-3); }
@media (max-width: 640px) { main { padding-top: 28px; } .facts div { min-width: 0; flex: 1 1 40%; } }
</style>
</head>
<body>

""";

    private const string Script = """
<script>
(() => {
  const table = document.getElementById('lb');
  const scroller = table.parentElement;
  const overflowHint = document.getElementById('lb-overflow');
  const observer = new ResizeObserver(() => {
    overflowHint.hidden = scroller.scrollWidth <= scroller.clientWidth;
  });
  observer.observe(scroller);
  observer.observe(table);
  const body = table.tBodies[0];
  const heads = [...table.tHead.rows[0].cells];
  const sortBy = th => {
    const i = heads.indexOf(th);
    const text = th.dataset.key === 'model';
    const lowerIsBetter = ['pos', 'spa'].includes(th.dataset.key);
    const cur = th.getAttribute('aria-sort');
    const dir = cur === 'none' ? ((text || lowerIsBetter) ? 1 : -1) : (cur === 'ascending' ? -1 : 1);
    heads.forEach(h => h.dataset.key && h.setAttribute('aria-sort', 'none'));
    th.setAttribute('aria-sort', dir === 1 ? 'ascending' : 'descending');
    const rows = [...body.rows];
    rows.sort((a, b) => {
      const x = a.cells[i].dataset.v, y = b.cells[i].dataset.v;
      return dir * (text ? x.localeCompare(y) : parseFloat(x) - parseFloat(y));
    });
    rows.forEach(r => body.appendChild(r));
  };
  heads.forEach(th => {
    if (!th.dataset.key) return;
    th.addEventListener('click', () => sortBy(th));
    th.addEventListener('keydown', e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); sortBy(th); } });
  });
})();
</script>

""";
}

/// <summary>Model attribution and optional per-run GPU cache sizes from model-info.json.</summary>
public sealed record ModelInfo(string Maker, string Country, string Gguf, IReadOnlyDictionary<string, int>? ExpertCacheMiBByRun = null)
{
    public static Dictionary<string, ModelInfo> Load(string path)
    {
        var map = new Dictionary<string, ModelInfo>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return map;
        if (JsonNode.Parse(File.ReadAllText(path)) is not JsonObject root) return map;
        foreach (var (alias, node) in root)
            if (node is JsonObject o)
                map[alias] = new ModelInfo(o["maker"]?.GetValue<string>() ?? "", o["country"]?.GetValue<string>() ?? "", o["gguf"]?.GetValue<string>() ?? "",
                                           o["expertCacheMiBByRun"]?.Deserialize<Dictionary<string, int>>());
        return map;
    }
}
