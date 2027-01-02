// Starts a Seek of its own, with its data in a temporary folder, and drives it. Your own Seek and its data are not touched.
import http from 'http'; import fs from 'fs'; import os from 'os'; import path from 'path'; import zlib from 'zlib';
import { spawn, execFile } from 'child_process'; import { fileURLToPath } from 'url';
const here = path.dirname(fileURLToPath(import.meta.url));
export const sleep = ms => new Promise(r => setTimeout(r, ms));
const ps = (file, ...a) => new Promise((ok, no) => execFile('powershell', ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', path.join(here, file), ...a.map(String)], (e, o) => e ? no(e) : ok(String(o).trim())));

export function serve(pages) {
  return new Promise(ok => {
    const s = http.createServer((q, r) => {
      const p = pages[new URL(q.url, 'http://x').pathname];
      if (!p) { r.writeHead(404); return r.end(); }
      r.writeHead(200, { 'content-type': Buffer.isBuffer(p) ? 'application/pdf' : 'text/html; charset=utf-8' }); r.end(p);
    }).listen(0, '127.0.0.1', () => ok('http://127.0.0.1:' + s.address().port));
  });
}

class Page {
  constructor(t) { this.t = t; this.n = 0; this.wait = new Map; }
  open() { return new Promise((ok, no) => { this.s = new WebSocket(this.t.webSocketDebuggerUrl); this.s.onopen = () => ok(this); this.s.onerror = no; this.s.onclose = () => { for (const [, no] of this.wait.values()) no(Error('closed')); this.wait.clear(); }; this.s.onmessage = m => { m = JSON.parse(m.data); const w = this.wait.get(m.id); if (w) { this.wait.delete(m.id); m.error ? w[1](Error(m.error.message)) : w[0](m.result); } }; }); }
  send(method, params = {}) { return new Promise((ok, no) => { const id = ++this.n; this.wait.set(id, [ok, no]); this.s.send(JSON.stringify({ id, method, params })); }); }
  async ev(expression) { const r = await this.send('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true, userGesture: true }); if (r.exceptionDetails) throw Error(r.exceptionDetails.exception?.description || r.exceptionDetails.text); return r.result.value; }
}

export class Seek {
  constructor(port, env = {}) {
    this.port = port; this.dir = fs.mkdtempSync(path.join(os.tmpdir(), 'seek-test-')); fs.writeFileSync(path.join(this.dir, 'prefs.json'), '{}');
    const exe = process.env.SEEK_EXE || path.join(here, '..', 'dist', 'Seek.exe');
    this.p = spawn(exe, [], { stdio: 'ignore', env: { ...process.env, SEEK_DATA: this.dir, SEEK_LANG: 'en', SEEK_LISTS: 'off', SEEK_ENGINE_ARGS: `--remote-debugging-port=${port} --remote-allow-origins=*`, ...env } });
    this.gone = new Promise(r => this.p.on('exit', r));
  }
  async target(f, ms = 15000) {
    for (const end = Date.now() + ms; ;) {
      let l = []; try { l = await (await fetch(`http://127.0.0.1:${this.port}/json/list`)).json(); } catch { }
      const t = l.find(f); if (t) return new Page(t).open();
      if (Date.now() > end) throw Error('no such page; there are: ' + l.map(t => t.url.slice(0, 80)).join(', ')); await sleep(100);
    }
  }
  async ready() { this.shell = await this.target(t => t.title === 'Seek'); await this.until(() => this.S('!!S'), 'the shell'); return this; }
  S(e) { return this.shell.ev('(' + e + ')'); }
  do(id) { return this.shell.ev(`say({a:'do',id:'${id}'})`); }
  async go(url) { await this.shell.ev(`say({a:'go',kind:'url',value:${JSON.stringify(url)},fresh:true})`); const p = await this.target(t => t.type === 'page' && t.url === url); await this.until(() => this.S('!S.loading'), 'loading ' + url, 20000); await sleep(300); return p; }
  async until(f, what, ms = 5000) { let v; for (const end = Date.now() + ms; Date.now() < end; await sleep(80)) try { v = await f(); if (v) return v; } catch (e) { v = e.message; } throw Error(`waited for ${what}, last: ${v}`); }
  /// Keys as from a keyboard, to whatever in Seek has the focus. Codes joined by commas: 17,83 is Ctrl+S.
  async press(keys) { const r = await ps('keys.ps1', this.p.pid, keys); if (r !== 'sent') throw Error('keys: ' + r); }
  windows(steps) { return ps('windows.ps1', this.p.pid, steps); }
  /// How many points of what Seek shows have the colour found words are marked in: the current one orange, the others yellow.
  async marks() {
    const f = path.join(this.dir, 'shot.png'); await ps('shot.ps1', this.p.pid, f); const n = { current: 0, others: 0 };
    for (const [r, g, b] of pixels(fs.readFileSync(f))) if (r > 235 && b < 70) { if (g > 120 && g < 175) n.current++; else if (g > 230) n.others++; }
    return n;
  }
  async stop() { await this.shell.ev(`say({a:'window',id:'close'})`).catch(() => { }); await Promise.race([this.gone, sleep(8000)]); this.p.kill(); await sleep(500); try { fs.rmSync(this.dir, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 }); } catch { } }
  log() { try { return fs.readFileSync(path.join(this.dir, 'log.txt'), 'utf8'); } catch { return ''; } }
}

function* pixels(png) { // what GDI+ writes: 8 bits a channel, RGB or RGBA, not interlaced
  let at = 8, w, h, n; const parts = [];
  while (at < png.length) { const len = png.readUInt32BE(at), k = png.toString('latin1', at + 4, at + 8), d = png.subarray(at + 8, at + 8 + len); if (k === 'IHDR') { w = d.readUInt32BE(0); h = d.readUInt32BE(4); n = d[9] === 6 ? 4 : 3; } if (k === 'IDAT') parts.push(d); at += len + 12; }
  const raw = zlib.inflateSync(Buffer.concat(parts)), row = w * n; let up = Buffer.alloc(row);
  for (let y = 0; y < h; y++) {
    const how = raw[y * (row + 1)], now = Buffer.from(raw.subarray(y * (row + 1) + 1, (y + 1) * (row + 1)));
    for (let i = 0; i < row; i++) { const a = i < n ? 0 : now[i - n], b = up[i], c = i < n ? 0 : up[i - n]; let p = 0; if (how === 1) p = a; else if (how === 2) p = b; else if (how === 3) p = (a + b) >> 1; else if (how === 4) { const q = a + b - c, x = Math.abs(q - a), z = Math.abs(q - b), v = Math.abs(q - c); p = x <= z && x <= v ? a : z <= v ? b : c; } now[i] = now[i] + p; }
    for (let i = 0; i < row; i += n) yield [now[i], now[i + 1], now[i + 2]]; up = now;
  }
}

export async function run(name, seek, tests) {
  let bad = 0; try { await seek.ready(); } catch (e) { console.log('FAIL start:', e.message); seek.p.kill(); return 1; }
  for (const [what, f] of tests) try { const said = await f(); console.log('ok  ', name + ':', what, said ?? ''); } catch (e) { bad++; console.log('FAIL', name + ':', what, '-', e.message.slice(0, 300)); }
  const log = seek.log(); if (log) { bad++; console.log('FAIL', name + ': the log is not empty\n' + log.slice(0, 500)); } await seek.stop(); return bad;
}
export const same = (a, b, what = '') => { if (a !== b) throw Error(`${what} is ${JSON.stringify(a)}, not ${JSON.stringify(b)}`); };
