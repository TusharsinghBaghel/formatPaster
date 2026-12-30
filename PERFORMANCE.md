# RC4 conversion timings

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
