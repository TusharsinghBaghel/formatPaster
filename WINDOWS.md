# Windows verification script for RC4.1 alpha

**Pending on an actual Windows desktop.** The executables were cross-built on Linux. Use a disposable local test session, blank documents and the synthetic examples below. Do not use a real password, live shell, shared workbook, customer conversation or private clipboard data.

Record the Windows build, display scale, app versions, keyboard layout, paste settings and test result for each step. Extract the entire ZIP. Quit older versions. Use normal user privileges. Follow security policy if unsigned software is blocked.

## Optional diagnostics

In Command Prompt, from the extracted PasteLens directory and with the tray utility closed, run these separately.

```text
app\PasteLens.Checks.exe
app\PasteLens.Checks.exe --clipboard
```

- **UI** should finish with `37 checks passed` and exit code 0. It runs 11 deterministic conversion and paste-flow checks and opens short-lived synthetic forms with an in-memory clipboard, checks profile text, system password-style exclusion, keyboard mnemonics, tab order, sizing, stale-data refusal, guarded repeat behavior and complete text elements. It does not use the real clipboard or drive Office.
- **Clipboard** requires a genuinely empty disposable Windows clipboard. It declines a busy or nonempty clipboard with exit code 3. Preserve any valuable data and skip this check if needed. Expected success is `21 checks passed` and exit code 0. This diagnostic takes ownership of the empty clipboard, writes synthetic data, checks private marker and format priority, CF_HTML and XML bytes, explicit Markdown source selection, stale-receipt refusal, locks and restoration. It clears only the exact version it owns. Interruption can leave synthetic data.
- Exit code 1 signals a failure. Code 2 indicates incorrect arguments. A skipped check is inconclusive. Both diagnostic commands are synthetic and use no keyboard hook or Office automation. The following manual steps test those parts of the workflow.

## Optional AI checks

The default diagnostic includes four synthetic preview checks for AI availability, deliberate request, review and stale-copy refusal. It has no dependency on an installed model. For an actual runtime trial follow LOCAL AI.md. With the runtime stopped, click the button once and confirm the ordinary preview remains available. Repeat with the runtime ready. Change profiles or recopy before accepting and verify that the stale result cannot be used. Use Ctrl+V in an unrelated editor while the server is stopped to check that ordinary paste still responds normally.

## Quick manual checks

Allow about 15 minutes. Copy from an editor offering plain Unicode text. A selection offering HTML, RTF or custom formats may correctly stay native.

1. **Start and bypass.** Run `app\PasteLens.exe`. Expect a blue clipboard tray icon with a green clip and no main window. Launch again and confirm one instance. Seamless starts unchecked. Copy `# Heading` and paste into plain Notepad. Expect the original hash. Office's Ctrl+Alt+V remains available.
2. **Preview and cancel.** Copy all of sample.md as raw text. In blank Word press Ctrl+Alt+Shift+V. Expect a small preview by the caret or pointer, with Word selected if recognized. The first line should be `Delivery notes 🚀`. Try Alt+H to see `<h1`, `<table` and `<td`. Escape cancels. Paste into a plain editor and check the original hashes and pipes. If the shortcut conflicts, double-click the tray icon.
3. **Keyboard, screen and fresh copy.** Open preview, use arrows, Tab, Shift+Tab, Alt+I, Alt+H and Escape. With Narrator, check the destination, output and status announcements. Repeat near an edge and at 150% display scaling. All actions must remain reachable. With the panel still open, switch to the editor and copy `fresh copy`. On return the old output should clear and replacement should be disabled. The shortcut should reopen on `fresh copy`. Escape, then verify native paste still inserts that exact text.
4. **Manual Word.** Recopy the sample and use Word preview, then Alt+R. Return to the intended document and press Ctrl+V. Expect two differently sized headings, an editable three-column table, two bullets with bold text and a hyperlink, then an editable two-column table. Change `Green tea` to `Tea` inside its cell. If Word defaults to text only, record that setting and try Keep Source Formatting. Alt+R permanently replaced the former clipboard formats.
5. **Ordinary Word.** Enable Seamless Ctrl+V from the tray. Copy the raw sample anew. Ctrl+V alone should give the same structure without opening preview. Press Ctrl+V again in the same control within a second. Expect two pastes without doubled markup. Wait two seconds, open preview and check Original for hashes and pipes. Cancel.
6. **Excel.** Use the separate matrix and checks below. Test Ctrl+V and explicit preview independently.
7. **Notepad.** Copy the sample again. In plain text mode expect `Delivery notes 🚀` followed by `Orders`, both without hashes, and readable rows. On a formatting-enabled build try the manual Markdown profile. Inspect syntax and formatted views and record which headings or tables actually render. The original Markdown syntax should be available.
8. **WhatsApp.** Use only a safe, unsent draft. Copy the heading and first table without the example URL. Expect `*Delivery notes 🚀*`, `*Orders*` and a table surrounded by triple backticks. The desktop client may leave some markers visible. Check that no message was sent and discard the draft. For WhatsApp Web choose the manual profile.
9. **Focus and recovery.** Copy the table into Word, immediately change to Excel and paste again. Check spreadsheet text. Immediately recopy `newer copy`, wait two seconds and paste in a plain editor. Expect exactly `newer copy`. Repeat while switching fields during Ctrl+V. There must be no replay into the prior field. The physical event belongs to the OS-selected receiver. If focus changes during a delayed preview opening, an old preview must not appear over the new field.
10. **Bypass and exit.** Try an unknown editor, a rich browser selection, a picture and a plain selection over 12,000 units. Expect the app's native paste. In a standard File Open dialog test the harmless text `# Heading` in the file-name field and cancel without opening anything. The hash should remain. Disable seamless mode and verify a fresh plain paste is unchanged. Exit PasteLens, check the icon and preview shortcut are released, then restart to confirm seamless is still off.

## Markdown source checks on Windows

1. Create a disposable Word document with a Heading 1 named `Shipping 東京`, a bullet, bold text and a 2×2 table. Copy the content. In a plain editor open preview and choose Markdown. Expect `# Shipping 東京`, the bullet, double-asterisk emphasis and pipe columns when CF_HTML supplies a supported shape. Office-specific shapes can show the Unicode code-block fallback and a note. Record the app version, preview source formats and which structures appear.
2. To test with a browser without network access, save the following as `markdown-check.html` and open the local file. Select the rendered page and copy. In Markdown preview expect `## Shipping 東京`, the bullet, `**Ready**` and `| 0007 | A \| B<br>next |`. Use Alt+R then paste into Notepad in plain view. Compare the source and, if available, its rendered Markdown. Escape the preview in a separate attempt and confirm the original rich clipboard still pastes normally.
3. Select Original in preview to check the Unicode alternative. Test an RTF-only source if available and record the literal fallback note. Do not send clipboard samples with personal data.

```html
<!doctype html><meta charset="utf-8">
<h2>Shipping 東京</h2><ul><li><b>Ready</b></li></ul>
<table><tr><th>ID</th><th>Note</th></tr><tr><td>0007</td><td>A | B<br>next</td></tr></table>
```

## Exact spreadsheet checks

Copy **only** the first Markdown table from sample.md, from its ID header through the Café row. In a new blank workbook click A1 once, outside edit mode, and use Ctrl+V. Do not paste into a formula bar. Verify the visible 3×3 range.

| A | B | C |
|---|---|---|
| ID | Item | Check |
| 00071 | Green tea | =1+1 |
| 00072 | Café | +42 |

- The leading zeros and plus sign must remain. In unused cells enter `=ISFORMULA(C2)` and `=ISFORMULA(C3)`, expecting FALSE. `=ISTEXT(A2)` and `=ISTEXT(C2)` should be TRUE. `=LEN(A2)` should be 5. Use equivalent localized functions if necessary. Check the formula bar too.
- Disable seamless, recopy the original table and press Ctrl+Alt+Shift+V. Choose Excel. The preview deliberately shows the guarded TSV, including `'00071` and `'=1+1`. Use Alt+R. Paste into another blank area. Before recopying, reopen Excel preview and verify the same profile cannot be applied twice. Escape. If offered by Excel, try Paste Special → XML Spreadsheet and record whether the result differs from ordinary paste. The XML option may be absent.
- In a plain editor create the following **single row** using a real Tab between each value. Select only the row, with no final line break. Paste it into a blank row using each path. Expect four editable text cells and no calculation.

```text
0001	-2.50	=1+1	2026-12-30
```

Record visible apostrophes as a **fidelity failure** even if formulas did not run. If an expression calculates, a value changes or a paste goes to an unexpected target, stop automatic use, copy the source again and record the failing path and version. Keep any private clipboard contents out of the report.

For the multiline test, make a rectangular TSV selection in a plain editor. Put `ID` and `Note` on the first row, separated by a real tab. On the second row use `0007`, a real tab, then `"first`. On the third physical line type `=1+1"`. Select just those lines. In Excel preview the second logical cell should display `'first\n=1+1`. With typed XML selected, B2 should contain two lines of text and B3 should be empty. In the fallback the slash and `n` are visible. Verify `ISFORMULA(B2)` is FALSE for either generated representation.
