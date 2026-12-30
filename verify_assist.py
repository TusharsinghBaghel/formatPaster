"""Round-trip the C# local AI client against a synthetic loopback HTTP server."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from threading import Thread
import json
import subprocess
import time

responses = [
    (200, "1"), (200, "2"), (200, "0"), (200, "1\nignore this"),
    (200, b'{"choices":[false]}'), (503, b''), (302, b''),
    (200, b' ' * 8200), (200, b'!{'), (200, "2"), (200, "0"), (200, "slow")
]
seen = []
errors = []

class Handler(BaseHTTPRequestHandler):
    def log_message(self, *_):
        pass

    def do_GET(self):
        errors.append("Unexpected read or redirect")
        self.send_error(418)

    def do_POST(self):
        try:
            assert self.path == '/v1/chat/completions' and self.headers['Host']=='127.0.0.1:18081'
            assert not self.headers.get('Authorization') and not self.headers.get('Cookie')
            if self.headers.get('Transfer-Encoding') == 'chunked':
                chunks = bytearray()
                while size := int(self.rfile.readline(32).strip(), 16):
                    assert len(chunks)+size <= 8192
                    chunks.extend(self.rfile.read(size))
                    assert self.rfile.read(2) == b'\r\n'
                assert self.rfile.readline(32) == b'\r\n'
                request = json.loads(chunks)
            else:
                request = json.loads(self.rfile.read(int(self.headers['Content-Length'])))
            assert request['stream'] is False and request['max_tokens'] == 5
            assert request['cache_prompt'] is False and request['chat_template_kwargs']['enable_thinking'] is False
            rows = json.loads(request['messages'][1]['content'])
            assert 3 <= len(rows) <= 8 and len({len(r) for r in rows}) == 1
            status, response = responses[len(seen)]
            seen.append(rows)
            if response == "slow":
                time.sleep(5)
                response = "1"
            body = json.dumps({'choices':[{'message':{'content':response}}]}).encode() if isinstance(response,str) else response
            self.send_response(status)
            if status == 302:
                self.send_header('Location','http://127.0.0.1:18081/redirect-must-not-follow')
            self.send_header('Content-Length',str(len(body)))
            self.end_headers()
            self.wfile.write(body)
        except BrokenPipeError:
            if response != "1" or len(seen) != 12:
                errors.append("Unexpected broken pipe")
        except Exception as e:
            errors.append(type(e).__name__)

if __name__=='__main__':
    dll=Path('Check/bin/Release/net10.0/Check.dll')
    with ThreadingHTTPServer(('127.0.0.1',18081),Handler) as server:
        thread=Thread(target=server.serve_forever,daemon=True)
        thread.start()
        try:
            proc=subprocess.run(['dotnet',str(dll),'--local-model'],check=False,capture_output=True,text=True,timeout=40)
        finally:
            server.shutdown()
    assert proc.returncode==0, (proc.stdout, proc.stderr)
    assert len(seen)==12 and not errors, errors
    states=[line.split('state=')[1].split()[0] for line in proc.stdout.splitlines() if 'state=' in line]
    assert states==['Suggested','Suggested','NoSuggestion','Invalid','Unavailable','Unavailable','Unavailable','Unavailable',
                    'Unavailable','Suggested','NoSuggestion','TimedOut'],states
    print('12 loopback HTTP cases passed. Strict replies, timeout, malformed JSON, oversized responses, redirect refusal and no credentials.')
