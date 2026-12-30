# RC3 conversion timings

These measurements come from a shared Linux cloud VM running the Release harness with .NET SDK 10.0.405. Reproduce the method with `dotnet run --project Bench -c Release`. The readings can change with JIT compilation, CPU contention, scheduling and garbage collection.

The first table measures reading, conversion and, where applicable, UTF-8 serialization of Word CF_HTML or spreadsheet XML. Each case has 10–30 warmups, then an explicit garbage collection outside timing. P95 uses the nearest rank in elapsed wall times from Stopwatch. Allocation measures managed bytes on the conversion thread. Peak working set also includes runtime overhead.

The second table models a paste using the timed worker, synthetic focus and clipboard adapters and byte buffers for the new and previous data. It warms up 20 times per case. Restoration occurs between samples. **Windows clipboard calls, the physical key event and the receiving application are outside this measurement.**

An initial six-case run prepared 1,580 of 1,580 simulated requests. The expanded run below added dense and maximum-size spreadsheet cases and prepared **1,639 of 1,640** requests. One near-limit Excel request bypassed preparation. The longest measured request in that row was about 42 ms. The 35 ms budget is a decision cutoff. A blocked thread can return later. The 185,947-unit manual Word case had a 174.6 ms outlier. Large manual previews can take perceptible time.

Input units count UTF-16 code units. The automatic path caps input at 12,000 units. The large manual cases never enter the simulated paste table.

Runtime .NET 10.0.16 on Debian GNU/Linux 13 (trixie) X64. Logical CPUs reported by .NET 2.

| Input | Target | UTF-16 units | Runs | Median ms | P95 ms | Max ms | Allocated KiB/run |
|---|---|---:|---:|---:|---:|---:|---:|
| Markdown | Word | 294 | 400 | 0.224 | 0.463 | 2.286 | 40.2 |
| Terminal | Word | 214 | 400 | 0.036 | 0.185 | 3.393 | 13.7 |
| Terminal | WhatsApp | 214 | 400 | 0.027 | 0.130 | 0.719 | 5.0 |
| Wide TSV | Excel | 8500 | 180 | 2.774 | 7.284 | 40.866 | 714.4 |
| Near auto limit | Word | 10087 | 100 | 2.920 | 4.234 | 32.011 | 951.3 |
| Near auto limit | Excel | 10087 | 100 | 1.873 | 2.923 | 34.930 | 624.9 |
| Dense 6,000 cells | Excel | 11999 | 60 | 3.842 | 7.553 | 35.317 | 2329.9 |
| Max 20,000 cells | Excel | 39999 | 20 | 14.443 | 23.291 | 24.300 | 7680.9 |
| Large preview | Word | 185947 | 25 | 10.768 | 96.256 | 174.594 | 7643.5 |
| Large preview | Plain | 185947 | 25 | 3.279 | 5.716 | 6.222 | 3143.4 |
| Malformed inline | Word | 199000 | 20 | 5.723 | 11.467 | 39.744 | 5286.2 |

Peak process working set observed 104.3 MiB. Output length checksum 163306586.

Simulated paste dispatch including timed worker, format conversion and byte buffers. Restore runs between samples.

| Input | Target | UTF-16 units | Trials | Prepared | Median ms | P95 ms | Max ms |
|---|---|---:|---:|---:|---:|---:|---:|
| Markdown | Word | 294 | 400 | 400 | 0.260 | 0.498 | 12.663 |
| Terminal | Word | 214 | 400 | 400 | 0.045 | 0.077 | 0.545 |
| Terminal | WhatsApp | 214 | 400 | 400 | 0.013 | 0.018 | 0.151 |
| Wide TSV | Excel | 8500 | 180 | 180 | 1.400 | 7.491 | 33.705 |
| Near auto limit | Word | 10087 | 100 | 100 | 1.136 | 4.653 | 24.863 |
| Near auto limit | Excel | 10087 | 100 | 99 | 1.081 | 10.337 | 41.987 |
| Dense 6,000 cells | Excel | 11999 | 60 | 60 | 3.320 | 6.906 | 7.649 |
