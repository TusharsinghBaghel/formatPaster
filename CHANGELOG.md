# PasteLens release notes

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
