# Inkling 2 Mini 14K

The [14K result](results.jsonl) retains 625 answers from the [original run](../v5-inkling2-mini/) and uses all
37 replacements from the [retest](../test-inkling2-mini-14k/). Each item records its source. The additional variant
`CS-801/free` was excluded. Of the replacements, 19 were correct, one was incorrect, and 17 were truncated.
The final result is 632 correct answers out of 662 and 94.0 net points per 100 tasks.

The model file, chat template, context size and reported sampling defaults match across the two runs. For each
replacement the only request change was `max_tokens`. The original used llama.cpp `b12631-e300919cc` and the
retest used `b12980-a4e5552db`. Fourteen correct replacements used at most 7,000 output tokens.

The 662 selected responses took 23,021 seconds of model time. Including the original attempts for the 37
retries, the experiment used 28,800 seconds of model time.
