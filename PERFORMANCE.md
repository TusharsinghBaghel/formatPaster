# Conversion latency

One recorded Release run on a shared Linux cloud VM, .NET SDK 10.0.405. Run `dotnet run --project Bench -c Release` to reproduce the method. Numbers vary with JIT compilation, GC, scheduling and CPU contention.

The first table measures Reader and Writer output, including byte serialization of Word fragments. Each case has 10–30 warmups before measurement and an explicit garbage collection outside timing. Percentiles use sorted elapsed wall time from Stopwatch. Allocation is per-thread managed allocation for the measured conversion loop. Peak working set includes runtime and JIT overhead.

The second table exercises the automatic session, a timed worker and synthetic clipboard byte buffers after the converter has warmed up. Each case has 20 additional warmups. Fake focus and clipboard methods exclude native APIs, actual keyboard dispatch and receiver rendering. The clocks do not measure end-to-end Windows paste latency.

All 1,580 simulated requests in this run prepared within the worker policy. The standalone 10,087-unit Word case also had a 41.9 ms P95 and a 122.4 ms outlier earlier in this process. A slow or cold request may bypass formatting. The 35 ms check is a preparation cutoff, not an OS scheduling guarantee. Inputs over 12,000 units go through manual preview only.

Runtime .NET 10.0.16 on Debian GNU/Linux 13 (trixie) X64. Logical CPUs reported by .NET 2.

| Input | Target | UTF-16 units | Runs | Median ms | P95 ms | Max ms | Allocated KiB/run |
|---|---|---:|---:|---:|---:|---:|---:|
| Markdown | Word | 294 | 400 | 0.335 | 0.612 | 4.003 | 40.0 |
| Terminal | Word | 214 | 400 | 0.069 | 0.224 | 1.372 | 13.5 |
| Terminal | WhatsApp | 214 | 400 | 0.049 | 0.097 | 0.551 | 5.0 |
| Wide TSV | Excel | 8500 | 180 | 0.604 | 0.922 | 9.478 | 201.9 |
| Near auto limit | Word | 10087 | 100 | 8.069 | 41.931 | 122.439 | 951.4 |
| Near auto limit | Excel | 10087 | 100 | 2.529 | 11.993 | 38.436 | 281.4 |
| Large preview | Word | 185947 | 25 | 26.209 | 116.804 | 165.126 | 7644.3 |
| Large preview | Plain | 185947 | 25 | 7.044 | 46.230 | 54.966 | 3144.3 |
| Malformed inline | Word | 199000 | 20 | 17.443 | 49.900 | 109.489 | 5285.1 |

Peak process working set observed 100.2 MiB. Output length checksum 57227632.

Simulated paste dispatch including timed worker, format conversion and byte buffers. Restore runs between samples.

| Input | Target | UTF-16 units | Trials | Prepared | Median ms | P95 ms | Max ms |
|---|---|---:|---:|---:|---:|---:|---:|
| Markdown | Word | 294 | 400 | 400 | 0.570 | 2.804 | 6.005 |
| Terminal | Word | 214 | 400 | 400 | 0.097 | 0.914 | 3.391 |
| Terminal | WhatsApp | 214 | 400 | 400 | 0.013 | 0.061 | 3.291 |
| Wide TSV | Excel | 8500 | 180 | 180 | 1.044 | 3.372 | 10.813 |
| Near auto limit | Word | 10087 | 100 | 100 | 1.855 | 6.754 | 13.393 |
| Near auto limit | Excel | 10087 | 100 | 100 | 1.604 | 3.421 | 4.739 |
