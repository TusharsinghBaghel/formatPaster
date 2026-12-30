"""Optional Linux benchmark with downloaded, local llama-server and GGUF files."""
import argparse
import hashlib
from pathlib import Path
import re
import subprocess
import time
import urllib.request

def status(pid):
    result={}
    for k,v in re.findall(r'^(VmRSS|VmHWM):\s+(\d+) kB',Path(f'/proc/{pid}/status').read_text(),re.M):
        result[k]=int(v)
    return result

def evaluate(server, model):
    client=urllib.request.build_opener(urllib.request.ProxyHandler({}))
    command=[str(server),'-m',str(model),'--host','127.0.0.1','--port','18081',
             '-t','2','-tb','2','-c','1024','-np','1','-ngl','0','--reasoning','off',
             '--offline','--log-disable','--no-webui','--no-slots','--no-cache-prompt','--cache-ram','0',
             '--no-agent','--no-ui-mcp-proxy','--cors-origins','localhost','--no-cors-credentials']
    start=time.monotonic()
    with subprocess.Popen(command,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL) as runner:
        try:
            while True:
                if runner.poll() is not None or time.monotonic()-start>60:
                    raise RuntimeError("Local runtime did not become ready. Check llama-server flags and whether port 18081 is free.")
                try:
                    with client.open('http://127.0.0.1:18081/health',timeout=.5) as response:
                        if response.status==200:
                            break
                except OSError:
                    time.sleep(.1)
            ready=(time.monotonic()-start)*1000
            cold=status(runner.pid)
            proc=subprocess.run(['dotnet','Check/bin/Release/net10.0/Check.dll','--local-model'],
                                check=True,capture_output=True,text=True,timeout=85)
            warm=status(runner.pid)
            print(f'{model.name} bytes={model.stat().st_size} ready_ms={ready:.2f} idle_kib={cold.get("VmRSS")} peak_kib={warm.get("VmHWM")}')
            print(proc.stdout.strip())
        finally:
            if runner.poll() is None:
                runner.terminate()
                try: runner.wait(timeout=5)
                except subprocess.TimeoutExpired:
                    runner.kill()
                    runner.wait()
    with model.open('rb') as file:
        print('SHA-256',hashlib.file_digest(file,'sha256').hexdigest())

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('server',type=Path)
    parser.add_argument('models',type=Path,nargs='+')
    args=parser.parse_args()
    for model in args.models:
        evaluate(args.server.resolve(),model.resolve())
