"""Clean release build. Python 3.10+, Microsoft .NET SDK, no Git dependency."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import struct
import subprocess
import sys
import tempfile
import zipfile

ROOT=Path(__file__).resolve().parent
OUT=ROOT/'out'
DOCS=['START HERE.txt','README.md','TESTS.md','CHANGELOG.md','WINDOWS.md','PERFORMANCE.md','COMPATIBILITY.md','LOCAL AI.md','sample.md']
SUBPROJECTS=['Core','Cli','Desk','Check','Bench','WindowsCheck','Assist']
PYTHON=['verify.py','build.py','inspect_release.py','interop.py','render_qa.py','tray_icon.py','verify_assist.py','model_eval.py']
env={**os.environ,'DOTNET_CLI_TELEMETRY_OPTOUT':'1','DOTNET_NOLOGO':'1','PYTHONUTF8':'1'}

def run(folder,*args):
    subprocess.run(args,cwd=folder,env=env,check=True)

def archive(dest,files):
    entries=sorted(files,key=lambda pair:pair[1])
    if len(set(entry.lower() for _,entry in entries))!=len(entries):
        raise ValueError("Duplicate archive paths")
    with zipfile.ZipFile(dest,'w') as z:
        for item,entry in entries:
            info=zipfile.ZipInfo('PasteLens/'+entry)
            info.create_system=0
            info.external_attr=32
            z.writestr(info,item.read_bytes(),compress_type=zipfile.ZIP_DEFLATED)
    with zipfile.ZipFile(dest) as z:
        if z.testzip() is not None: raise ValueError("Corrupt ZIP")
        if len(z.namelist())!=len(entries): raise ValueError("Missing release entry")
    print(dest.name,len(entries),'entries',hashlib.sha256(dest.read_bytes()).hexdigest(),flush=True)

def verify_pe(path,subsystem):
    raw=path.read_bytes()
    offset=int.from_bytes(raw[60:64],'little')
    assert raw[:2]==b'MZ' and raw[offset:offset+6]==b'PE\0\0\x64\x86',path
    assert struct.unpack_from('<H',raw,offset+24+68)[0]==subsystem,path
    return raw

def build(source,work,interop):
    # Never build against a stale obj/ or bin/. All inputs come from the allowlist.
    run(source,sys.executable,'inspect_release.py')
    run(source,'dotnet','run','--project','Check','-c','Release')
    run(source,'dotnet','build','Cli','-c','Release')
    run(source,sys.executable,'verify.py')
    run(source,sys.executable,'verify_assist.py')
    if interop: run(source,sys.executable,'interop.py')
    run(source,'dotnet','build','Bench','-c','Release')
    app,lab=work/'app',work/'lab'
    for project,folder in [('Desk',app),('WindowsCheck',lab)]:
        run(source,'dotnet','publish',project,'-c','Release','-r','win-x64','--self-contained','true','-o',str(folder))
    exe=verify_pe(app/'PasteLens.exe',2)
    verify_pe(lab/'PasteLens.Checks.exe',3)
    icon=(source/'Desk/PasteLens.ico').read_bytes()
    count=struct.unpack_from('<H',icon,4)[0]
    assert count==9
    for i in range(count):
        size,start=struct.unpack_from('<II',icon,6+i*16+8)
        assert icon[start:start+size] in exe,"App icon missing"
    for f in ['coreclr.dll','System.Windows.Forms.dll','PasteLens.dll','Core.dll','Assist.dll','PasteLens.runtimeconfig.json']:
        assert (app/f).stat().st_size
        assert (app/f).read_bytes()==(lab/f).read_bytes(),f+' differs in the Windows test host'
    for suffix in ['.dll','.exe','.deps.json','.runtimeconfig.json']:
        name='PasteLens.Checks'+suffix
        shutil.copyfile(lab/name,app/name)
    items=[(p,'app/'+p.relative_to(app).as_posix()) for p in app.rglob('*') if p.is_file() and p.suffix!='.pdb']
    packages=Path(subprocess.check_output(['dotnet','nuget','locals','global-packages','--list'],
        cwd=source,env=env,text=True).strip().split(': ',1)[1])
    manifests=json.loads((app/'PasteLens.runtimeconfig.json').read_text(encoding='utf-8'))['runtimeOptions']
    for framework in manifests['includedFrameworks']:
        pack=framework['name'].lower()+'.runtime.win-x64'
        root=packages/pack/framework['version']
        notices=[p for p in root.iterdir() if p.name.upper().startswith(('LICENSE','THIRD-PARTY'))]
        assert notices,pack
        items.extend((p,'licenses/'+pack+'-'+p.name) for p in notices)
    items.extend((source/f,f) for f in DOCS)
    return items

def main():
    if not __debug__ or os.environ.get('PYTHONOPTIMIZE'):
        raise RuntimeError("Checks require Python assertion mode")
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--with-libreoffice',action='store_true',help='Also import synthetic HTML, XML Spreadsheet and TSV with soffice')
    args=parser.parse_args()
    files=[Path(f) for f in DOCS+PYTHON+['.gitignore','global.json','Directory.Build.props','Desk/PasteLens.ico']]
    for project in SUBPROJECTS:
        for pattern in ['*.cs','*.csproj']:
            files.extend(path.relative_to(ROOT) for path in (ROOT/project).glob(pattern))
    OUT.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='pl-') as tmp:
        work=Path(tmp)
        source=work/'src'
        for f in files:
            dest=source/f
            dest.parent.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(ROOT/f,dest)
        binary=build(source,work,args.with_libreoffice)
        # Assemble only after all tests and both target builds have succeeded.
        a,b=work/'PasteLens-rc4.1-alpha-win-x64.zip',work/'PasteLens-rc4.1-alpha-source.zip'
        archive(a,binary)
        archive(b,[(source/f,f.as_posix()) for f in files])
        for path in (a,b):
            shutil.copyfile(path,OUT/path.name)
            if path.read_bytes()!=(OUT/path.name).read_bytes(): raise OSError("Copy mismatch")

if __name__=='__main__':
    main()
