# Verification record for RC2

## Passed on Linux x64

The Release harness reports **17,379 checks across nine groups**. This includes assertions within scenarios and deterministic repetitions. It does not represent 17,379 different user workflows. Only synthetic inputs were used.

| Group | Passed | What it checks |
|---|---:|---|
| Baseline | 14,978 | Original cases, 1,000 seeded TSV round trips, 2,000 randomized strings checked for valid CF_HTML offsets and guarded text, repeated simulated adapter transitions, shortcut filters and limits. Removed a broad exception allowance for tabbed fuzz inputs. |
| Independent RC1 audit | 84 | The identical fixture set initially had 33 passes and 51 failures before fixes. Some failures shared the same defect. |
| Transactions | 49 | Owner and version changes before reading, injected publication failures and rollback failures, rich format priority, before-start and in-progress read timeouts, stale control or owner, blocked recovery and timed-worker disposal. |
| Physical event flow | 405 | Single forwarding, preserved next-hook result, downstream key suppression, reentry, disabled mode, unavailable data and stale focus across five target classes. No key injection is implemented. |
| Race sequences | 132 | Four targeted cases and 128 seeded paths of 100 state transitions each. Recopy, locks, changing app and child focus, enabled state, explicit retry and later restoration. |
| Excel | 1,076 | 512 generated selections checked through automatic and manual paths, mixed heading and table, negatives, dates, leading zeros, apostrophes, formula text, record separators and length boundaries. |
| Document structure | 371 | Parsed HTML structure, mixed nested lists, code, non-active markup, URL safety, optional Markdown pipes, Unicode display widths and generated grids. |
| Terminal tables | 228 | 12 synthetic styles across LF, CRLF and CR, additional malformed inputs, ambiguous columns, diagram preservation and adjacent grids. |
| Boundaries | 56 | Bad Unicode and controls, literal source, aggregate table size, admissible columns, max length, terminal escapes and malformed delimiter runs. |

Other checks reported separately

- **51 CLI processes** via verify.py. These start the actual command-line entry point, check return codes, interpret CF_HTML byte offsets and parse markup with an independent XML parser. Cases include sample.md, Unicode, formula guards, malformed links, headers, lists, box tables and an oversized stream.
- **22 source checks** via inspect_release.py. They look for expected implementations and forbidden APIs such as input injection, shell launch or network clients in product sources. These narrow static checks are not a proof of privacy, performance or correct OS behavior.
- **Windows cross-build** with .NET 10.0.405 SDK. The release packer validates both x64 PE headers and GUI versus console subsystem, nine icon resources, matching app and test dependencies, runtime notices, duplicate paths and ZIP CRCs. It builds from an allowlist copied into an empty temporary directory.
- **Latency** via Bench. See PERFORMANCE.md for raw timings, outliers, sizes and boundaries of the measurement.

## Independent application imports

Headless LibreOfficeDev 26.8.0.0.alpha0 on Linux imported actual CLI payloads. The test used files in an isolated temporary profile. It did not exercise the Windows clipboard or Microsoft Office.

- Writer imported the byte range from StartHTML to EndHTML into a DOCX with two real heading levels and a native 3×3 table. XML checks verified all nine values, accented text, Japanese and emoji, literal code, list text and absence of field instructions. A rendered page was also inspected for larger headings, nested bullets, rows and column boundaries.
- Calc imported tab-separated UTF-8 with special-number and formula detection enabled. The control expression `=1+1` evaluated to 2. The guarded output produced nine strings and zero formulas. **All nine leading apostrophes were visible** in that import path. This is evidence for the tested path only. Excel import behavior still needs verification.
- Run `python interop.py` after building the CLI, or `python build.py --with-libreoffice` with soffice on PATH. [LibreOffice CSV filter options](https://help.libreoffice.org/latest/en-US/text/shared/guide/csv_params.html) document the formula-import control.

## Pending on Windows

The two optional native tests compile. Neither was executed here. They contain 10 preview assertions and 13 native clipboard assertions, excluded from all Linux counts above. Windows keyboard timing, low-level hook installation/removal, clipboard metadata and ownership, Ctrl+V handling, actual Office editability and formula behavior, Notepad rendering, WhatsApp clients, Narrator, high DPI and keyboard-only use require the checklist in WINDOWS.md. A skip, inaccessible UI or Linux approximation does not count as a native pass.
