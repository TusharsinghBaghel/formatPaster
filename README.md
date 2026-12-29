# PasteLens RC2

A portable Windows x64 tray utility that recovers structure from copied Markdown, terminal tables and plain text. Processing is local and deterministic. The Windows application and its optional test host were cross-built on Linux. Windows and Microsoft Office integration remain unverified.

## Quick start

Extract the entire portable archive into its own folder. Quit older versions first. Run **app/PasteLens.exe** as a normal user. The blue clipboard with a green clip appears in the notification area or tray overflow. There is no installer, service, automatic startup or account. The executable is unsigned. Follow your device’s security rules if Windows blocks it.

**Preview** with **Ctrl+Alt+Shift+V**. RC2 leaves Ctrl+Alt+V available to Office. If another app owns the shortcut, double-click the tray icon. Use the arrow keys to choose a profile, Tab to inspect controls, Alt+I to change loose column inference and Alt+H to inspect generated Word HTML. Escape cancels. **Alt+R replaces all clipboard formats** with the full selected output. Return to the intended field and press Ctrl+V. Plain fallback is shown for Word by default. The panel shows up to 24,000 UTF-16 units, with a truncation marker if needed.

**Ordinary Ctrl+C and Ctrl+V** are available by right-clicking the tray icon and enabling **Seamless Ctrl+V**. It is off by default and resets on exit. Only the original physical paste event goes to the next hook. No synthetic typing, replay, Enter key, automatic send or execution. Unknown apps and browsers retain normal paste. Select the profile manually for web editors, WhatsApp Web or an unrecognized host. Toggle off or choose Exit PasteLens to stop. Delete the extracted folder to remove it.

Test with sample.md and blank documents before using real content. See [Windows checks](WINDOWS.md) for the exact sequence and [known issues](#limits) before relying on automation.

## Destination profiles

| Destination | Result and tradeoffs |
|---|---|
| Word | UTF-8 CF_HTML with byte offsets, headings from 24 to 12 points, emphasis, nested lists, HTTP(S) links, code and native table markup. HTML precedes the Unicode fallback. Word settings and the active field control formatting. Try Keep Source Formatting. |
| Excel | Tab-separated guarded text. Every nonempty field gets a leading ASCII apostrophe, including negative numbers, padded IDs and legitimate formula strings. This sacrifices numeric typing to discourage evaluation. Some importers show the apostrophes. |
| Notepad | Plain readable text without heading hashes by default. Manually select Markdown for a formatting-enabled version and view. This passes the original syntax through. PasteLens cannot tell whether Notepad will render it. |
| WhatsApp | Bold headings, supported emphasis markers, short text links, bullet lines and monospaced rows using triple backticks. Wide lines can wrap. Supported syntax varies by client. Always review the unsent draft. |
| Plain / Original | Plain removes supported markup and aligns table columns. Original preserves the copied Unicode string within input limits. Replacing the clipboard with Original still removes other native formats. Cancel to keep all native data intact. |

Automatic Excel conversion covers tab-separated selections, confirmed tables with accompanying text, and text that looks like formulas, signed data, padded numbers or long identifiers. Columns separated only by repeated spaces need a confirming rule or explicit preview. Ambiguous content may stay native. A clipboard containing tabs takes precedence as literal TSV in Excel. Quoted multiline CSV records and tabs embedded in a single logical cell are outside the grammar.

**Excel guards apply only to generated Excel output.** Native fallback, other profiles, unsupported sources, manual pastes in edit mode and subsequent exports may behave differently. The tool does not execute formulas or commands. A receiving application can interpret text. Use a blank sheet, preformat as Text when necessary and verify the sentinels in WINDOWS.md. Never paste untrusted commands into a live terminal.

## Handling and privacy

- The opt-in low-level keyboard hook runs on a dedicated Windows message thread. It checks physical Ctrl+V without Shift, Alt or Windows keys. Other key events pass through and are never recorded. Injected input is ignored. No clipboard watcher or history database runs.
- Only an explicit preview or supported paste reads Unicode. The app checks foreground process, top-level window and focused child control. It does not inspect browser URLs, window titles, recipients or workplace accounts. Names recognized automatically are WINWORD, EXCEL, Notepad and WhatsApp.
- Supported automatic input is simple Unicode text with standard text aliases. Rich, image, unknown custom and externally marked private clipboards normally bypass. Preview identifies HTML and RTF presence and reads the Unicode representation only. Source markup is escaped. No remote content is fetched. Generated links are limited to explicit HTTP(S) destinations. Review links before opening.
- Automatic paste first captures an ownership and sequence stamp. Reading and conversion use a single timed worker. Late results cannot write. Focus, clipboard identity, expected Unicode value and preparation deadline are checked again before clearing. The requested identity is also checked after opening, before reading Unicode. A new user copy takes precedence. All publication and rollback buffers are prepared before clearing.
- Temporary changes request exclusion from Windows clipboard monitoring. They are shared with the receiving app and can still be read by other software. After about 1.35 seconds, PasteLens tries to restore the source Unicode if it still owns the exact clipboard. Repeated pastes into the same control renew this period. A destination switch requests early restoration. Clipboard locks trigger retries for up to about 10 seconds after the last handled paste, then the stored source is released. Only identity is remembered for an abandoned output to avoid applying guards twice.
- There is no telemetry, API, clipboard log or persistent setting. Clipboard text exists in process memory during processing, while preview is open or while a short-lived restoration is pending. Garbage collection does not guarantee immediate erasure. Keep secrets and restricted material out of this release candidate.

## Limits

The automatic path skips input over 12,000 UTF-16 units. The worker has a 35 ms preparation budget. It is **not an end-to-end time guarantee**. Delayed clipboard owners, clipboard locks, system scheduling, .NET startup and native calls can delay reads or interfere with normal paste. A timed-out reader can still hold the OS clipboard while Windows finishes rendering. Windows can remove a slow hook. Late consumers can receive the original text. Clipboard replacement is not atomic. A crash, failed native call or shutdown during contention can leave changed data. Keep your source available. If a warning appears, copy it again.

Restoration preserves Unicode text, not the exact binary form, owner or metadata of the source. Explicit preview replacement is deliberate and permanent. Recovery of a failed manual write is best effort for text only. UI surfaces sharing one child handle, elevated windows, remote sessions, IMEs and custom paste handlers may bypass or misclassify. Use preview for ambiguous targets.

Preview and CLI cap input at 200,000 UTF-16 units and 10,000 lines. Structured conversion accepts up to 20,000 recognized table cells in total and 128 columns per recognized grid. Oversized or malformed grids may remain literal or be rejected. Excel fields are limited to 32,766 units before the guard. CJK and emoji display widths are estimates. Padding is skipped for columns wider than 64 cells. Wrapped rows, merged cells, full CommonMark, nested inline markup, deeply indented lists, OCR, image import and diagram reconstruction are out of scope. Use Original for an exact text fallback.

## Rebuild and audit

Use the source ZIP with .NET SDK 10.0.405 and Python 3.10+ on a supported development host. NuGet access is needed for Microsoft targeting and runtime packs on first use. No third-party runtime packages.

```text
python build.py
dotnet run --project Check -c Release
dotnet run --project Bench -c Release
dotnet build Cli -c Release
python verify.py
```

The build copies an allowlist of sources into a fresh temporary directory. It runs static checks, the C# suite, CLI tests and cross-publishes both Windows programs. It validates the PE headers, icons, matching dependencies and ZIP integrity. Portable and source archives are written to out/. On a development machine with LibreOffice available as soffice, `python build.py --with-libreoffice` also checks independent imports.

CLI example in cmd or bash, after a Release build, `dotnet Cli/bin/Release/net10.0/Cli.dll Word < sample.md`. Word emits CF_HTML with its header. Excel, WhatsApp, Plain, Markdown and Original emit UTF-8 text. Notes go to stderr. Use synthetic data. The CLI writes its result to stdout.

- Core contains parsing, rendering, the clipboard lease and native event routing logic.
- Desk contains the WinForms tray, preview, opt-in keyboard hook and Win32 clipboard adapter.
- Check, Bench, Cli and WindowsCheck contain the deterministic suites, latency harness, command-line adapter and separate Windows-only checks.
- [TESTS.md](TESTS.md) records results, [PERFORMANCE.md](PERFORMANCE.md) reports timings and [CHANGELOG.md](CHANGELOG.md) tracks the RC1 audit.

## Design references

[SmartPaste](https://github.com/hopenmind/SmartPaste) advertises foreground-aware delivery of rich selections including HTML, RTF, images and equations. [PowerToys Advanced Paste](https://learn.microsoft.com/en-us/windows/powertoys/advanced-paste) documents selected conversions, keyboard shortcuts, OCR and optional AI. Neither page reviewed documented the specific combination of irregular terminal column recovery and WhatsApp-specific reduction. This was a comparison of advertised behavior only. No competitor code or assets were used.

[Windows clipboard ordering](https://learn.microsoft.com/en-us/windows/win32/dataxchg/clipboard-formats) · [Keyboard callback guidance](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc) · [Notepad formatting](https://blogs.windows.com/windows-insider/2025/05/30/text-formatting-in-notepad-begin-rolling-out-to-windows-insiders/) · [WhatsApp formatting](https://faq.whatsapp.com/539178204879377/)
