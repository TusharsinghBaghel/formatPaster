"""Black-box checks. Run from project root after dotnet build Cli -c Release."""
import subprocess, xml.etree.ElementTree as ET, re

count = 0
def run(mode, text, expected=0, *args):
    global count
    p = subprocess.run(['dotnet','Cli/bin/Release/net10.0/Cli.dll',mode,*args],
                       input=text.encode(),capture_output=True,timeout=15)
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
print(f'{count} CLI processes passed')
