# PasteLens RC4.1 alpha

PasteLens is a portable Windows x64 tray utility for pasting Markdown, terminal tables and plain text into a compatible destination. Conversion is local and deterministic. The tray app and separate diagnostic were cross-built on Linux. Windows integration is pending.

## Optional local AI

[Local AI setup](LOCAL%20AI.md) explains the experimental suggestion for eligible space-separated tables. It is off unless enabled for that process and runs only when requested in preview. Existing conversion and ordinary paste use their deterministic paths.

## Start in a blank document

1. Extract the entire ZIP to its own folder. Exit older copies. Run **app/PasteLens.exe** as a normal user. Look for the blue clipboard with a green clip in the notification area or tray overflow. The executable is unsigned. Follow device policy if Windows blocks it.
2. Open **sample.md** as plain text and copy it. Press **Ctrl+Alt+Shift+V** in the destination, or double-click the tray icon. A small modeless preview opens near the caret or pointer. No main window, installer, sign-in or startup service is required.
3. Use the arrow keys to choose a profile. Tab moves through the available controls. Alt+I toggles loose column inference. Alt+H shows Word HTML. **Escape cancels**. **Alt+R replaces all clipboard formats** with the full result. Return to the intended field and press Ctrl+V. Office keeps its Ctrl+Alt+V shortcut.
4. For regular **Ctrl+C and Ctrl+V**, right-click the tray icon and enable **Seamless Ctrl+V**. It starts off, lasts only for this session and pauses while preview is open. Copy the raw sample again, then paste in a blank document. A supported, unambiguous paste needs no popup. Turn the option off or choose Exit PasteLens to stop. Delete the extracted folder to remove the utility.

**Manual replacement persists** until the next copy. Reopen the same profile and version to inspect the current text without converting it twice. A different profile uses the current text representation. Recopy the source to recover its original formatting. The preview displays up to 24,000 UTF-16 units, ending at a whole text element. A truncation message applies only to the preview.

Run the [Windows checks](WINDOWS.md) before using important material.

## Where the text goes

| Profile | What PasteLens offers |
|---|---|
| Word | HTML with 24 to 12 point headings, editable table markup, emphasis, nested lists, code and explicit HTTP(S) links. Unicode fallback is shown by default. The app's paste settings matter. Try Keep Source Formatting. |
| Excel | Literal XML Spreadsheet cells followed by guarded Unicode TSV. The preview shows TSV. Compatible XML readers receive unprefixed values. The TSV fallback may display apostrophes. Excel's actual format choice is unverified. |
| Notepad / Plain | Readable text with heading hashes removed and estimated column widths. |
| Markdown | Converts supported browser and Office HTML, standalone terminal tables and TSV. Keeps existing Markdown. Paste the result into a Markdown editor or a compatible Notepad view. |
| WhatsApp | A text draft with bold headings, emphasis markers, readable list lines, visible URLs and monospaced tables when possible. Some marks may stay visible. Wide rows can wrap. PasteLens does not send the draft. |
| Original | The current clipboard Unicode text within input limits. Replacing with Original still removes all other formats. Use Escape to keep the entire clipboard unchanged. |

[Compatibility notes](COMPATIBILITY.md) explain the official documentation, tested behavior and unresolved questions for each profile.

### Excel values and safety

Tabs ordinarily separate cells and line breaks separate rows. In rectangular TSV, a field wrapped in double quotes can contain tabs and line breaks. One such field is required before the converter interprets quoting. An unclear selection is kept as physical fields with a note. General CSV is outside the grammar. A Markdown or terminal table becomes a cell matrix. Markdown cell contents are kept literal apart from escaped pipe separators. IDs, decimals, dates, signs and formula strings stay text in the XML data. Blank cells stay blank. Automatic routing also recognizes common coercion risks such as padded IDs, long digit strings, signed values, formula prefixes and date or exponent patterns. Unambiguous short positive integers outside a table can stay native.

Each nonempty TSV field gets a leading ASCII apostrophe. That includes ordinary text and legitimate formulas. Quoted TSV produces exact XML cell values with normalized line breaks. The guarded TSV displays embedded line breaks and tabs as literal \n and \t and doubles existing backslashes. Calc preserved all tested XML values exactly. Its separate TSV import displayed the added marks. Excel may choose either path or apply other settings. Test a blank sheet before relying on either.

**Protection applies only to generated Excel output.** Native paste can evaluate formulas, including when the automatic path bypasses on uncertainty, timeout or failure. Other profiles, text pasted in edit mode, subsequent editing and exports have different semantics. A receiving app can interpret pasted text. Inspect untrusted input in a plain editor first. Keep secrets, production data and live terminals out of testing.

### Converting to Markdown

Copy a browser or Office selection, open preview and choose **Markdown**. Review the Markdown source, replace the clipboard, then paste normally. The converter handles headings, paragraphs, nested lists, emphasis, code, HTTP(S) links and simple tables. Markdown tables use the first row of standalone TSV or terminal data as a header. Embedded cell breaks use `<br>` and embedded tabs show as `\t`. A Markdown renderer may display these differently.

Supported CF_HTML takes precedence within the Markdown profile. Preview requires a Unicode clipboard representation alongside the HTML so replacement can be checked and recovered. Original still gives the Unicode selection. Unsupported shapes, including merged or nested HTML tables, CSS-driven Office lists, images, malformed HTML and RTF-only copies, show a note and put the Unicode text in a code block. For terminal tables, a blank first column immediately after another row can indicate wrapping. PasteLens keeps those lines intact unless a row divider makes the boundary clear.

## Privacy and recovery

- The regular paste path uses local code. The optional local AI preview sends only the explicitly selected eligible rows to a separately launched loopback model. No external inference, keys, runtime downloads, telemetry, clipboard history or message sending. Clipboard data exists in memory during processing, while a preview is open or during a short restoration attempt. Managed memory is not guaranteed to be erased immediately.
- The optional keyboard hook runs on its own message thread. It checks physical Ctrl+V without Shift, Alt or Windows modifiers. It never records keystrokes, types text, presses Enter or replays an event. Other key events pass through.
- The automatic path recognizes WINWORD, EXCEL, Notepad and WhatsApp. Browsers, unknown hosts, common system dialogs, password-style edit controls and inconsistent focus use native paste. Custom controls and panes may be misclassified. Explicit preview is available for unknown targets.
- Only an explicit preview or recognized paste requests Unicode. The automatic path bypasses incoming rich, image, custom and externally marked private formats. Explicit preview captures Unicode and bounded CF_HTML under the same clipboard receipt. Only Markdown interprets the HTML fragment, using a local parser with a small set of supported tags. Source RTF, remote images, scripts and stylesheet files are never loaded. Generated links are limited to vetted HTTP(S) syntax up to 2,048 UTF-16 units. Review destinations before opening any link.
- A timed worker reads and converts. Late results cannot write. The owner, clipboard sequence, expected text, foreground window, focused child, pause state and deadline are checked before clearing. The app prepares native buffers for the replacement and recovery first.
- Temporary output requests exclusion from Windows clipboard monitoring. Other local software can still read it. After about 1.35 seconds PasteLens attempts to restore the prior Unicode if the exact version still belongs to it. Same-control repeats renew the interval. A paste in another destination requests early restoration. A newer copy wins, including during a destination switch. Locks allow retries for up to about ten seconds.
- After a failed recovery the stored source is released. Only clipboard identity is retained to avoid reprocessing a failed version. For an explicit replacement only its identity and profile are remembered. If a warning appears, copy the source again.

## Limits

Automatic conversion skips inputs over 12,000 UTF-16 units. Its 35 ms preparation budget cannot guarantee Windows response time. The OS can block, remove a slow hook or hold the clipboard while an owner renders data. An abandoned worker may still hold a read lock until the owner responds. Late consumers may see the original text. The OS chooses the physical paste receiver. Focus can still change after the last check.

Clipboard replacement is best effort. A crash, shutdown, failed native call or another lock can leave changed data. Restoration covers the previous Unicode text. It cannot reproduce original ownership, metadata or arbitrary binary formats. Recovery after a failed manual replacement of rich content is limited to text. Keep the source available.

Preview and CLI accept up to 200,000 UTF-16 units and 10,000 lines. Structured conversion permits up to 128 columns and 20,000 recognized cells, including associated rows in the spreadsheet output. Excel fields allow 32,766 units before the guard. Oversized, merged, ragged, nested or incomplete tables may remain literal or be rejected. Repeated spaces alone need a confirming rule or manual inference. Standard ANSI color sequences are stripped in conversion. Other controls can cause refusal. Use Original for unchanged Unicode within input limits.

CJK and emoji widths are estimates. Columns wider than 64 display cells skip padding. Full CommonMark, deeply nested inline formatting, spreadsheet layout from wrapped terminal rows, RTF rendering, images, OCR and diagram reconstruction are outside this version. Elevated windows, remote sessions, IMEs and app-specific paste handlers may behave differently.

## Build and verify

The source archive pins .NET SDK 10.0.405. Use Python 3.10+ and a local SDK installation. First restore needs Microsoft targeting and runtime packs through NuGet. The portable Windows build includes the runtime.

```text
python build.py
dotnet run --project Check -c Release
dotnet run --project Bench -c Release
dotnet build Cli -c Release
python verify.py
```

The packer copies an allowlist to a fresh temporary directory, runs the static checks, C# suite and CLI tests, then cross-publishes both Windows programs. It validates Win64 PE headers, icons, matching dependencies and ZIP entries. The portable and source archives appear in out/. With LibreOffice available as `soffice`, `python build.py --with-libreoffice` adds actual application imports. With LibreOffice and Poppler, `python render_qa.py out/display-check` after a CLI build creates two synthetic PDF and PNG pairs in a new folder for visual inspection.

Examples for a command prompt or Bash after building Cli

```text
dotnet Cli/bin/Release/net10.0/Cli.dll Word < sample.md
dotnet Cli/bin/Release/net10.0/Cli.dll Excel < sample.md
dotnet Cli/bin/Release/net10.0/Cli.dll Excel --xml < sample.md
dotnet Cli/bin/Release/net10.0/Cli.dll Markdown --cf-html < selection.cfhtml
```

Word emits CF_HTML with its byte-offset header. Excel emits guarded TSV by default and the typed XML representation with `--xml`. The other profiles emit UTF-8 text. Markdown accepts raw CF_HTML bytes with `--cf-html`. If they cannot be converted, the CLI returns 1 because this input mode carries no separate Unicode fallback. Notes go to stderr. The CLI is a test and inspection entry point. It does not touch the clipboard.

- Core contains parsing, rendering, paste and preview decisions, ownership checks and event forwarding.
- Desk contains the WinForms tray, modeless preview, optional keyboard hook and Win32 clipboard adapter.
- Check, Bench, Cli and WindowsCheck contain deterministic fixtures, timing harness, command-line adapter and Windows-only diagnostics.
- [TESTS.md](TESTS.md), [PERFORMANCE.md](PERFORMANCE.md) and [CHANGELOG.md](CHANGELOG.md) record the evidence and changes.

## Design references

[SmartPaste](https://github.com/hopenmind/SmartPaste) advertises foreground-aware delivery of rich selections, including HTML, RTF, images and equations. [PowerToys Advanced Paste](https://learn.microsoft.com/en-us/windows/powertoys/advanced-paste) documents selected conversions, shortcuts, OCR and optional AI. Neither description reviewed documented the specific combination of irregular terminal table recovery and WhatsApp-specific reduction. This comparison covers advertised behavior only. PasteLens uses an independent implementation and original icon.
