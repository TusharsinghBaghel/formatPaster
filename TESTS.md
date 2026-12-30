# RC4.1 alpha verification

RC4.1 retains the RC4 suite below and adds 54 core assertions and 12 loopback HTTP cases. The full suite contains 20 groups, 18,123 assertions, 83 black-box CLI calls and 37 static checks. The loopback server in the test receives synthetic rows and checks strict responses, no credentials, refusal of redirects and oversize payloads, malformed JSON and timeout. Mocked assist checks cover stale results, focus, adversarial content, cancellation and exact Word, Excel and Markdown value preservation. The headless application imports test the deterministic RC4 formats.

The Windows diagnostic includes four synthetic preview checks in addition to its RC4 checks. Its Windows execution, along with actual clipboard and Office validation, remains pending. Model timings and output quality are in PERFORMANCE.md.

## Inherited RC4 evidence

**Linux x64 tests passed. Windows application testing is pending.** All fixtures use synthetic data. The portable build is an unsigned Windows x64 release candidate.

## What failed and what changed

| Observed failure | Correction and verification |
|---|---|
| Calc displayed the RC2 guard before every nonempty field. A candidate HTML table with Excel-specific formatting hints evaluated two expressions in Calc. | Generate XML Spreadsheet text cells with an explicit text number format. Keep guarded TSV as fallback. Actual XML import preserved 48 of 48 values with zero added apostrophes and zero formulas. HTML was excluded from the spreadsheet profile. |
| A failed restore could lose the new typed rollback representation. A same-owner recopy during restoration could be converted under the previous request. | Allocate both variants before clearing. Keep the generated rich representation for rollback. A destination switch needs the exact successful restore receipt. Tests inject failures at format boundaries and copy before and after receipt creation. |
| Failed or expired restoration could appear settled. A last-moment pause could allow a pending write. | Remember only the failed clipboard identity and block reprocessing it. Recheck authorization immediately before clearing. A fresh copy can proceed. |
| Multiline HTML and literal RTF could activate Markdown links. Long and control-like URLs were promoted to links. Code could use LF within a CRLF transfer. Ordered lists with unchanged fallback text could lose their structure. | Keep markup source inert, limit active link targets, normalize generated Word line endings, declare UTF-8 and preserve list semantics. Test every byte range across four locales. The original UTF-8 byte counts were already correct in the tested cases. |
| A closed ASCII table absorbed following pipe prose. Merged borders, incomplete frames and unmatched code markers could become incorrect cells. | Check row boundaries, corners, divider roles, closure and column counts. Fourteen malformed cases, five trailing prose cases, three adjacent-table combinations and valid row rules now pass. |
| A late preview could appear over another child control or show a different clipboard version. The preview could split a grapheme. A repeated manual replacement could add a second guard or discard rich data. | Check child, process and clipboard identity across the preview handoff. Truncate at text elements. Suppress repeat replacement of the same profile and exact version. |
| A recognized host may own a Windows dialog or password-style field. | Check class, style and GUI state before automatic conversion. Simulated field and input flags pass. The Windows test includes a real synthetic password control for later verification. |

RC4 also resolved three concrete data defects. Markdown preview had returned Unicode unchanged, losing rich-copy structure. A backslash could cause a table border to become part of a cell. Quoted TSV could split a logical cell into separate rows or fields. The new tests assert both the resulting structure and the values. Ambiguous terminal wraps and unsupported rich formats are kept as literal text.

## Independent application evidence

Headless LibreOfficeDev 26.8.0.0.alpha0 on Linux imported bytes emitted by the Release CLI, using a fresh local profile. These checks concern files and imported document structure. They cannot establish which clipboard format Excel or Word selects.

- **Calc XML.** An 8×6 matrix of strings included dates, signed numbers, long IDs, leading zeros, whitespace-only and empty cells, literal apostrophes, combining characters, emoji, formula text and strings resembling XML tags. Readback from flat ODS checked actual text including encoded spaces, cell type and absence of formulas, merges or active links. All 48 values matched. A separate XML formula control calculated 2.
- **Calc multiline XML.** All 15 values matched in a separate five-row matrix. Embedded tabs, line breaks, quotes and a formula-like continuation stayed in their original logical cells. No formulas were present.
- **Pandoc GFM.** The actual CLI output from a synthetic browser selection was rendered and checked for heading, literal markers, link destination, nested list start, code and editable HTML table cells.
- **Calc display.** A separate 4×4 file was auto-detected without specifying the XML filter. All 16 values matched on readback and in a PDF text check. The rendered page visibly retained `00071`, `=1+1`, `-25.00`, `+00.50`, `1E03` and `3/4`.
- **Calc fallback.** A tab-separated UTF-8 import enabled formula evaluation. The control `=1+1` calculated 2. All nine guarded fields were strings, with zero formulas. **Nine leading apostrophes remained visible.** This limitation persists if an importer selects and displays the guarded fallback.
- **Writer.** A DOCX generated from the declared HTML byte range contained two named heading levels, nine table cells with the expected values, Unicode, multiline code and list text. Relationships contained one intended hyperlink. An RTF-like source link stayed literal. No field instructions or embedded images were present. A separate rendered page from sample.md showed two different heading sizes, both tables, bullets and a link.

Run `dotnet build Cli -c Release`, then `python interop.py`. For the second display fixture use `python render_qa.py out/display-check` with LibreOffice and Poppler on PATH. Inspect both PNGs in a new output directory. The latter probe checks the rendered text and creates PDFs and PNGs without including any real clipboard contents.

## Automated coverage

There are **19 C# groups and 18,069 passing assertions**. Most are repeated checks within generated inputs or state transitions. The group descriptions and application imports are more useful than the assertion sum for judging coverage.

| Group | Assertions | Coverage |
|---|---:|---|
| Baseline | 14,978 | Includes 1,000 seeded TSV cases, 2,000 random strings, simulated adapter flows, input filtering and limits. |
| Independent RC1 audit | 84 | Original reproductions spanning structure, Excel, events, recovery and unsupported input. |
| Transactions | 63 | Publication order, preclear refusal, partial writes, rollback, stale focus and timed readers. |
| Hook flow | 405 | 17 scenarios across five process categories including reentry, suppression and exactly-once forwarding. |
| Race sequences | 132 | Four targeted cases and 128 seeded sequences of 100 events, including locks, switching, retry and recopy. |
| Recovery | 21 | Same-owner races, unresolved output, last-moment disable or pause, lost focus and a throwing forwarder. |
| Preview | 77 | Profile detection, stale requests, failed restoration, grapheme cutoffs and repeat protection. |
| Focus and intent | 28 | Nineteen simulated Windows surface cases and nine keyboard flag combinations. |
| Spreadsheet text | 1,076 | Includes 512 generated matrices through manual and automatic paths, literal guards and record boundaries. |
| Typed spreadsheet | 131 | Typed XML compared with the same expected matrix as TSV, automatic coercion risks, signed numbers, XML escaping, blank fields and maximum sizes. |
| Clipboard payload | 108 | CF_HTML ranges with multibyte text and locales, control-like links, raw markup, code lines and lists. |
| Table boundaries | 71 | Irregular frame refusal, mixed prose, neighboring grids, balanced code and escaped pipes. |
| Document structure | 371 | Parsed HTML, nested lists, Unicode widths, URL rules and generated tables. |
| Terminal tables | 228 | Twelve styles across LF, CRLF and CR, with ambiguous data and diagram fallbacks. |
| Portable diagnostic core | 11 | Same 10,087-unit Excel input as the benchmark. Cutoff after read and before commit, successful retry, focus, forwarding and restoration. |
| Markdown conversion | 21 | Synthetic browser and Office CF_HTML, UTF-8 offsets, source selection, fallback, quoted TSV, terminal grids and original Markdown. |
| Quoted spreadsheet | 119 | Includes 96 generated rectangular matrices with formulas, punctuation, breaks and tabs, plus malformed inputs and size limits. |
| Terminal fidelity | 89 | Five frame styles with indentation, Unicode, blank keys, wrapping and literal backticks and backslashes. |
| Boundaries | 56 | Input limits, invalid Unicode, controls, aggregate size and pathological delimiter runs. |

The following checks are recorded separately.

- **83 CLI processes** start the real command-line entry point. Python independently checks exit status, exact bytes, markup, XML data, sample.md and rejection paths.
- **34 static source checks** inspect expected code patterns for privacy, focus, timing and publication order. These checks are limited and cannot prove OS behavior.
- **Build checks** inspect x64 Windows PE signatures, GUI and console subsystems, nine icon resources, matching dependencies, runtime notices, ZIP paths and CRCs. The packer uses a fresh allowlisted source directory.
- **Timing** is in [PERFORMANCE.md](PERFORMANCE.md). RC3 recorded one unexplained-at-the-time bypass out of 1,640. The current harness identifies deadline and busy-worker bypasses and checks that they leave the synthetic clipboard unchanged.

## Still to verify

The separate Windows diagnostic cross-builds with 33 default conditions and 21 optional clipboard conditions. Eleven portable conditions also run under Linux as part of the core suite. Neither run is included in the Linux totals. A skip is inconclusive. [WINDOWS.md](WINDOWS.md) covers actual hotkeys, ownership, focus, high DPI, Narrator, Office editability and formula detection, Notepad Markdown settings and WhatsApp draft rendering.
