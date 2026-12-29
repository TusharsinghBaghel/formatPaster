# PasteLens • Windows x64 release candidate 1

Turn a copied Markdown or terminal table into Word cells, guarded Excel text or a readable message. Everything runs locally. The Windows build is unsigned and awaits native app testing. Start with the sample and blank documents.

## First use

1. Extract the entire portable ZIP. Open **app/PasteLens.exe** on Windows 11 x64. The bundled runtime needs no separate installation. Look in the tray overflow. No main window or automatic startup. Follow your device's security rules if the unsigned build is blocked.
2. Copy raw text from sample.md. In a blank document press **Ctrl+Alt+V**. The compact preview opens near the pointer. Use arrows to choose a destination, Tab to navigate, Alt+I for inferred columns and Alt+H for Word HTML source. Escape cancels without writing. The preview shows Word’s plain fallback by default. Only the first 24,000 output characters are displayed.
3. **Replace clipboard** (Alt+R) permanently replaces all formats with the selected result. Return to the intended field and press **Ctrl+V**. There is no simulated typing, sending or automatic submission. If the shortcut is occupied, double-click the tray icon. If the clipboard changed, reopen preview.
4. For ordinary copying, right-click the tray icon and enable **Seamless Ctrl+V** for this session. Copy and paste as usual in supported apps. Toggle off to bypass, or Exit from the tray and delete the extracted folder to remove. Reopen to reset preferences.

## What survives

- **Word** gets CF_HTML plus Unicode, headings with six sizes, emphasis, flat lists, HTTP(S) links, code and editable HTML table markup. Use Keep Source Formatting where available. The receiving app controls import. The preview never renders a web page.
- **Excel** gets tab-separated text. Every nonempty cell has a leading ASCII apostrophe, including numeric strings and formula-like input. This deliberately sacrifices numeric typing to discourage evaluation and retain zeros. Some import paths show the apostrophe. Markdown table cells retain literal inline markup except escaped pipes. No quoting trick or formula wrapper. Test with the sentinel in sample.md before relying on this. For sensitive imports preformat the destination as Text. This protection only applies to generated Excel output. Native bypass, other profiles and later export or reimport may interpret formulas.
- **Notepad** defaults to plain headings without hashes. Choose Markdown manually for a formatting-enabled build. This preserves source syntax. Whether headings display larger depends on the editor, file and view. No reliable mode detection.
- **WhatsApp** gets bold headings, supported emphasis markers, text links, bullets and fenced monospaced rows. Tables become readable text. Client versions, wrapping and glyph widths vary. Review without sending.
- **Unknown apps and browsers** keep their usual Ctrl+V. Use preview for WhatsApp Web, browser editors or a mismatched process. Detection uses process name only, never titles, chat recipients or browser URLs.

## Boundaries and safety

Seamless mode installs a low-level Windows keyboard hook only while enabled. It filters physical Ctrl+V, forwards the original event even on failure and never injects input. It checks the foreground process and window before committing. It reads Unicode only on a supported paste intent or explicit preview. HTML and RTF presence is identified, never executed or imported. Use raw Markdown or terminal text. Rich multi-format copies normally pass through unchanged. No network requests, API keys, clipboard database, telemetry, logs or startup tasks. Writes request exclusion from Windows clipboard monitoring. Other clipboard tools and destination apps can still access clipboard contents.

Automatic processing is conservative. It targets WINWORD, EXCEL, Notepad and WhatsApp, with at most 12,000 UTF-16 units of simple clipboard text. Excel automation requires table blocks only. Tabular data, ruled columns and recognized Markdown qualify. Use preview for loose space-separated columns, mixed Excel content and ambiguous cases. Inference splits repeated spaces, not semantic fields. Turn it off to avoid guesses. Ragged rows generally remain literal. No general HTML extraction, OCR, nested Markdown, wrapped-row repair or diagram reconstruction. Preview caps input at 200,000 UTF-16 units, 10,000 lines and 20,000 cells per grid. Excel rejects control characters inside cells and oversized cells.

Seamless mode temporarily replaces the shared clipboard and tries to restore its Unicode text after about 1.35 seconds if its sequence still matches. A fresh copy wins. Locks cause a bypass or restoration retry. Timing is best effort. Slow delayed clipboard owners can block Windows calls, the hook can time out, a late reader can receive the original, and another app can read the temporary payload. Changing fields inside one window cannot be detected. A crash or failed clipboard write may leave changed data. Do not use for secrets, live commands or critical transfers. Keep the source available. No clipboard utility can guarantee the receiving app’s interpretation.

## Build and inspect

From the source folder use .NET SDK 10.0.405 and Python 3.10+ with NuGet access for Microsoft runtime packs. Run `python build.py` to test, cross-publish and generate both ZIPs under out/. Generated archives use sorted entries and fixed timestamps. No byte-identical guarantee across SDKs. Run `dotnet run --project Check -c Release` for core and adapter tests. Run `dotnet build Cli -c Release` then `python verify.py` for black-box checks. Try `dotnet run --project Cli -- Word < sample.md` in cmd or bash. Word emits the CF_HTML payload including its header. Other profiles emit text. Notes go to stderr.

Core contains the reader, block model, writers and paste state machine. Desk hosts WinForms, Win32 clipboard access and the opt-in shortcut. Cli and Check run on Linux or Windows. See TESTS.md for evidence and remaining checks.

## Design references

[SmartPaste](https://github.com/hopenmind/SmartPaste) advertises foreground-aware delivery of rich selections including HTML, RTF, images and equations. [PowerToys Advanced Paste](https://learn.microsoft.com/en-us/windows/powertoys/advanced-paste) documents selectable conversions, shortcuts, OCR and optional AI. Neither page reviewed documented the specific pairing of irregular terminal column recovery and WhatsApp-specific reduced formatting. This is a documentation comparison only. PasteLens was independently implemented without their code or assets.

[Notepad formatting](https://blogs.windows.com/windows-insider/2025/05/30/text-formatting-in-notepad-begin-rolling-out-to-windows-insiders/) · [WhatsApp formatting](https://faq.whatsapp.com/539178204879377/) · [Windows clipboard formats](https://learn.microsoft.com/en-us/windows/win32/dataxchg/clipboard-formats)
