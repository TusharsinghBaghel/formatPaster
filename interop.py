"""Optional independent import tests. Only synthetic fixtures. No native Office claim."""
from pathlib import Path
from tempfile import TemporaryDirectory
import subprocess, xml.etree.ElementTree as ET, zipfile, re

def cli(mode, source, *args):
    return subprocess.run(['dotnet','Cli/bin/Release/net10.0/Cli.dll',mode,*args],input=source.encode(),capture_output=True,timeout=15,check=True).stdout

def import_file(path, options, target, *files):
    args=['soffice','-env:UserInstallation='+(path/'profile').as_uri(),'--headless','--norestore','--nodefault','--nofirststartwizard',
          '--infilter='+options,'--convert-to',target,'--outdir',str(path),*[str(path/f) for f in files]]
    result=subprocess.run(args,check=True,capture_output=True,timeout=420,text=True)
    if result.stderr: print(result.stderr.strip())

def check_doc(path):
    source=("# Delivery 東京 🚀\n## Shipments\n| ID | Name | Note |\n|---|---|---|\n"
            "| 00071 | Zoë | =1+1 |\n| 00072 | 李 | -25.00 |\n\n- **Ready**\n  - Child\n"
            "```\n<safe> & exit\nsecond line 東京\n```\n[Guide](https://example.invalid/docs?a=1&b=2)\n"
            "{\\rtf1\\ansi\n[Inert](https://example.invalid/ignored)\n}")
    raw=cli("Word",source)
    a,z,b,y=map(int,re.findall(rb'(?m)^\w+:(\d{10})\r',raw)[:4])
    assert a<b<y<z==len(raw) and raw[:b].endswith(b'<!--StartFragment-->') and raw[y:].startswith(b'<!--EndFragment-->')
    assert raw[a:b].startswith(b'<html>') and b'charset=utf-8' in raw[a:b] and b'\x00' not in raw
    assert not re.search(rb'(?<!\r)\n|\r(?!\n)',raw)
    raw[b:y].decode('utf-8',errors='strict')
    (path/'delivery.html').write_bytes(raw[a:z])
    import_file(path,"HTML (StarWriter)","docx:Office Open XML Text","delivery.html")
    with zipfile.ZipFile(path/'delivery.docx') as z:
        doc=ET.fromstring(z.read("word/document.xml"))
        styles=ET.fromstring(z.read("word/styles.xml"))
        rels=ET.fromstring(z.read("word/_rels/document.xml.rels"))
        assert not any(name.startswith("word/media/") for name in z.namelist())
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
    assert '<safe> & exit' in value(doc) and 'second line 東京' in value(doc)
    assert '[Inert](https://example.invalid/ignored)' in value(doc)
    urls=[r.get("Target") for r in rels if r.get("TargetMode")=="External"]
    assert urls==['https://example.invalid/docs?a=1&b=2'],urls
    assert 'Ready' in value(doc) and 'Child' in value(doc)
    assert not doc.findall('.//'+W+'instrText')
    print('Writer import passed. Two heading levels, 3×3 native DOCX cells, Unicode, multiline code, list text, one safe hyperlink, literal RTF, no field instructions.')

T='{urn:oasis:names:tc:opendocument:xmlns:table:1.0}'
O='{urn:oasis:names:tc:opendocument:xmlns:office:1.0}'
X='{urn:oasis:names:tc:opendocument:xmlns:text:1.0}'
S='{urn:schemas-microsoft-com:office:spreadsheet}'

def odf_text(node):
    # FODS can use an explicit text:s element for preserved and repeated spaces.
    if node.tag==X+'s': return ' '*int(node.get(X+'c','1'))
    if node.tag==X+'tab': return '\t'
    if node.tag==X+'line-break': return '\n'
    return (node.text or '')+''.join(odf_text(c)+(c.tail or '') for c in node)

def read_sheet(file):
    doc=ET.parse(file)
    table=doc.find('.//'+T+'table')
    rows=[]
    for row in table.findall(T+'table-row'):
        values=[]
        for cell in row.findall(T+'table-cell'):
            assert not cell.get(T+'formula') and not cell.get(T+'number-columns-spanned'),cell.attrib
            assert not list(cell.iter(X+'a')),cell.attrib
            if not cell.get(O+'value-type'): continue
            assert cell.get(O+'value-type')=='string',cell.attrib
            value='\n'.join(odf_text(p) for p in cell.findall(X+'p'))
            values.extend([value]*int(cell.get(T+'number-columns-repeated','1')))
        if values: rows.extend([values]*int(row.get(T+'number-rows-repeated','1')))
    return rows

def formula_control(file):
    doc=ET.parse(file)
    found=[v for v in doc.iter(T+'table-cell') if v.get(T+'formula')]
    assert len(found)==1 and found[0].get(O+'value')=='2', [x.attrib for x in found]

def check_typed(path):
    values=[
        ['00071','=1+1','-25.00','+00.50','11/12/2026','001.00'],
        ["'abc",'東京 🚀','  a  b  ','< & >','1e03','@X'],
        ['=SUM(1,2)','@SUM(1,2)','2026-01-01','\u200b=1+1','+42','12345678901234567890'],
        ['2027/10','001','false','', 'A&B"','e\u0301'],
        ['<Cell ss:Formula="=12+3">','</Data></Cell><Cell/>',']]>', ' \uFEFF=2','＝3',"'"],
        ['', '', 'A', 'B', '', ''],
        ['# heading','[x](file:x)','+0000','-0.00','12:35','  '],
        ['a','b','C','d','e','last']]
    raw='\r\n'.join('\t'.join(row) for row in values)
    xml=cli('Excel',raw,'--xml')
    workbook=ET.fromstring(xml)
    data=workbook.findall('.//'+S+'Data')
    assert len(data)==sum(map(len,values)) and all(e.get(S+'Type')=='String' and not list(e) for e in data)
    assert not any(k in (S+'Formula',S+'HRef') for e in workbook.iter() for k in e.attrib)
    (path/'typed.xml').write_bytes(xml)
    # A separate benign control verifies that the importer actually computes formulas.
    (path/'xmlcontrol.xml').write_text(
        '<?xml version="1.0" encoding="UTF-8"?><Workbook xmlns="urn:schemas-microsoft-com:office:spreadsheet" '
        'xmlns:ss="urn:schemas-microsoft-com:office:spreadsheet"><Worksheet ss:Name="Control"><Table><Row>'
        '<Cell ss:Formula="=1+1"><Data ss:Type="Number">0</Data></Cell></Row></Table></Worksheet></Workbook>',
        encoding='utf-8')
    quoted = [
        ['ID','Note','Date'],
        ['0007','Tokyo 東京\n=1+1\t@text','2026-12-30'],
        ['0008','say "yes"\nlast','-2.00'],
        ['0009','\t','003.0'],
        ['0010','\n','1E-9']]
    def encode(value):
        return '"'+value.replace('"','""')+'"' if any(c in value for c in '\t\n"') else value
    typed_source='\r\n'.join('\t'.join(map(encode,row)) for row in quoted)
    (path/'quoted.xml').write_bytes(cli('Excel',typed_source,'--xml'))
    import_file(path,'MS Excel 2003 XML','fods','typed.xml','quoted.xml','xmlcontrol.xml')
    extra=read_sheet(path/'quoted.fods')
    assert extra==quoted,extra
    print('Calc multiline XML import passed. Exact 5×3 literal cells with embedded line breaks, tabs, quotes and zero formulas.')
    formula_control(path/'xmlcontrol.fods')
    actual=read_sheet(path/'typed.fods')
    assert actual==values,(len(actual),[(i,a,b) for i,(a,b) in enumerate(zip(values,actual)) if a!=b])
    print('Calc XML import passed. Positive control calculated 2. Exact 8×6 typed string matrix, zero formulas, zero added apostrophes.')

def check_sheet(path):
    raw='ID\tExpression\tSigned\n00071\t=1+1\t-25.00\n00072\t=SUM(1,2)\t+42'
    cells=cli("Excel",raw)
    (path/'guarded.tsv').write_bytes(cells)
    (path/'control.tsv').write_bytes(b'00071\t=1+1\t-25.00')
    # Token 13 deliberately enables formula interpretation. Control must evaluate.
    import_file(path,'Text - txt - csv (StarCalc):9,34,76,1,,1033,false,true,true,false,false,0,true','fods','control.tsv','guarded.tsv')
    formula_control(path/'control.fods')
    checked=read_sheet(path/'guarded.fods')
    assert len(checked)==3 and all(len(row)==3 for row in checked),checked
    values=[v for row in checked for v in row]
    original=re.split('[\t\n]',raw)
    assert all(s==v or s=="'"+v for s,v in zip(values,original)),values
    print('Calc TSV fallback passed. Unguarded control evaluated to 2, guarded import held nine strings and zero formulas. Visible apostrophes',sum(v.startswith("'") for v in values))

if __name__=='__main__':
    print(subprocess.check_output(['soffice','--version'],text=True).strip())
    with TemporaryDirectory() as tmp:
        directory=Path(tmp)
        check_typed(directory)
        check_sheet(directory)
        check_doc(directory)
