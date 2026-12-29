"""Black-box checks. Run from project root after dotnet build Cli -c Release."""
import subprocess, xml.etree.ElementTree as ET, re

count = 0
def run(mode, text, expected=0):
    global count
    p = subprocess.run(['dotnet','Cli/bin/Release/net10.0/Cli.dll',mode],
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
print(f'{count} CLI processes passed')
