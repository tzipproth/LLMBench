# LLMBench

**A general intelligence benchmark for local LLMs running on a 16 GB graphics card.**

**→ [Leaderboard](https://tzipproth.github.io/LLMBench/leaderboard.html)** · [Heatmap of every answer](https://tzipproth.github.io/LLMBench/heatmap.html) · [All questions](docs/core-v5-overview.md)

## Why

Most leaderboards rank models through cloud APIs or on hardware nobody has at home. If you own one consumer
graphics card with 16 GB, the questions are different:

- **Which local model solves the most reasoning problems on a 16 GB graphics card?**
- **How much good answering do I get per minute?** A model that is slightly better but needs ten times as long is
  often the worse choice in daily use.

LLMBench answers both on real hardware. Every model runs locally in `llama-server` (llama.cpp; EXL3 quantizations in TabbyAPI / ExLlamaV3) on the same
**RTX 5070 Ti (16 GB)** and answers the same 662 question variants. The leaderboard marks runs that use the
native thinking setup described below. Dense models have to fit entirely in VRAM. MoE models can keep expert
weights in system RAM (64 GB DDR5, Ryzen 9). The leaderboard uses **MoE · RAM** for offloaded experts and shows
the share of weights in RAM where available. **MoE · RAM + GPU cache** denotes a run that caches experts on the
GPU as needed. Every answer is stored in this repository, so every number on the leaderboard can be checked.

## Current results

Ranked by **net points per 100 scored tasks**. Correct answers earn points and wrong answers lose points.
A negative score means wrong answers cost more points than correct answers earned.

| # | Model | Net score | Quality per time | Accuracy | s / answer |
|---:|---|---:|---:|---:|---:|
| 1 | inkling2-mini (14K, MoE, six expert layers in RAM) | **94.0** | 1.6 / min | 95.5 % | 34.8 |
| 2 | daisyrose-27b (14K, Native thinking) | **92.3** | 2.6 / min | 95.6 % | 21.5 |
| 3 | qwen4-35b-a3b (14K, Native thinking, server temperature 1.0, MoE · RAM + GPU cache) | **91.9** | 5.9 / min | 94.9 % | 9.4 |
| 4 | qwen3.8-27b-exl3 (EXL3 4.00 bpw, TabbyAPI) | **88.3** | 2.6 / min | 93.1 % | 20.3 |
| 5 | qwen3.8-27b | **87.3** | 2.6 / min | 92.4 % | 19.8 |
| 6 | nemotron35-bolt-74b (Native thinking, MoE · RAM + GPU cache) | **86.2** | 4.4 / min | 91.7 % | 11.8 |
| 7 | gemma4-26b-a4b (MoE, 17 % RAM) | **83.2** | 9.1 / min | 90.6 % | 5.5 |
| 8 | qwen3.6-35b-a3b (MoE, 32 % RAM) | **80.7** | 3.8 / min | 88.5 % | 12.9 |
| 9 | muse-glimmer-30b | **79.2** | 1.2 / min | 81.3 % | 39.8 |
| 10 | gemma4-12b | **79.0** | 12.3 / min | 88.1 % | 3.8 |
| 11 | qwen3.5-9b | **74.0** | 3.3 / min | 83.7 % | 13.5 |
| 12 | gpt-oss-20b | **69.8** | 4.2 / min | 79.8 % | 9.9 |
| 13 | lfm2.5-24b-a2b | **65.5** | 2.8 / min | 70.7 % | 13.9 |
| 14 | gemma4-e4b | **57.3** | 5.5 / min | 76.1 % | 6.2 |
| 15 | granite-4.2-8b | **55.9** | 1.0 / min | 67.1 % | 32.1 |
| 16 | ministral3-14b | **55.0** | 1.9 / min | 72.7 % | 17.4 |
| 17 | lfm3-1.7b | **52.4** | 2.6 / min | 62.5 % | 12.3 |
| 18 | phi-4-14b | **49.2** | 6.0 / min | 71.8 % | 5.0 |
| 19 | ernie4.5-21b-a3b | **48.0** | 1.5 / min | 59.2 % | 19.6 |
| 20 | lfm2-24b-a2b | **16.6** | 7.5 / min | 53.5 % | 1.3 |
| 21 | lfm2-8b-a1b | **7.8** | 1.5 / min | 45.2 % | 3.1 |
| 22 | llama3.1-8b | **3.1** | 0.2 / min | 41.1 % | 10.7 |
| 23 | mistral-7b-v0.3 | **−23.6** | −8.4 / min | 27.5 % | 1.7 |

- **Net score** awards 1 point for a correct answer and deducts 1 for a wrong free answer. A wrong choice among
  *k* options costs 1/(*k*−1), so random choices average zero. Invalid and truncated answers earn zero and count
  toward the denominator. The table uses the score before rounding to determine position.
- **Quality per time** gives the total net points earned per minute on the RTX 5070 Ti.
- **Accuracy** is the share of scored tasks answered correctly. The full leaderboard includes its 95 % interval
  and the exact model files. Use `llmbench compare <runA> <runB>` for a paired comparison of accuracy.
- **14K** indicates an output allowance of up to 14,000 tokens. The run files record per-request settings.

DaisyRose-27B, RadixArk's post-trained Qwen3.8-27B, delivered 633 correct answers in bartowski's `IQ4_XS` GGUF.
Two replies reached the token limit. Its quality per minute was close to both Qwen3.8-27B runs.
These results compare complete configurations, including model weights, quantization, context and thinking settings.
[Model card](https://huggingface.co/RadixArk/DaisyRose-27B) ·
[Release post](https://huggingface.co/blog/RadixArk/daisyrose-27b-pushing-the-frontier-of-post-trainin) ·
[Tested GGUF](https://huggingface.co/bartowski/RadixArk_DaisyRose-27B-GGUF) ·
[Run files](runs/v5-daisyrose-27b-14k/)

Qwen4-35B-A3B scored 91.9, with 628 of 662 correct answers (94.9 %) at 9.4 s per answer.
It used Unsloth's `UD-Q4_K_XL` GGUF, the Native thinking prompt, and `--server-defaults`. The server used temperature
1.0 and high reasoning effort, with expert weights in system RAM and an 11,000 MiB GPU expert cache. The GGUF
documentation recommends this temperature for thinking and lists high as the default effort.
[Model card](https://huggingface.co/Qwen/Qwen4-35B-A3B) ·
[Tested GGUF](https://huggingface.co/unsloth/Qwen4-35B-A3B-GGUF/tree/main/UD-Q4_K_XL) ·
[Sampling guidance](https://huggingface.co/unsloth/Qwen4-35B-A3B-GGUF#quickstart) ·
[Run files](runs/v5-qwen4-35b-a3b-14k/) ·
[Server launch settings](runs/v5-qwen4-35b-a3b/)

Inkling 2 Mini leads by net score with 632 correct answers and 13 incorrect answers. It ran at its default high
reasoning effort, with six expert layers in system RAM. Seventeen replies reached the token limit.
Within 60 seconds per answer, Inkling delivered 547 correct answers,
compared with 584 and 585 for the two Qwen3.8-27B runs. [Model card](https://huggingface.co/thinkingmachines/Inkling-2-Mini) ·
[Reasoning effort settings](https://huggingface.co/blog/inkling2mini#reasoning-effort) ·
[Tested GGUF quantization](https://huggingface.co/unsloth/Inkling-2-Mini-GGUF) ·
[Run files](runs/v5-inkling2-mini-14k/)

Nemotron 3.5 Bolt 74B-A9B delivered 607 correct answers with NVIDIA's 24 GB GGUF. Ten replies reached the
7,000-token output limit (1.5 %). It had the highest quality per minute among the five most accurate runs.
It used llama.cpp `b12774`, a 16,384-token context and Native thinking with `medium_effort=true`. The server
kept expert weights in system RAM with `-cmoe` and used a 10,000 MiB GPU cache (`--moe-cache-mib 10000`,
`--moe-cache-cpu-share 0`). The run resumed after a server interruption and retained the first 158 answers.
[NVIDIA GGUF](https://huggingface.co/nvidia/NVIDIA-Nemotron-3.5-Bolt-74B-A9B-24GB-GGUF) ·
[Run files](runs/v5-nemotron35-bolt-74b/)

## The questions

528 questions, 662 variants (436 free answer, 226 multiple choice). They are written so that a model has to think:
some are well-known puzzles with one detail changed, so the memorized answer is wrong; many need a mental picture
of a room, a stack of objects or a folded sheet of paper.

| Category | Variants | Example of what is tested |
|---|---:|---|
| spatial | 91 | left/right after turning, views from another position, folding |
| physical | 59 | what happens to objects, liquids, balances |
| tracking | 55 | where an object is after several moves |
| room puzzles | 45 | one closed scene, deduce a fact from the description |
| scenes | 44 | everyday situations with an obvious but wrong answer |
| altered classics | 42 | famous riddles with a twist (river crossing, Monty Hall, …) |
| logic | 38 | deduction, truth tellers, constraints |
| math, arithmetic | 68 | word problems, exact calculation |
| temporal | 32 | dates, durations, order of events |
| social | 21 | who knows or believes what |
| long context, planning, characters | 33 | long texts, schedules, letter counting |

Questions are grouped into nine tiers by the round in which they were written, from easy anchors (tier 1) to the
hardest questions (tier 9). Each question has a base and one or more variants, e.g. the original puzzle as a control
and an altered version as the trap. [docs/core-v5-overview.md](docs/core-v5-overview.md) lists all of them with
their solutions; the catalog is [catalogs/core-v5.json](catalogs/core-v5.json).

Most questions were written for LLMBench, by hand or proposed by LLMs and then checked. The `source` field in the
catalog names the origin of every question.

## How a run works

- One request per question variant, nothing else in the context: a system message and the question.
- The v5 default uses [prompts/neutral.txt](prompts/neutral.txt).
  `You are a helpful assistant. Answer the question accurately. You may reason first. End your reply with a last
  line "Final Answer:" followed by your answer.`
- Multiple-choice options are added as `A. … B. …`, shuffled with a fixed seed, so every model sees the same order.
- The default v5 profile uses temperature 0, seed 42 and at most 7,000 output tokens including reasoning and the final answer.
  Runs using `--server-defaults` take sampling and seed from the server. This shared output cap
  fits both Qwen3.8-27B runs' 8,192-token context with room for the longest observed prompt (822 tokens).
  Accuracy and net score reflect performance with this generation budget. Quality per time accounts for the
  actual time spent on each reply, including replies that hit the cap.
- The original v5 setup disables thinking where the model supports a switch and leaves it to the server otherwise.
  Native thinking runs use the setup below. [auto/models.json](auto/models.json) records the `llama-server` arguments
  for unattended runs. EXL3 runs use the same benchmark request format through TabbyAPI.
- **Scoring** reads only the final answer, never the reasoning: the last line starting with `Final Answer:`
  (fallbacks: `Final Answer:` within a line, a line starting with `Answer:`, a single short line, a last line that
  is only `\boxed{…}`). Numbers are
  compared as numbers, options by letter or text. Truncated and invalid replies count as misses for accuracy
  and earn zero net points. A combined share of 5 % or more triggers the leaderboard warning.

### Native thinking

The **Native thinking** label marks runs that use [prompts/native-thinking.txt](prompts/native-thinking.txt) with
thinking enabled or left to the server. The prompt requests an accurate final answer and omits `You may reason first.`
The model's chat template handles reasoning and any supported effort setting. The benchmark still scores the final
answer and uses the same 7,000-token output limit.

DaisyRose used llama.cpp `b12631`, a 16,384-token context, `--jinja --reasoning on --reasoning-effort medium`,
full GPU offload (`-ngl all`) and a `q8_0` KV cache. LLMBench's probe verified that the thinking switch worked.
DaisyRose's template defaults to `xhigh`. The run explicitly selected `medium`. The server's `--temp 1.0` was
overridden by LLMBench's request temperature of 0. [Model card](https://huggingface.co/RadixArk/DaisyRose-27B#2-evaluations)

```bash
llmbench run v5-daisyrose-27b-c --server http://127.0.0.1:8081 --model daisyrose-27b \
  --system-prompt prompts/native-thinking.txt --thinking on
```

Omit the LLMBench `--reasoning-effort` option to leave effort selection to the server and chat template.
The v5 benchmark default remains `neutral.txt` pending a paired comparison on the same model and quantization.
Changing only the system prompt would measure its effect before changing the thinking mode or effort.
[llama.cpp server options](https://github.com/ggml-org/llama.cpp/blob/e300919cc/tools/server/README.md)

### Inference settings

The default mode uses LLMBench's run profile for sampling, seed and thinking. Use `--server-defaults` to benchmark a
server configuration you have already set up. Warm-up and benchmark questions then send the model, messages, the
benchmark output limit (7,000 tokens by default), and `stream: false`. Server defaults apply to sampling, seed,
thinking, chat-template parameters and prompt caching. LLMBench still composes and scores the tasks. Set a positive
`--max-tokens N` to change the benchmark cap. Explicit inference overrides such as `--temperature`, `--thinking`
and `--extra` conflict with this mode.

```bash
llmbench run test-qwen4-server --server http://127.0.0.1:8081 --model qwen4-35b-a3b \
  --system-prompt prompts/native-thinking.txt --server-defaults --limit 24
```

In the benchmark-controlled mode, `--reasoning-effort LEVEL` requests a native effort such as `low` or `high`.
Available levels and their meaning depend on the backend and template. An explicit `--thinking on` or
`--thinking off` must agree with the level. With template effort support discovered via `/props`, LLMBench sends
the level in `chat_template_kwargs`. Otherwise it uses the top-level `reasoning_effort` API field.

```bash
llmbench run test-qwen4-low --server http://127.0.0.1:8081 --model qwen4-35b-a3b \
  --system-prompt prompts/native-thinking.txt --thinking on --reasoning-effort low --limit 24
```

The probe reports observed reasoning separately from successful ON/OFF switching. With an explicit effort,
it sends a counterprobe only when template metadata or source indicates a compatible level. Seeing reasoning
does not identify the effort actually applied. Use `--no-thinking-probe` to skip this check for configurations
you have verified separately. Server-defaults runs skip it automatically.

The run header records the server's reported `/props`, the reported backend or build information when available,
the warm-up request and the probe outcome. Each item records its request. `llmbench compare` shows run options
and reported server generation settings separately. A run can start without `/props`, in which case server
defaults are unknown. Some start parameters, including native effort on some llama.cpp builds, may be absent
even when `/props` works. Use `--notes` for relevant startup settings and `LLMBENCH_API_KEY` for authentication.
[llama.cpp server API](https://github.com/ggml-org/llama.cpp/blob/master/tools/server/README.md)

### Rasch scale

LLMBench uses a Rasch model to estimate question difficulty and run ability from the calibration runs.
The estimated probability of a correct answer is P(correct) = c + (1 − c) / (1 + e^(b − θ)).
Here θ is run ability, b is question difficulty and c is the guessing floor (1/options for multiple choice, 0
for free answers). The point scale is score = 1000 + (400 / ln(10)) × θ. Its origin is a convention, so point
differences are the relevant comparison. Later runs use the same fixed question difficulties. [Calibrations](calibrations/)

## Tools

All tools share one library and work on the same folder (the *workspace*: `catalogs/`, `prompts/`, `runs/`, …).

| Tool | What it does |
|---|---|
| `llmbench` (CLI, Windows and Linux) | create and run benchmark runs, list, report, compare, leaderboard, rescore, calibrate, merge, exports |
| `LLMBenchGui` (Windows) | the same with a GUI: tabs *Runs*, *Leaderboard*, *Compare*, *Catalogs*, *System prompts* |
| `llmbench-heatmap` | writes [docs/leaderboard.html](https://tzipproth.github.io/LLMBench/leaderboard.html) and [docs/heatmap.html](https://tzipproth.github.io/LLMBench/heatmap.html) (plus a PNG of the heatmap) |
| `tools/build-linux-package.ps1` | self-contained Linux build of the CLI for the machine that runs `llama-server` ([tools/README-LINUX.md](tools/README-LINUX.md)) |

Build (requires the [.NET 10 SDK](https://dotnet.microsoft.com/download)):

```bash
dotnet build LLMBench.slnx
dotnet test
```

On Windows, `llmbench.cmd <command>` runs the CLI from the project folder; the GUI is
`src\LLMBench.Gui\bin\Debug\net10.0-windows\LLMBenchGui.exe`.

### Test your own model

1. Start `llama-server` with the model (a dense model has to fit completely into VRAM) and check it:
   `llmbench server --server http://127.0.0.1:8081`. For a MoE model with experts in system RAM add
   `--notes "experts in system RAM"` to the run, so the leaderboard marks it.
2. Run all 662 questions: `llmbench run v5-<model> --server http://127.0.0.1:8081`
   (add `--thinking default` if the model has no thinking switch). The run refuses to start if the server runs a
   different model than the run name says.
3. `llmbench leaderboard` shows the model next to the others on the shared, calibrated Rasch scale.
4. `llmbench-heatmap` regenerates the heatmap and the leaderboard page.

Other OpenAI compatible servers work too if they are already running, e.g. TabbyAPI with an EXL3 quant:
`LLMBENCH_API_KEY=<key> llmbench run v5-<model>-exl3 --server http://127.0.0.1:5000 --model <model>-exl3`.
The API key is only read from the environment variable and never stored in the run.

Several models unattended: list them in `auto/models.json` and run `llmbench auto auto/models.json`. For every model
it starts `llama-server`, waits until the model is loaded, runs the benchmark, stops the server and continues with the
next one; completed runs are skipped.

### CLI quick reference

```text
llmbench server [--server URL]                          check server, show /props
llmbench new|run <name> [options]                       create / start a run (options: llmbench --help)
llmbench resume <name> [--dry-run]                       continue an interrupted run with its saved settings
llmbench preview <name> [--index N]                     composed prompt and request, nothing sent
llmbench list | report <name> | items <name> --status incorrect | item <name> 5
llmbench compare <runA> <runB>                          question by question, McNemar test, parameter differences
llmbench leaderboard [--all] [--model M]                ranking of all runs that ask the same questions
llmbench rescore <run>|--all [--dry-run]                score stored replies again with the current rules
llmbench calibrate --group HASH --reference RUN         freeze question difficulties (only for a new catalog version)
llmbench merge <name> <run> <run> --catalog FILE        combine runs on parts of a catalog into one run
llmbench validate | show <catalog> [--id ID] | overview <catalog>
llmbench export-csv | export-for-llm | question-stats   exports and per-question statistics
llmbench auto auto/models.json [--only a,b]             all models unattended
```

Ctrl+C stops a run cleanly and keeps the answers so far. After an interruption, `llmbench resume <name> --dry-run`
shows the next request without contacting the server. Start the server with the original model and launch arguments,
then run `llmbench resume <name>`. Resume checks the saved definition, prompts, questions and the server settings it can
verify via `/props` before writing. It removes trailing request errors and an unreadable final JSONL line. Completed
responses keep their scores, including wrong, invalid and token-limited answers. Before removing any data, resume
saves the old log as `results.before-resume-*.jsonl` in the run folder.
For a server-defaults run, resume requires matching reported generation defaults. Restart the server with the
original settings, including any settings that `/props` does not report.

## Repository layout

```text
catalogs/core-v5.json        the questions (base + variants)
prompts/neutral.txt          system prompt
runs/v5-<model>/             one folder per model: run.json (parameters) + results.jsonl (every request and reply)
calibrations/                frozen question difficulties for the Rasch scale
docs/                        leaderboard, heatmap, overview of all questions
auto/models.json             llama-server arguments of every model
run-defaults.json            parameters every new run starts with
src/, tests/, tools/         source code, unit tests, Linux package script
```

Runs are grouped by their *question set* (a hash over every asked question, its options and solution), so only runs
that answered exactly the same questions are ranked together. `resume` continues interrupted runs. `rescore` updates
scores from stored replies and keeps a backup.

### Catalog format

```json
{ "id": "CS-101", "category": "altered_classic", "tier": 2, "tags": [],
  "base": { "question": "Sally has 3 brothers. Each of her brothers has 2 sisters. How many sisters does Sally have?",
            "answerType": "number", "answer": "1" },
  "variants": [
    { "id": "free", "format": "free" },
    { "id": "altered-free", "kind": "altered", "format": "free",
      "question": "Sally has 3 brothers. Each of her brothers has 3 sisters. How many sisters does Sally have?", "answer": "2" } ] }
```

A variant states only what differs from the base. `format`: `choice` (options from the base answer list) or `free`.
`kind`: `original`, `altered` (one detail changed so the memorized answer is wrong) or `distractor` (an irrelevant
sentence added); original + altered form a control pair.
