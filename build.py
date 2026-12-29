"""Clean release build and private ZIP packaging. Requires Python 3.10+, .NET SDK."""
import hashlib, os, json, subprocess, tempfile, zipfile
from pathlib import Path

def run(*args):
    subprocess.run(args, check=True)

def archive(name, paths):
    dest=Path('out')/name
    with zipfile.ZipFile(dest,'w') as z:
        for item,entry in sorted(paths,key=lambda x:x[1]):
            info=zipfile.ZipInfo('PasteLens/'+entry)
            info.create_system=0
            info.external_attr=32
            z.writestr(info,item.read_bytes(),compress_type=zipfile.ZIP_DEFLATED)
    with zipfile.ZipFile(dest) as z:
        assert z.testzip() is None
        assert len(z.namelist())==len(set(z.namelist()))
    print(dest, hashlib.sha256(dest.read_bytes()).hexdigest())

Path('out').mkdir(exist_ok=True)
run('dotnet','run','-c','Release','--project','Check')
run('dotnet','build','Cli','-c','Release')
run(os.sys.executable,'verify.py')
with tempfile.TemporaryDirectory() as tmp:
    folder=Path(tmp)/'win'
    run('dotnet','publish','Desk','-c','Release','-r','win-x64','--self-contained','true','-o',str(folder))
    exe=(folder/'PasteLens.exe').read_bytes()
    pe=int.from_bytes(exe[60:64],'little')
    assert exe[:2]==b'MZ' and exe[pe:pe+6]==b'PE\0\0\x64\x86'
    for f in ['coreclr.dll','System.Windows.Forms.dll','PasteLens.dll','Core.dll','PasteLens.runtimeconfig.json']:
        assert (folder/f).stat().st_size
    packages=Path(subprocess.check_output(['dotnet','nuget','locals','global-packages','--list'],text=True).strip().split(': ',1)[1])
    items=[(p,'app/'+p.relative_to(folder).as_posix()) for p in folder.rglob('*') if p.is_file() and p.suffix!='.pdb']
    version=json.loads((folder/'PasteLens.runtimeconfig.json').read_text())['runtimeOptions']['includedFrameworks'][0]['version']
    for pack in ['netcore','windowsdesktop']:
        root=packages/('microsoft.'+pack+'.app.runtime.win-x64')/version
        for f in root.iterdir():
            if f.name.upper().startswith(('LICENSE','THIRD-PARTY')):
                items.append((f,'licenses/'+pack+'-'+f.name))
    for f in ['README.md','TESTS.md','sample.md']:
        items.append((Path(f),f))
    archive('PasteLens-rc1-win-x64.zip',items)
src=[Path(f) for f in ['.gitignore','README.md','TESTS.md','sample.md','global.json','Directory.Build.props','verify.py','build.py']]
for project in ['Core','Cli','Desk','Check']:
    for pattern in ['*.cs','*.csproj']:
        src.extend(Path(project).glob(pattern))
archive('PasteLens-rc1-source.zip',[(f,f.as_posix()) for f in src])
