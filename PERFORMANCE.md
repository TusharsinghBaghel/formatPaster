# RC4.1 alpha local model measurements

Two official GGUF checkpoints ran through the actual C# loopback client and validated preview pipeline. The shared Linux VM reported three logical CPUs, a two-CPU cgroup quota and an AMD EPYC 7763 host. llama.cpp b13810 ran CPU-only with two inference and two batch threads, one slot, a 1,024-token context, non-thinking mode and prompt caching disabled. Models were downloaded during development and SHA-256 checked against the publishers' metadata.

| Checkpoint | Download bytes | Peak RSS | Server ready | First request | Median warm request | Longest warm request | Correct model decisions | Suggestions | Timeouts |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| SmolLM2-360M-Instruct Q8_0 | 386,404,992 | 461.6 MiB | 1.08 s | 1.28 s | 2.45 s | 3.78 s | 5/12 | 2/12, 1 correct | 0 |
| Qwen3-0.6B Q8_0 | 639,446,688 | 799.9 MiB | 3.70 s | 3.75 s | 1.89 s | 4.02 s | 4/12 | 2/12, 1 correct | 2 |

Server-ready time is measured from process launch to HTTP health. This is a process start on a VM where the model files had just been used, so the operating system could cache them. First request includes initial client work. Warm median includes 11 later requests and any timeouts. RSS is the Linux server process high-water mark. Windows wall time and memory may differ.

Each case has a labeled expected choice. Four have a header, four are headerless data, and four are spaced prose. RC4's default preview matched 4/12. Scoring the displayed result after falling back to RC4 on abstention or timeout gives SmolLM2 4/12 and Qwen3 5/12. Leaving a preview unchanged also preserves whatever loose-column interpretation RC4 had already made. This is a small exploratory test. Neither model gave consistently useful suggestions.

The first, longer prompt measured 3.41 s and 3.38 s warm medians and 3/12 and 2/12 exact decisions, respectively. The final shorter prompt increased abstention, improved the exact decision scores, and lowered both medians. The smaller SmolLM2 is the suggested download for optional experimentation because it required less memory, had the faster first result and timed out zero times in this run. Neither checkpoint is bundled, auto-configured or recommended for repeated production use. The suggestion must be reviewed and remains disabled by default.

Repeat on Linux after building Check in Release with `python model_eval.py /path/to/llama-server /path/to/smollm2.gguf /path/to/qwen3.gguf`. This starts and stops a trusted local runtime for each file. Port 18081 must be free. The only inference input is the synthetic fixture set.

### Actual short-prompt run

```text
smol.gguf bytes=386404992 ready_ms=1075.45 idle_kib=460244 peak_kib=472648
items-h Header baseline=Data baseline_ms=149.58 result=Keep state=NoSuggestion ms=1278.67
status-h Header baseline=Data baseline_ms=0.19 result=Keep state=NoSuggestion ms=1139.50
codes-h Header baseline=Data baseline_ms=0.59 result=Keep state=NoSuggestion ms=2111.83
formula-h Header baseline=Data baseline_ms=0.47 result=Header state=Suggested ms=2765.71
scores-d Data baseline=Data baseline_ms=0.11 result=Header state=Suggested ms=3068.70
logs-d Data baseline=Data baseline_ms=0.12 result=Keep state=NoSuggestion ms=3783.60
products-d Data baseline=Data baseline_ms=0.12 result=Keep state=NoSuggestion ms=2564.98
arrays-d Data baseline=Data baseline_ms=0.10 result=Keep state=NoSuggestion ms=3273.79
sentences-k Keep baseline=Data baseline_ms=0.08 result=Keep state=NoSuggestion ms=1813.58
split-k Keep baseline=Data baseline_ms=0.31 result=Keep state=NoSuggestion ms=2446.70
letter-k Keep baseline=Data baseline_ms=0.95 result=Keep state=NoSuggestion ms=2097.44
verse-k Keep baseline=Data baseline_ms=0.06 result=Keep state=NoSuggestion ms=1312.28
Correct 5/12, RC4 preview 4/12, suggested 2/12, correct suggestions 1/2, warm median 2446.70 ms, warm max 3783.60 ms
SHA-256 48ab3034d0dd401fbc721eb1df3217902fee7dab9078992d66431f09b7750201
qwen.gguf bytes=639446688 ready_ms=3698.79 idle_kib=813840 peak_kib=819124
items-h Header baseline=Data baseline_ms=881.55 result=Header state=Suggested ms=3750.06
status-h Header baseline=Data baseline_ms=3.47 result=Keep state=NoSuggestion ms=2868.67
codes-h Header baseline=Data baseline_ms=0.39 result= state=TimedOut ms=4023.98
formula-h Header baseline=Data baseline_ms=2.29 result= state=TimedOut ms=4000.65
scores-d Data baseline=Data baseline_ms=0.08 result=Keep state=NoSuggestion ms=3538.14
logs-d Data baseline=Data baseline_ms=0.11 result=Keep state=NoSuggestion ms=1717.76
products-d Data baseline=Data baseline_ms=0.12 result=Keep state=NoSuggestion ms=1885.48
arrays-d Data baseline=Data baseline_ms=0.11 result=Keep state=NoSuggestion ms=1827.51
sentences-k Keep baseline=Data baseline_ms=0.07 result=Keep state=NoSuggestion ms=1332.59
split-k Keep baseline=Data baseline_ms=0.12 result=Keep state=NoSuggestion ms=1887.17
letter-k Keep baseline=Data baseline_ms=0.13 result=Header state=Suggested ms=1664.46
verse-k Keep baseline=Data baseline_ms=0.06 result=Keep state=NoSuggestion ms=2135.76
Correct 4/12, RC4 preview 4/12, suggested 2/12, correct suggestions 1/2, warm median 1887.17 ms, warm max 4023.98 ms
SHA-256 9465e63a22add5354d9bb4b99e90117043c7124007664907259bd16d043bb031
```

---

## Inherited deterministic RC4 conversion timings

Release build on the shared Linux cloud VM using .NET SDK 10.0.405. Run the same harness with `dotnet run --project Bench -c Release`. The readings vary with CPU load, JIT compilation, scheduling and garbage collection.

The first table measures conversion and any UTF-8 publication buffers. Cases have 10–30 warmups and an explicit collection outside the samples. P95 uses nearest rank. Allocation counts managed bytes on the calling conversion thread. The second table uses synthetic clipboard and focus adapters with the timed worker. Each case has 20 warmups. The previous restoration and worker settlement finish before timing the next request. Windows clipboard calls, the key event, UI scheduling and the receiving app are outside the measurement.

RC3's earlier run prepared 1,639 of 1,640 requests. The only missed request was in the 10,087-unit Excel case, whose longest time was 41.987 ms. RC3 did not record the branch. A deterministic RC4 test forces the same fixture to reach the 35 ms cutoff after reading and again just before committing. Both bypasses forward the original event once and leave the synthetic clipboard untouched. The next attempt prepares the data. RC4's benchmark separately counts timeouts, busy workers and unexplained refusals. A busy-worker condition is also covered by an independent delayed-reader test.

The 35 ms budget is a decision cutoff. OS scheduling can delay the return beyond it. The automatic input limit is 12,000 UTF-16 units. Markdown CF_HTML preview is explicit and is measured separately.

Runtime .NET 10.0.16 on Debian GNU/Linux 13 (trixie) X64. Logical CPUs reported by .NET 2.

| Input | Target | UTF-16 units | Runs | Median ms | P95 ms | Max ms | Allocated KiB/run |
|---|---|---:|---:|---:|---:|---:|---:|
| Markdown | Word | 294 | 400 | 0.466 | 2.708 | 34.833 | 40.2 |
| Terminal | Word | 214 | 400 | 0.072 | 1.211 | 10.071 | 13.7 |
| Terminal | WhatsApp | 214 | 400 | 0.056 | 1.204 | 10.652 | 5.0 |
| Wide TSV | Excel | 8500 | 180 | 8.579 | 65.707 | 117.335 | 714.5 |
| Near auto limit | Word | 10087 | 100 | 3.777 | 34.731 | 54.085 | 951.5 |
| Near auto limit | Excel | 10087 | 100 | 4.616 | 45.192 | 167.287 | 645.7 |
| Dense 6,000 cells | Excel | 11999 | 60 | 7.358 | 41.877 | 133.201 | 2338.9 |
| Max 20,000 cells | Excel | 39999 | 20 | 23.565 | 84.606 | 205.285 | 7681.0 |
| Large preview | Word | 185947 | 25 | 20.163 | 60.023 | 87.012 | 7644.0 |
| Large preview | Plain | 185947 | 25 | 5.292 | 35.984 | 408.683 | 3143.4 |
| Malformed inline | Word | 199000 | 20 | 12.507 | 35.505 | 40.138 | 5285.0 |

Peak process working set observed 111.8 MiB. Output length checksum 163306586.

Simulated paste dispatch including timed worker, format conversion and byte buffers. Restore runs between samples.

| Input | Target | UTF-16 units | Trials | Prepared | Median ms | P95 ms | Max ms |
|---|---|---:|---:|---:|---:|---:|---:|
| Markdown | Word | 294 | 400 | 400 | 0.514 | 3.443 | 8.058 |
| Terminal | Word | 214 | 400 | 400 | 0.112 | 1.749 | 6.442 |
| Terminal | WhatsApp | 214 | 400 | 400 | 0.022 | 1.092 | 6.726 |
| Wide TSV | Excel | 8500 | 180 | 178 | 2.651 | 13.213 | 86.519 |
| Near auto limit | Word | 10087 | 100 | 100 | 2.115 | 10.923 | 18.310 |
| Near auto limit | Excel | 10087 | 100 | 100 | 1.531 | 4.968 | 18.988 |
| Dense 6,000 cells | Excel | 11999 | 60 | 56 | 7.495 | 36.148 | 73.466 |

Bypasses with unchanged synthetic clipboard. Deadline 6, worker busy 0, unexplained 0.
Markdown preview CF_HTML 1646 bytes across 200 runs. Median 0.451 ms, P95 3.457 ms, max 22.527 ms.
