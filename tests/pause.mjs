// Ads let through on one site stay let through there, also in a page already open when the rules are handed to the engine again.
// Nothing leaves this computer: the engine is told that the ad hosts are here.
import http from 'http'; import fs from 'fs'; import path from 'path'; import { Seek, run, same, sleep } from './seek.mjs';
const ads = ['securepubads.g.doubleclick.net', 'pagead2.googlesyndication.com'];
const s = http.createServer((q, r) => {
  const u = q.url.split('?')[0], list = '[Adblock Plus 2.0]\n' + Array.from({ length: 20000 }, (_, i) => `||advert-${i}.example^$third-party`).join('\n');
  if (u.endsWith('.txt')) return setTimeout(() => r.end(list), 300);
  r.writeHead(200, { 'content-type': 'text/html', 'access-control-allow-origin': '*' }); r.end(u.startsWith('/ad') ? 'ad' : `<title>${u}</title><h1>${u}</h1>`);
}); await new Promise(ok => s.listen(0, '127.0.0.1', ok)); const port = s.address().port;
const A = `http://localhost:${port}/first`, B = `http://127.0.0.1:${port}/second`;
const args = `--remote-debugging-port=9813 --remote-allow-origins=* --host-resolver-rules="${ads.map(h => `MAP ${h} 127.0.0.1:${port}`).join(',')}"`;
const k = new Seek(9813, { SEEK_ENGINE_ARGS: args, SEEK_LISTS: `http://127.0.0.1:${port}/` });
const through = p => p.ev(`Promise.all(${JSON.stringify(ads)}.map(h=>fetch('http://'+h+'/ad?'+Math.random(),{mode:'no-cors'}).then(()=>1,()=>0))).then(r=>r.join(''))`);
const inFrame = p => p.ev(`new Promise(ok=>{const f=document.createElement('iframe');f.onload=()=>ok(1);f.src='http://${ads[0]}/ad?'+Math.random();document.body.append(f);setTimeout(()=>ok(0),1500)})`);
const file = f => path.join(k.dir, 'Shields', f), turn = () => k.S("say({a:'act',what:'site',act:'block'})");
const again = async (p, f) => { await p.ev('window.old=1'); await f(); await k.until(() => p.ev('!window.old&&document.readyState==="complete"'), 'the reload'); };
const stamp = () => { try { return fs.readFileSync(file('stamp'), 'utf8') + fs.statSync(file('stamp')).mtimeMs; } catch { return ''; } };
let a, b;
process.exit(await run('pause', k, [
  ['ads are stopped to begin with', async () => { a = await k.go(A); same(await through(a), '00', 'what came through'); }],
  ['paused: let through on the first reload', async () => { await again(a, turn); same(await through(a), '11', 'what came through'); }],
  ['and still, once new lists have come', async () => { await k.until(() => fs.existsSync(file('lists.json')) && stamp().includes('localhost'), 'the lists', 20000); await k.until(() => JSON.parse(fs.readFileSync(file('manifest.json'), 'utf8')).declarative_net_request.rule_resources.length === 3, 'the rules with them', 15000); await sleep(1500); same(await a.ev('!window.old'), true, 'the same page'); same(await through(a), '11', 'what came through'); }],
  ['another site is still guarded, and can be paused', async () => { b = await k.go(B); same(await through(b), '00', 'what came through'); await again(b, turn); same(await through(b), '11', 'what came through'); }],
  ['which leaves the first one as it was, frames and all', async () => { await sleep(500); same(await through(a), '11', 'what came through'); same(await inFrame(a), 1, 'a frame'); }],
  ['no longer paused: stopped on the first reload, the other not', async () => { await again(b, turn); same(await through(b), '00', 'what came through'); same(await through(a), '11', 'what came through on the first'); }],
]) ? 1 : 0);
