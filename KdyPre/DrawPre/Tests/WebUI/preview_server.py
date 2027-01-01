"""Loopback-only UI preview using synthetic data. Never loads a game recording."""
import argparse
from http.server import ThreadingHTTPServer, SimpleHTTPRequestHandler
from pathlib import Path


parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--port',type=int,default=18766)
parser.add_argument('--ui-root',type=Path,help='Optional extracted release UIRoot for before/after comparisons.')
args=parser.parse_args()
fixture=Path(__file__).resolve().parent
root=args.ui_root.resolve() if args.ui_root else fixture.parent.parent/'UIRoot'


class Preview(SimpleHTTPRequestHandler):
    def __init__(self,*a,**kw):
        super().__init__(*a,directory=str(root),**kw)

    def do_GET(self):
        path=self.path.split('?',1)[0]
        if path in ('/','/index.html','/__fixture.js'):
            content=(fixture/'mock-bridge.js').read_bytes() if path=='/__fixture.js' else (root/'index.html').read_bytes().replace(
                b'<script type="module" src="./app.js">',b'<script src="/__fixture.js"></script><script type="module" src="./app.js">')
            self.send_response(200)
            self.send_header('Content-Type','application/javascript; charset=utf-8' if path=='/__fixture.js' else 'text/html; charset=utf-8')
            self.send_header('Cache-Control','no-store')
            self.send_header('Content-Length',str(len(content)))
            self.end_headers()
            self.wfile.write(content)
        else:
            super().do_GET()

    def log_message(self,*a):
        pass


print(f'DrawPre synthetic preview: http://127.0.0.1:{args.port}',flush=True)
ThreadingHTTPServer(('127.0.0.1',args.port),Preview).serve_forever()
