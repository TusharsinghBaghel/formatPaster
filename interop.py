"""Optional independent import tests. Only synthetic fixtures. No native Office claim."""
from pathlib import Path
from tempfile import TemporaryDirectory
import subprocess, xml.etree.ElementTree as ET, zipfile, re

def cli(mode, source):
    return subprocess.run(['dotnet','Cli/bin/Release/net10.0/Cli.dll',mode],input=source.encode(),capture_output=True,timeout=15,check=True).stdout

def import_file(path, options, target, *files):
    args=['soffice','-env:UserInstallation='+(path/'profile').as_uri(),'--headless','--norestore','--nodefault','--nofirststartwizard',
          '--infilter='+options,'--convert-to',target,'--outdir',str(path),*[str(path/f) for f in files]]
    result=subprocess.run(args,check=True,capture_output=True,timeout=45,text=True)
    if result.stderr: print(result.stderr.strip())

def check_doc(path):
    source=("# Delivery 東京 🚀\n## Shipments\n| ID | Name | Note |\n|---|---|---|\n"
            "| 00071 | Zoë | =1+1 |\n| 00072 | 李 | -25.00 |\n\n- **Ready**\n  - Child\n"
            "```\n<safe> & exit\n```")
    raw=cli("Word",source)
    a,z=map(int,re.findall(rb'(?m)^\w+:(\d{10})\r',raw)[:2])
    (path/'delivery.html').write_bytes(raw[a:z])
    import_file(path,"HTML (StarWriter)","docx:Office Open XML Text","delivery.html")
    with zipfile.ZipFile(path/'delivery.docx') as z:
        doc=ET.fromstring(z.read("word/document.xml"))
        styles=ET.fromstring(z.read("word/styles.xml"))
    W='{http://schemas.openxmlformats.org/wordprocessingml/2006/main}'
    def value(item):return ''.join(t.text or '' for t in item.iter(W+'t'))
    tables=doc.findall('.//'+W+'tbl')
    assert len(tables)==1, len(tables)
    matrix=[[value(cell) for cell in row.findall(W+'tc')] for row in tables[0].findall(W+'tr')]
    assert matrix==[['ID','Name','Note'],['00071','Zoë','=1+1'],['00072','李','-25.00']],matrix
    titles=doc.findall('.//'+W+'body/'+W+'p')[:2]
    assert [value(x) for x in titles]==['Delivery 東京 🚀','Shipments'], [value(x) for x in titles]
    levels=[]
    for p in titles:
        ref=p.find(W+'pPr/'+W+'pStyle').get(W+'val')
        style=styles.find(f"{W}style[@{W}styleId='{ref}']")
        levels.append(style.find(W+'name').get(W+'val').lower().replace(' ',''))
    assert levels==['heading1','heading2'],levels
    assert '<safe> & exit' in value(doc)
    assert 'Ready' in value(doc) and 'Child' in value(doc)
    assert not doc.findall('.//'+W+'instrText')
    print('Writer import passed. Two heading levels, 3×3 native DOCX cells, Unicode, code, list text, no field instructions.')

def check_sheet(path):
    raw='ID\tExpression\tSigned\n00071\t=1+1\t-25.00\n00072\t=SUM(1,2)\t+42'
    cells=cli("Excel",raw)
    (path/'guarded.tsv').write_bytes(cells)
    (path/'control.tsv').write_bytes(b'00071\t=1+1\t-25.00')
    # Token 13 deliberately enables formula interpretation. Control must evaluate.
    for name in ('control.tsv','guarded.tsv'):
        import_file(path,'Text - txt - csv (StarCalc):9,34,76,1,,1033,false,true,true,false,false,0,true','fods',name)
    T='{urn:oasis:names:tc:opendocument:xmlns:table:1.0}'
    O='{urn:oasis:names:tc:opendocument:xmlns:office:1.0}'
    def read(name):
        root=ET.parse(path/(name+'.fods'))
        return [c for c in root.iter(T+'table-cell') if c.get(O+'value-type')]
    control=read('control')
    assert len(control)==3 and control[1].get(T+'formula') and control[1].get(O+'value')=='2', [c.attrib for c in control]
    checked=read('guarded')
    assert len(checked)==9
    assert all(not c.get(T+'formula') and c.get(O+'value-type')=='string' for c in checked), [c.attrib for c in checked]
    values=[''.join(c.itertext()).strip() for c in checked]
    original=re.split('[\t\n]',raw)
    assert all(s==v or s=="'"+v for s,v in zip(values,original)),values
    print('Calc import passed. Unguarded control evaluated to 2, guarded import held nine strings and zero formulas. Visible apostrophes',sum(v.startswith("'") for v in values))

if __name__=='__main__':
    print(subprocess.check_output(['soffice','--version'],text=True).strip())
    with TemporaryDirectory() as tmp:
        directory=Path(tmp)
        try: check_doc(directory)
        finally: check_sheet(directory)
