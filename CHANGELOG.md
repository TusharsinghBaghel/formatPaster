# PasteLens release notes

## RC4.1 alpha

- Add explicitly requested local classification for ambiguous space-separated tables. The model returns one bounded decision and PasteLens renders the original cells.
- Keep the normal paste hook and deterministic conversion independent of model availability. Cancel a suggestion on focus, clipboard or profile changes.
- Ship a CPU-only setup guide and synthetic loopback and model benchmarks. The portable ZIP contains no inference runtime or weights.

## RC4

- Convert supported browser and Office CF_HTML to Markdown in preview. Keep plain Unicode available in Original. Unsupported rich selections use a labeled code block instead of silently dropping structure.
- Convert standalone terminal tables and TSV to Markdown. Preserve Windows paths, backticks and dashes in framed tables. Keep possible wraps as literal text when row boundaries are unclear.
- Decode clearly quoted rectangular TSV into literal spreadsheet cells, including embedded line breaks and tabs. The Unicode fallback continues to guard every nonempty field and shows those delimiters as escapes.
- Add a default synthetic Windows diagnostic with no clipboard access. Require the optional clipboard test to hold a synthetic stamp before every read. Classify cutoff and busy-worker bypasses in the benchmark.

## RC3

### Spreadsheet fidelity

- Publish XML Spreadsheet text cells ahead of guarded Unicode TSV. Preserve literal values, including signs, padded IDs, dates, whitespace and formula-shaped strings. No active formulas or Excel HTML are generated. The CLI exposes the typed variant with `Excel --xml`.
- Guard a broader set of date, exponent, percentage and decimal patterns. Enforce the aggregate 20,000-cell limit across tables and associated text.
- Calc readback preserved 48 of 48 strings. The TSV fallback still displayed leading apostrophes. Excel format selection remains unverified.

### Formatting and ambiguity

- Added UTF-8 context information and CRLF normalization to the Word transfer. Kept ordered-list semantics even when the fallback text is unchanged.
- Kept multiline markup source and literal RTF inert. Left oversized or suspicious URLs as text. Validated delimiter balance, frame corners and divider counts. Detached trailing prose and adjacent Markdown from ASCII frames.
- Clarified WhatsApp Windows limitations. Notepad keeps its plain default and explicit Markdown option.

### Paste and preview

- Require the exact restore receipt before preparing for a changed destination. Recheck pause permission before clearing. Preserve typed and HTML data for rollback. Distinguish an unresolved restore from an idle session.
- Skip standard dialogs, password-style edits, menu states and cross-process focus. The optional hook remains off by default. No event replay or automatic send.
- Bind preview to the requested clipboard identity and focused control. Reopening on a newer copy discards stale output. A previous manual result cannot be reformatted under the same profile and clipboard version.
- Keep whole text elements at the preview cutoff. Reuse conversion results during HTML inspection, enable per-monitor DPI handling and add accessible output labels.
- Added synthetic LibreOffice readback and display probes, six new core test groups and expanded Windows diagnostics. See [TESTS.md](TESTS.md) for Linux evidence and [WINDOWS.md](WINDOWS.md) for unverified native checks.

## RC2

This iteration concentrates on correctness, fallback and testability. It does not add a service, account, online conversion or clipboard history.

### User-visible changes

- Preview moved from Ctrl+Alt+V to **Ctrl+Alt+Shift+V** to preserve Office Paste Special. The shortcut can conflict with other tools. Double-click the tray icon as a fallback.
- A blue clipboard icon with a green clip distinguishes the utility. Opening the app normally shows no startup balloon. Preview uses the caret or pointer position, cancels explicitly on Escape and exposes named controls and a polite live status. Native accessibility still needs testing.
- Word gets HTML before plain text, nested lists and corrected inline code. CJK, combining marks, emoji, flags and joined emoji use estimated terminal widths. Chat tables avoid stray emphasis markers within monospaced text.
- Confirmation rules recognize common unframed terminal separators, heavy boxes, adjacent tables, double-backtick cells and mixed heading/table selections. Uneven or suspicious boundaries remain literal or bypass. Raw tags, escaped links, image syntax, credential-bearing URLs and malformed destinations are not promoted to active links.
- Excel preserves literal TSV even on a single row, guards signed and formula-shaped text, handles padded or long IDs, and preserves table structure beside headings and list text. Numeric strings remain deliberately textual. The leading apostrophe can be visible.

### Reliability changes

- Dedicated opt-in hook thread with one time-limited read/convert worker. Native key events are forwarded once. If the next hook suppresses the key the utility requests immediate rollback. No replay or injected typing.
- Recheck clipboard owner, version, Unicode, top-level window and child focus. Reuse a matching temporary payload on repeat, restore early on target changes, drop pending work on recopy and cap retries. Remember only a stamp after failed restoration to prevent double guarding.
- Reserve rollback buffers before clearing. Remove partial format sets on failed publication. Externally marked private data bypasses automatic handling. Windows clipboard operations remain best effort.
- Limit CLI reads before parsing, reject broken Unicode, cap the total cell count and bound table padding. Original and Markdown bypass table inference.
- Added independent tests and real import checks in LibreOffice. Added Windows-only native checks for later execution. The source build uses clean directories and includes a timing harness.
