# Qwen4-35B-A3B run configuration

The run used [Unsloth's UD-Q4_K_XL GGUF](https://huggingface.co/unsloth/Qwen4-35B-A3B-GGUF/tree/main/UD-Q4_K_XL)
with llama.cpp `b12980-a4e5552db` on the RTX 5070 Ti. The [run log](results.jsonl) records the server properties
and the requests. The server properties confirm the sampling settings below. The reasoning effort and GPU
cache size come from the launch command.

```bash
./build/bin/llama-server \
  -m ~/models/Qwen4-35B-A3B/Qwen4-35B-A3B-UD-Q4_K_XL-00001-of-00002.gguf \
  --host 0.0.0.0 --port 8081 --alias qwen4-35b-a3b \
  --fit off -ngl all -cmoe --moe-cache-mib 11000 --moe-cache-cpu-share 0 \
  --load-mode none --lazy-mode off -ot per_layer_token_embd=CPU \
  -c 16384 -np 1 -b 2048 -ub 1024 -fa on -ctk q8_0 -ctv q8_0 \
  --jinja --reasoning on --reasoning-effort high --reasoning-budget -1 \
  --temp 1.0 --top-p 0.95 --top-k 20 --min-p 0.0 --presence-penalty 0.0 --repeat-penalty 1.0

./llmbench run v5-qwen4-35b-a3b \
  --server http://127.0.0.1:8081 --model qwen4-35b-a3b \
  --system-prompt prompts/native-thinking.txt --server-defaults
```

LLMBench skipped the thinking probe and sent the 7,000-token benchmark output limit with each request.
