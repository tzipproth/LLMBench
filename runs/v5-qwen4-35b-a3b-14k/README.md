# Qwen4-35B-A3B 14K

The [14K result](results.jsonl) retains 630 answers from the [original run](../v5-qwen4-35b-a3b/) and takes all
32 replacements from the [retest](../test-qwen4-35b-a3b-10k/). The retest sent `max_tokens: 14000` despite
the folder name. Two additional variants selected by question ID were excluded. The requests, model and reported
server configuration match for every replacement apart from the output limit. Each result records its source.

The 32 replacements include 23 correct answers, two incorrect answers and seven truncated answers. The result
contains 628 correct answers out of 662 and scores 91.9 net points per 100 tasks. Time and throughput in the
leaderboard use the 662 selected responses, totaling 6,211 seconds of model time. Including the original
attempts for the 32 retries, the experiment used 8,015 seconds of model time.
