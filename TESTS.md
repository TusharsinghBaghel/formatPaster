# Release checks • RC1

## Automated on Linux x64

- [x] SDK 10.0.405, C# Release harness, 14,966 passing assertions. These are cumulative assertions, not independent end-user scenarios.
- [x] 1,012 reader checks including 1,000 seeded TSV round trips, escaped pipes, code fences, terminal color escapes, Unicode and ASCII boxes, uneven rows and blank cells.
- [x] 9,025 cumulative through rendering. Includes 2,000 deterministic randomized inputs, UTF-8 fragment byte slices, Unicode, escaped markup, safe links, Markdown preservation and guarded spreadsheet cells. Excel rejects some inputs containing embedded tabs. The fuzz harness tolerates ArgumentException for Excel with tab-containing input.
- [x] 13,725 cumulative through 100 repetitions of 16 mocked desktop scenarios. Includes disabled, unknown, rich, locked, over time budget, stale focus, newer clipboard, ordinary, valid, restore retry, recopy, oversized, ragged and named destinations.
- [x] 14,354 cumulative after literal cell and size-limit regressions and 100 rapid destination-switch sequences. Final 14,966 after keyboard modifier combinations, injected events, unrelated input and embedded formatting checks.
- [x] 26 separate CLI invocations with independently parsed HTML structure, Unicode offsets, five table encodings, Excel bytes, chat, headings, lists, code, Markdown, invalid input and exit statuses.
- [x] Self-contained win-x64 publish. Packaging checks PE signature and machine type, core files, unique paths and ZIP CRC. No Windows program executed on Linux.

## Defects addressed

Two-row spaced tables with a rule were skipped. Rapid destination changes could reuse a temporary conversion. Preview output could be converted twice. Excel could strip literal emphasis. Embedded markers could damage identifiers. Unknown column counts could lead to partial tables. Added guards, state handling or literal fallback for these cases. Native clipboard metadata and preview integration still need hands-on checks.

## Windows smoke test • pending

Use only sample.md and disposable documents. Record Windows build, app version, destination mode, output and unexpected delays.

- [ ] Launch extracted app without elevation. Check one tray instance, keyboard navigation, Narrator, high contrast, display scaling, Escape, shortcut conflict and exit. Confirm Ctrl+V is native before opt-in and after exit.
- [ ] Preview raw sample text, switch profiles, toggle inference and check HTML source. Copy new text while preview is open. Confirm replacement refuses stale data.
- [ ] Enable seamless mode. Copy plain source in a text editor. Word should show a larger title, smaller subtitle, bullets and editable cells. Edit one cell. Verify original clipboard text returns after two seconds.
- [ ] Select just the Markdown table for Excel. Check three separate columns. Inspect the formula bar and confirm 00071 retains zeros, =1+1 does not evaluate and +42 stays text. Note any visible apostrophe. Stop using automatic Excel conversion if these checks fail.
- [ ] Check classic/plain Notepad, then Markdown-enabled Notepad via manual override. Verify source markers versus rendered view.
- [ ] Paste into an unsent WhatsApp draft. Check heading emphasis, links and narrow screen wrapping. Delete the draft. Use manual override for Web.
- [ ] Try unknown app, image, rich browser selection, clipboard contention, immediate recopy, rapid app changes, held Ctrl+V and disabling during restoration. Check native bypass and newer-copy preservation. Verify no history additions from generated writes with Windows history enabled.
- [ ] Timings and clipboard ownership require real Windows validation. If input stalls or a destination behaves unexpectedly, disable seamless mode and use explicit preview.
