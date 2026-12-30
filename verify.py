"""Black-box checks. Run from project root after dotnet build Cli -c Release."""
import subprocess, xml.etree.ElementTree as ET, re
import shutil

count = 0
def run(mode, text, expected=0, *args):
    global count
    data = text.encode() if isinstance(text, str) else text
    p = subprocess.run(['dotnet','Cli/bin/Release/net10.0/Cli.dll',mode,*args],
                       input=data,capture_output=True,timeout=15)
    assert p.returncode==expected,(mode,p.stderr)
    count+=1
    return p.stdout

def word(text):
    b=run("Word",text)
    a,z,x,y=map(int,re.findall(rb'(?m)^\w+:(\d{10})\r',b)[:4])
    assert b[a:].startswith(b'<html>') and z==len(b)
    assert b[:x].endswith(b'<!--StartFragment-->') and b[y:].startswith(b'<!--EndFragment-->')
    return ET.fromstring(b'<root>'+b[x:y].replace(b'&nbsp;',b'&#160;')+b'</root>')

rows=['| Name | ID |','| :-- | --: |','| 李 | 001 |','| Zoë | =1 |']
sample='\n'.join(rows)
for doc in [sample, "Name\tID\n李\t001\nZoë\t=1",
            "Name    ID\n李    001\nZoë     =1",
            "┌────┬───┐\n│Name│ID │\n├────┼───┤\n│李  │001│\n│Zoë │=1 │\n└────┴───┘",
            "+----+---+\n|Name|ID |\n+----+---+\n|李  |001|\n|Zoë |=1 |\n+----+---+"]:
    root=word(doc)
    assert [[c.text for c in row] for row in root.findall('table/tr')]==[['Name','ID'],['李','001'],['Zoë','=1']]
    assert run('Excel',doc).decode()=="'Name\t'ID\r\n'李\t'001\r\n'Zoë\t'=1"
    assert run('WhatsApp',doc).startswith(b'```')
doc='# Launch 🚀\n## Scope\n- **One**\n- *Two*\n3. Three\n```sh\n<cmd> & exit\n```\n'+sample
root=word(doc)
assert root.find('h1').text=='Launch 🚀' and root.find('h2').text=='Scope'
assert root.find('ul/li/strong').text=='One' and root.find('ol/li').get('value')=='3'
assert root.find('pre').text=='<cmd> & exit'
assert run('Plain',doc).startswith('Launch 🚀\r\nScope\r\n• One'.encode())
assert run('WhatsApp',doc).startswith('*Launch 🚀*\r\n*Scope*\r\n- *One*'.encode())
assert run('Markdown',doc)==run('Original',doc)==doc.encode()
assert word('<script>bad</script> [bad](file:///tmp/secret)').find('.//script') is None
assert word('A|B\n---|---\n1|2|3').find('table') is None
for value in ['x\0y','a'*200001,'\n'*10000]: run('Word',value,1)
run('Invalid','',2)
from pathlib import Path
fixture=Path("sample.md").read_text(encoding="utf-8")
sample_tree=word(fixture)
assert sample_tree.find("h1").text=="Delivery notes 🚀"
assert sample_tree.find("h2").text=="Orders"
assert len(sample_tree.findall("table"))==2
assert [cell.text for cell in sample_tree.findall("table/tr/td")]==["00071","Green tea","=1+1","00072","Café","+42","Maya","007","Zoë","010"]
assert run("Plain",fixture).decode().startswith("Delivery notes 🚀\r\nOrders")
assert run("WhatsApp",fixture).decode().count(chr(96)*3)==4
assert run("Excel",fixture).decode().splitlines()[4]=="'00071\t'Green tea\t'=1+1"
assert run("Original",fixture)==fixture.encode()
assert run("Markdown",fixture)==fixture.encode()
for bad in ["![image](https://example.org/a.png)","[x](javascript:noop)","[x](https://evil.invalid/\"bad)","<script>\n[x](https://example.org)\n</script>"]:
    assert not word(bad).findall(".//a")
assert word("- Foo\n  - Bar\n    1. Go").find("ul/li/ul/li/ol/li").text=="Go"
assert run("Plain","e\u0301\tA\n字\tB\n👩🏽‍💻\tC").decode()=="e\u0301  | A\r\n字 | B\r\n👩🏽‍💻 | C"
for sep in ["\n","\r","\r\n"]:
    assert run("Excel",sep.join(["ID\tValue","00021\t-22.00","00033\t=1+1"]))==b"'ID\t'Value\r\n'00021\t'-22.00\r\n'00033\t'=1+1"
assert run("Excel","=SUM(1,2)") == b"'=SUM(1,2)"
assert run("Excel","0007\t+42\t@tag")==b"'0007\t'+42\t'@tag"
assert run("Excel","\t"*128,1)==b""
assert run("Original","x"*200000)==b"x"*200000
assert run("Plain","x"*1000000,1)==b""
assert run("1","x",2)==b""
assert run("Word","\x1b]0;not text\a",1)==b""
assert run("Word","\uFFFF",1)==b""
assert run("word","- item").startswith(b"Version:")
assert run("Excel","A|B\n---|---\n1|2|3").decode()=="'A|B\r\n'---|---\r\n'1|2|3"
# Only Excel exposes the typed variant. Both paths use the same converter as the tray.
S="{urn:schemas-microsoft-com:office:spreadsheet}"
def typed(source):
    b=run("Excel",source,0,"--xml")
    assert b.startswith(b'<?xml version="1.0" encoding="UTF-8"?>') and b'<!DOCTYPE' not in b and b'\x00' not in b
    xml=ET.fromstring(b)
    assert xml.tag==S+"Workbook" and not any(k in {S+"Formula",S+"HRef"} for e in xml.iter() for k in e.attrib)
    assert all(cell.get(S+"StyleID")=="Text" and len(cell)==1 and cell[0].tag==S+"Data" and
               cell[0].get(S+"Type")=="String" and not len(cell[0]) for cell in xml.iter(S+"Cell"))
    return [[cell[0].text or "" for cell in row] for row in xml.iter(S+"Row")]

assert typed(sample)==[["Name","ID"],["李","001"],["Zoë","=1"]]
assert typed("0007\t=1+1\t\t-24.00\r\nＸ\t🚀\tA&B\t2026-12-30")==[["0007","=1+1","","-24.00"],["Ｘ","🚀","A&B","2026-12-30"]]
assert typed("</Data><Cell ss:Formula='=2'/>")==[["</Data><Cell ss:Formula='=2'/>"]]
assert typed("=SUM(1,2)")==[["=SUM(1,2)"]]
assert typed("''\t   \t+0001")==[["''", "   ", "+0001"]]
assert run("Excel","x"*32767,1,"--xml")==b""
assert run("Word","x",2,"--xml")==b""
assert run("Excel","x",2,"--html")==b""
for sample_bad in [
    "{\\rtf1\\ansi\n[bad](https://example.org)\n# Title\n}",
    "<html>\n<table><tr><td colspan='2'>\n[bad](https://example.org)\n</td></tr></table></html>",
    "<table><tr><td><table>\nA|B\n--|--\n1|2\n</table>\n[bad](https://example.org)\n</td></tr></table>",
    "<!--\n[bad](https://example.org)\n-->"]:
    inert=word(sample_bad)
    assert len(inert)==1 and inert[0].tag=="pre" and inert[0].text==sample_bad
for tail in ['%0aextra','a'*4000,'\U000E0001name']:
    link="[test](https://example.org/"+tail+")"
    parsed=word(link)
    assert parsed.find("p").text==link and parsed.find(".//a") is None
for breaks in ["\n","\r","\r\n"]:
    raw=run("Word",breaks.join(["# नमस्ते 東京 👩🏽‍💻","```","a & <b>","b","```"]))
    assert b"charset=utf-8" in raw and not re.search(rb"(?<!\r)\n|\r(?!\n)",raw)
    a,z,x,y=map(int,re.findall(rb'(?m)^\w+:(\d{10})\r',raw)[:4])
    assert a<x<y<z==len(raw) and raw[x:y].decode().endswith("<pre>a &amp; &lt;b&gt;\r\nb</pre>")
    assert ET.fromstring(b'<doc>'+raw[x:y]+b'</doc>').find("h1").text=="नमस्ते 東京 👩🏽‍💻"

def clipboard_html(fragment):
    """Independent CF_HTML fixture with browser-style offsets and a multibyte prefix."""
    template = "Version:0.9\r\nStartHTML:{:08d}\r\nEndHTML:{:08d}\r\nStartFragment:{:08d}\r\nEndFragment:{:08d}\r\nSourceURL:https://example.invalid/private\r\n"
    start = b'<html><head><title>' + "東京".encode() + b'</title></head><body><!--StartFragment-->'
    end = b'<!--EndFragment--></body></html>'
    body = fragment.encode()
    a = len(template.format(0, 0, 0, 0).encode())
    left = a + len(start)
    right = left + len(body)
    return template.format(a, right + len(end), left, right).encode() + start + body + end + b'\0'

def markdown_html(html, expected=0):
    return run("Markdown", clipboard_html(html), expected, "--cf-html").decode()

browser = ('<h2>Shipping 東京 👩🏽‍💻</h2><p># literal <b>bold</b> <i>em</i> and *stars*. '
           '<a href="https://example.invalid/a(b)?x=1&amp;y=2">Guide [US]</a></p>'
           '<ul><li>Parent<ol start="3"><li><code>a' + chr(96) + 'b</code></li></ol></li></ul>'
           '<pre><code>&lt;a&gt;\n# literal</code></pre>'
           '<table><thead><tr><th>ID</th><th>Note</th></tr></thead><tbody>'
           '<tr><td>0007</td><td>A | B<br>next</td></tr></tbody></table>')
converted = markdown_html(browser)
assert converted.startswith('## Shipping 東京 👩🏽‍💻') and 'SourceURL:' not in converted and '/private' not in converted
assert r'\# literal **bold** *em* and \*stars\*' in converted
assert r'| 0007 | A \| B<br>next |' in converted
assert markdown_html('<p class=MsoNormal>Office <span style="font-weight:700">text</span><o:p>&nbsp;</o:p></p>')=='Office **text**'
for invalid in ['<table><tr><td rowspan=2>x</td></tr></table>','<p>broken','<p><img src="https://example.invalid/x"></p>',
                '<style>p{display:none}</style><p>private</p>', '<p><a href="javascript:alert(0)">sample</a>']:
    assert markdown_html(invalid,1)==''
assert markdown_html('<p><a href="javascript:alert(0)">sample</a></p>')=='sample ('+chr(96)+'javascript:alert(0)'+chr(96)+')'
assert run('Markdown',b'Version:0.9\r\nmalformed',1,'--cf-html')==b''
assert run('Markdown','a\tb\n0007\t"line\n=1+2"').decode().endswith('| 0007 | line<br>=1+2 |')
assert run('Markdown','┌──┬──┐\n│id│x │\n├──┼──┤\n│01│值│\n└──┴──┘').decode().endswith('| 01 | 值 |')
assert typed('a\tb\n0007\t"line\n=1+2"')==[['a','b'],['0007','line\n=1+2']]
assert run('Excel','a\tb\n0007\t"line\t=1+2"').decode().endswith("'0007\t'line\\t=1+2")
assert run('Plain',b'\xf0\x28\x8c\x28',1)==b''
if shutil.which('pandoc'):
    out = subprocess.run(['pandoc','-f','gfm','-t','html'],input=converted.encode(),capture_output=True,check=True,timeout=15)
    # Pandoc's GFM output uses HTML5's unclosed void tags. Make them XML-readable.
    tree = ET.fromstring(b'<doc>'+out.stdout.replace(b'<br>',b'<br/>')+b'</doc>')
    assert tree.find('h2').text=='Shipping 東京 👩🏽‍💻'
    paragraph=tree.find('p')
    assert '# literal bold em and *stars*.' in ''.join(paragraph.itertext())
    link=paragraph.find('a')
    assert link.text=='Guide [US]' and link.get('href')=='https://example.invalid/a(b)?x=1&y=2'
    ordered=tree.find('ul/li/ol')
    assert ordered.get('start')=='3' and ordered.find('li//code').text=='a'+chr(96)+'b'
    assert tree.find('pre/code').text.startswith('<a>\n# literal')
    cells=tree.findall('table/tbody/tr/td')
    assert len(cells)==2 and cells[0].text=='0007' and cells[1].text=='A | B' and cells[1].find('br').tail=='next'
    print('Pandoc GFM readback passed. Heading, literal markers, link, nested list, code and native table cells.')
else:
    print('Pandoc GFM readback skipped because pandoc is unavailable.')
print(f'{count} CLI processes passed')
