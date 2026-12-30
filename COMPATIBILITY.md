# Destination compatibility

These are profile decisions for RC4. The Linux checks cover generated payloads, simulated clipboard transitions and LibreOffice file imports. Every Windows application still needs a real paste test. See [WINDOWS.md](WINDOWS.md).

## Word

[Microsoft's Word paste settings](https://support.microsoft.com/en-us/word/control-the-formatting-when-you-paste-text) allow the receiver to keep source formatting, merge it with the destination or keep text only. PasteLens offers a UTF-8 [HTML Format clipboard fragment](https://learn.microsoft.com/en-us/windows/win32/dataxchg/html-clipboard-format) before Unicode text. Its four offsets are absolute byte positions. The native trailing NUL sits outside the declared range.

Word gets h1 through h6 with explicit sizes, emphasis, lists and HTML table elements. A client choosing Unicode gets readable text. LibreOffice Writer imported headings, editable DOCX cells and one intended link. Microsoft Word may apply its own styles or ignore HTML in some fields.

## Excel and Calc

[Microsoft lists XML Spreadsheet 2003 as an Excel file format](https://support.microsoft.com/en-us/excel/file-formats-that-are-supported-in-excel). Its separate clipboard table lists tab-separated text and HTML, without a promise that Excel will select XML Spreadsheet on Ctrl+V. The registered name `XML Spreadsheet` follows the [observed Windows clipboard convention](https://stackoverflow.com/questions/12205385/paste-from-excel-to-clipboard-using-xmlspreadsheet). Treat this selection as provisional until a Windows test confirms it.

[Excel can remove leading zeros and change large numbers](https://support.microsoft.com/en-us/excel/keeping-leading-zeros-and-large-numbers). RC4 avoids guessing the intended type. It builds both representations from one literal matrix.

1. The UTF-8 XML Spreadsheet supplies one worksheet with a text style, `ss:Type="String"` and a text number format (`@`). Values are XML character data. The writer adds no formulas, hyperlinks, macros, external references, merge instructions or hidden sheets.
2. The fallback is Unicode TSV. PasteLens prefixes every nonempty field with one ASCII apostrophe. This includes ordinary text, negatives and legitimate formula strings. A literal initial apostrophe consequently becomes two in this fallback. Some readers show the added mark. Empty fields remain empty.

The typed payload preserved all 48 strings in the original Calc fixture and all 15 strings in a separate quoted TSV fixture with embedded tabs and line breaks. A second, automatically detected XML file also preserved all 16 strings through FODS readback and PDF display. The TSV import showed nine added apostrophes and no formulas. In both formula-enabled controls `=1+1` calculated 2. A separate HTML experiment with Excel-specific style hints evaluated formulas in Calc, so the Excel profile offers no HTML. [LibreOffice documents its CSV formula-import option](https://help.libreoffice.org/latest/en-US/text/shared/guide/csv_params.html).

PasteLens does not automate the workbook or change its security settings. Verification of XML negotiation, leading apostrophes and formula handling on actual Excel Ctrl+V remains pending. Native bypass and other profiles do not have the Excel guards. For high-risk content, inspect it first in a plain editor. Do not rely on this utility as a security boundary.

## Notepad

Microsoft announced [Markdown headings, lists, links and a view toggle](https://blogs.windows.com/windows-insider/2025/05/30/text-formatting-in-notepad-begin-rolling-out-to-windows-insiders/) and later [Notepad table support](https://blogs.windows.com/windows-insider/2025/11/21/notepad-update-begins-rolling-out-to-windows-insiders/) in Insider rollouts. Version, feature availability, settings and view matter. The process name cannot tell PasteLens which view is active. Plain output is automatic. Select Markdown explicitly for generated Markdown from supported CF_HTML and standalone plain tables, or to retain existing Markdown. Terminal frame dividers need to give enough evidence of row boundaries. The renderer controls table and line-break display.

## WhatsApp

The [WhatsApp Help Center](https://faq.whatsapp.com/539178204879377/?cms_platform=web&helpref=hc_fnav) describes text markers and limits newer formatting on some desktop platforms. The Windows app is a draft-text target. The profile uses bold markers for headings, simple emphasis, visible URLs, list prefixes and monospaced blocks when possible. It supplies neither font sizes nor editable grids. List and inline-code punctuation may remain literal. Wide lines can wrap. Inspect the unsent draft. Browser tabs always require explicit preview.

## Routing, ownership and fallback

- The supported process names are WINWORD, EXCEL, Notepad and WhatsApp. Recognition is a hint. Windows [system dialog classes](https://learn.microsoft.com/en-us/windows/win32/winmsg/about-window-classes), [password-style edit controls](https://learn.microsoft.com/en-us/windows/win32/controls/edit-control-styles), foreign-process child controls and [menu or move states](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-guithreadinfo) bypass automatic preparation. Custom controls, task panes and remote applications may be misclassified.
- [Clipboard format order](https://learn.microsoft.com/en-us/windows/win32/dataxchg/clipboard-formats) affects what a receiver can choose. The Windows monitoring-exclusion marker precedes one destination-specific format, when supplied, then Unicode text. Clipboard recipients and other local software can still read the data.
- [Low-level keyboard hooks](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc) have strict timing constraints. The hook excludes [injected, Alt-context and key-up events](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-kbdllhookstruct). It forwards the original event once and never types keys. OS scheduling, app-specific paste handlers and other hooks are outside the converter's control.
- Incoming clipboard HTML, RTF, images, file lists and other private formats bypass automatic rewriting. Explicit preview can read a bounded CF_HTML fragment with Unicode under one clipboard receipt. The Markdown profile parses that fragment as data. RTF-only data, unsupported HTML and doubtful structures use a disclosed Unicode fallback. PasteLens does not read, decode or emit native RTF.

The app has no chat-sending, terminal-running, spreadsheet automation or telemetry feature. The optional RC4.1 assist uses only a manually started loopback model. A receiving app can independently process text or fetch a preview of a URL.
