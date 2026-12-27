#!/usr/bin/env python3
"""tools/update-server.py <folder> <port> [break after N pieces]: stands in for the GitHub release when the Update button is tested: files with byte ranges."""
import http.server, os, sys
root, port, cut = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]) if len(sys.argv) > 3 else 0
served = 0
class H(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        global served
        p = os.path.join(root, os.path.basename(self.path.split('?')[0]))
        if not os.path.isfile(p): self.send_error(404); return
        n, r = os.path.getsize(p), self.headers.get('Range'); a, b = 0, n - 1
        if r:
            a, b = (int(x) for x in r.split('=')[1].split('-')); served += 1
            if cut and served > cut: self.send_error(503); return
        self.send_response(206 if r else 200); self.send_header('Content-Length', str(b - a + 1)); self.end_headers()
        with open(p, 'rb') as f: f.seek(a); self.wfile.write(f.read(b - a + 1))
        print(os.path.basename(p), b - a + 1, flush=True)
    def log_message(self, *a): pass
http.server.ThreadingHTTPServer(('127.0.0.1', port), H).serve_forever()
