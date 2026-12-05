# DaisyRose 27B 14K

The [14K result](results.jsonl) retains 656 answers from the [original run](../v5-daisyrose-27b-c/) and uses all
six replacements from the [retest](../test-daisyrose-27b-14k/). Each item records its source. Four replacements
were correct and two were truncated. The final result is 633 correct answers out of 662 and 92.3 net points per
100 tasks.

The model file, chat template, context size and reported sampling defaults match across the two runs. For each
replacement the only request change was `max_tokens`. The original used llama.cpp `b12631-e300919cc` and the
retest used `b12980-a4e5552db`. Three correct replacements used at most 7,000 output tokens.

The 662 selected responses took 14,246 seconds of model time. Including the original attempts for the six
retries, the experiment used 15,099 seconds of model time.
