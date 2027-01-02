// A file that is in is said to be in, whatever it is and wherever the tab it came from went meanwhile.
import http from 'http'; import fs from 'fs'; import os from 'os'; import path from 'path'; import crypto from 'crypto'; import { Seek, run, same, sleep } from './seek.mjs';
const exe = Buffer.concat([fs.readFileSync(process.env.SEEK_EXE || new URL('../dist/Seek.exe', import.meta.url)), crypto.randomBytes(3e6)]); // a program nobody has seen before
const plain = crypto.randomBytes(3e6), out = fs.mkdtempSync(path.join(os.tmpdir(), 'seek-got-'));
const at = await new Promise(ok => { const s = http.createServer(async (q, r) => {
  const name = q.url.slice(1);
  if (!/\./.test(name) || name === 'favicon.ico') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end('<title>Files</title><p>Files'); }
  const b = name.endsWith('.exe') ? exe : plain;
  r.writeHead(200, { 'content-type': 'application/octet-stream', 'content-disposition': 'attachment; filename=' + name, ...(name.startsWith('unsized') ? {} : { 'content-length': b.length }) });
  for (let i = 0; i < b.length; i += 5e5) { r.write(b.subarray(i, i + 5e5)); if (name.includes('slow')) await sleep(1300); } r.end();
}).listen(0, '127.0.0.1', () => ok('http://127.0.0.1:' + s.address().port)); });
const port = 9840 + process.pid % 100, k = new Seek(port, { SEEK_SAVE_TO: out }); let p;
const kept = n => { try { return JSON.parse(fs.readFileSync(path.join(k.dir, 'downloads.json'), 'utf8').replace(/^\uFEFF/, '')).find(l => l.name === n)?.state; } catch { } };
// A click as from a mouse: a page that starts downloads by itself has the engine ask about that first.
const get = async n => { await p.ev(`document.body.innerHTML='<a href="/${n}" style="position:fixed;inset:0;display:block">${n}</a>'`); for (const type of ['mousePressed', 'mouseReleased']) await p.send('Input.dispatchMouseEvent', { type, x: 300, y: 300, button: 'left', clickCount: 1 }); };
const done = async (n, ms = 15000) => { await k.until(() => kept(n) === 'done', n + ' to be done', ms); same(fs.statSync(path.join(out, n)).size, (n.endsWith('.exe') ? exe : plain).length, 'its size'); await k.until(async () => (await k.S('S.loot==null')), 'the gauge to go'); };
const row = async (n, b) => {
  await k.do('downloads'); const o = await k.target(t => t.title === 'Seek panel');
  return k.until(() => o.ev(`(()=>{const r=[...document.querySelectorAll('.item')].find(i=>i.innerText.includes('${n}'));if(!r)return'';const s=r.innerText;${b ? `[...r.querySelectorAll('button')].find(x=>x.innerText.trim()==='${b}').click()` : ''};return s})()`), 'the list with ' + n);
};
const asked = async n => { await k.until(async () => (await row(n)).includes('keep or delete'), n + ' to be asked about', 8000); await k.until(() => k.S('S.loot==null'), 'the gauge to go'); };
const answer = async w => same(await k.windows(`do|Keep this file?|${w}`), 'do ' + w, 'the answer');
const web = n => /ZoneId=3/.test(fs.readFileSync(path.join(out, n) + ':Zone.Identifier', 'utf8'));
const bad = await run('download', k, [
  ['a file', async () => { p = await k.go(at + '/'); await get('plain.bin'); await done('plain.bin'); }],
  ['one of unknown size, slowly', async () => { await get('unsized-slow.bin'); await sleep(3500); same(/keep or delete/.test(await row('unsized-slow.bin')), false, 'asked about while it comes'); await done('unsized-slow.bin'); }],
  ['a program nobody knows: asked about, and not shown as still coming', async () => { await get('keep.exe'); await asked('keep.exe'); }],
  ['kept, it is done', async () => { await answer('Keep'); await done('keep.exe'); same(web('keep.exe'), true, 'known to be from the web'); same(fs.readFileSync(path.join(out, 'keep.exe')).equals(exe), true, 'the same file'); same(fs.readdirSync(out).filter(f => f.includes('.seek-')).length, 0, 'nothing left beside it'); }],
  ['deleted, it is stopped and gone', async () => { await get('drop.exe'); await asked('drop.exe'); await answer('Delete'); await k.until(() => kept('drop.exe') === 'stopped', 'drop.exe to be stopped'); same(fs.existsSync(path.join(out, 'drop.exe')), false, 'the file there'); }],
  ['the tab closed meanwhile, it can still be kept', async () => { await get('late.exe'); await asked('late.exe'); await k.go(at + '/other'); await k.do('previous'); await sleep(300); await k.do('close'); await sleep(800); await answer('Not now'); await row('late.exe', 'Answer'); await answer('Keep'); await done('late.exe'); }],
  ['Edge has shown nothing of its own', async () => same((await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()).filter(t => t.url.startsWith('edge:')).length, 0, 'its windows')],
  ['left unanswered, closing Seek asks first', async () => { p = await k.go(at + '/'); await get('last.exe'); await asked('last.exe'); k.shell.ev(`say({a:'window',id:'close'})`).catch(() => { }); await sleep(2500); same(k.p.exitCode, null, 'Seek gone'); same(fs.existsSync(path.join(out, 'last.exe')), true, 'the file there'); }],
]);
if (bad) console.log(fs.readdirSync(out).map(f => f + ' ' + fs.statSync(path.join(out, f)).size).join('\n'));
fs.rmSync(out, { recursive: true, force: true }); process.exit(bad ? 1 : 0);
