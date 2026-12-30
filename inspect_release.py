"""Static invariants and artifact checks, not a substitute for running on Windows."""
from pathlib import Path
import re,sys
desk=Path('Desk')
sources='\n'.join(f.read_text(encoding="utf-8") for f in sorted(desk.glob('*.cs')))
tray=(desk/'Program.cs').read_text(encoding="utf-8")+'\n'+(desk/'Seamless.cs').read_text(encoding="utf-8")
desktop=(desk/'Desktop.cs').read_text(encoding="utf-8")
view=(desk/'Preview.cs').read_text(encoding="utf-8")
cli=Path("Cli/Program.cs").read_text(encoding="utf-8")
core='\n'.join(f.read_text(encoding="utf-8") for f in sorted(Path("Core").glob('*.cs')))
native=Path("WindowsCheck/Program.cs").read_text(encoding="utf-8")
backend=Path("Assist/LoopbackModel.cs").read_text(encoding="utf-8")
checks={
 "only fixed loopback endpoint without redirects or proxies": backend.count("http://")==1 and "http://127.0.0.1:18081/v1/chat/completions" in backend and
     all(x in backend for x in ("UseProxy = false","AllowAutoRedirect = false","UseCookies = false","new byte[8193]")),
 "models only requested explicitly from preview": "assist.Click += async" in view and "PASTELENS_LOCAL_AI" in view and
     sources.count("TableAssist.RequestAsync(")==1 and "TableAssist" not in tray,
 "native ordinary paste path has no local model dependency": all(x not in tray+core for x in ("LoopbackModel","ITableModel","Local_AI")),

 "rich source read limited to explicit preview": "ReadPreview(Stamp expected) => ReadCore(false, expected, true)" in desktop and
     "ReadCore(simpleOnly, expected, false)" in desktop and "ReadHtml(html)" in desktop and tray.count("ReadPreview(")==1,
 "synthetic diagnostic reads require an owned receipt": "desktop.Read()" not in native and "desktop.Read(true)" not in native and
     "desktop.ReadPreview(lab.Last)" in native,
 "tray and core never log clipboard data": not re.search(r"\b(Console|Trace|Debug)\s*\.", sources+core),
 "tray preview waits for menu dismissal": "QueuePreview();" in tray and "BeginInvoke(ShowPreview)" in tray,
 "stale preview dropped before show": "initial.Matches(desktop, Desktop.GetForegroundWindow(), clip.Stamp)" in tray.split("new Preview(")[1].split("panel.Show()")[0] and "panel.Dispose()" in tray,
 "preview rechecks focus, stamp and restoration receipt": tray.count("initial.Matches(") >= 3 and "ForPreview(requested)" in tray and "ReadPreview(requested)" in tray,
 "preview close cannot resume a newer panel": "ReferenceEquals(preview, panel)" in tray,
 "stale preview content removed on activation": "Activated +=" in view and "SourceStamp" in view and "body.Clear()" in view,
 "whole graphemes in preview": "PreviewContext.VisibleText" in view and "GetNextTextElementLength" in core,
 "worker checks pause immediately before clear": "change.CanCommit?.Invoke() == false" in desktop.split("if (!OpenClipboard(owner))")[1].split("Transfer.Commit(")[0],
 "focus control belongs to foreground app": "GetWindowThreadProcessId(info.Focus" in desktop and "focusedPid != pid" in desktop,
 "distinct tray mark": "ExtractAssociatedIcon" in tray and "ApplicationIcon" in (desk/"Desk.csproj").read_text(encoding="utf-8"),
 "accessible preview status": "LiveSetting" in view and "AccessibleDescription" in view,
 "versioned release": "1.0.0-rc.4.1.alpha.1" in Path("Directory.Build.props").read_text(encoding="utf-8"),
 "activate only on preview request": "initial.Matches(desktop, Desktop.GetForegroundWindow()," in tray and "SetForegroundWindow" not in tray,
 "no input injection API or shell execution":not re.search(r'\b(SendInput|keybd_event|SendKeys|PostMessage|ShellExecute|Process\.Start|WM_PASTE)\b',sources+core),
 "no network or persistent clipboard write APIs":not re.search(r'\b(HttpClient|WebClient|Socket|WebRequest|FileStream|File|Directory|Registry|Clipboard\.Set)\b',sources+core),
 "single native forwarding point": tray.count('CallNextHookEx(')==2 and 'return flow!.Relay' in tray and 'static message => CallNextHookEx' in tray,
 "seamless opt-in":'toggle.Click' in tray and tray.find('hook = SetWindowsHookExW')>tray.find('toggle.Click'),
 "no automatic hook installation on startup":not re.search(r'hook\s*=\s*SetWindowsHookExW',tray.split('toggle.Click')[0]),
 "uses focused child and foreground":'GetGUIThreadInfo' in desktop and 'GetForegroundWindow' in desktop,
 "no foreign field content queries": "AllowedSurface(window, info.Focus, info.Flags)" in desktop and
     "FocusPolicy.Allowed(" in desktop and "GetWindowText" not in sources and "SendMessage" not in sources,
 "ownership check":'GetClipboardOwner' in desktop,
 "no large clipboard expansion in CLI":'ReadToEnd(' not in cli,
 "no Paste Special shortcut collision":'0x4003, 86' not in tray and 'Ctrl+Alt+V' not in tray,
 "Word and Excel publish rich data before text": 'Transfer.Commit(' in desktop and
     'Part.Html' in desktop and 'Part.Spreadsheet' in desktop and
     0<=core.find('Send(Part.Private, false)')<core.find('Send(rich.Value, false)')<core.find('Send(Part.Text, false)'),
 "spreadsheet registration and rollback": 'RegisterClipboardFormat("XML Spreadsheet")' in desktop and
     'expected.GeneratedSpreadsheetXml' in desktop and 'change.After.SpreadsheetXml' in desktop,
 "literal typed XML and no spreadsheet commands": 'Attr("Type", "String")' in core and
     'xml.WriteString(value)' in core and 'Attr("Formula"' not in core and 'Attr("HRef"' not in core,
 "no eager payload read for rich/unsupported copy":'simpleOnly' in desktop and 'if (simpleOnly' in desktop,
 "single cancel path in modeless preview":'cancel.Click' in view or 'Keys.Escape' in view,
 "bounded work before side effects":'Deadline' in core and 'Deadline' in desktop,
 "restoration does not reread arbitrarily sized temporary output": 'var prior = Unicode();' not in desktop,
 "conversion dispatched to bounded worker":'new ReadBudget()' in tray and 'new Thread(Pump)' in tray and 'Writer.' not in tray.split('nint Observe(')[1].split('return flow!.Relay')[0],
 "no startup balloon when shortcut available":'Notice(registered ?' not in tray,
}
for name,ok in checks.items():
    if not ok: print('FAIL',name)
print(f'Static checks {sum(checks.values())}/{len(checks)} passed')
sys.exit(0 if all(checks.values()) else 1)
