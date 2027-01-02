// What a page has finished with is cleared once the page is left, and a page that hangs or never finishes coming in
// doesn't keep the others from being cared for.
import http from 'http'; import { Seek, run, same, sleep } from './seek.mjs';
// The page says itself when its waste is cleared; it makes none afterwards, so nothing else brings that about.
const waste = `window.keep=Array.from({length:50000},(_,i)=>({i,s:'row '+i}));const seen=new FinalizationRegistry(()=>window.cleared=Date.now());(()=>{let w={a:Array.from({length:200000},(_,i)=>({i,s:'w'+i}))};seen.register(w,1);w=null})()`;
const s = http.createServer((q, r) => {
  if (q.url === '/never') return;
  r.writeHead(200, { 'content-type': 'text/html' });
  r.end(`<title>${q.url}</title><h1>${q.url}</h1><input id=i><div style="height:3000px"></div><script>${q.url === '/hang' ? "document.onvisibilitychange=()=>{if(document.hidden)setTimeout(()=>{const t=Date.now();while(Date.now()-t<25000);},300)}" : waste}</script>${q.url === '/slow' ? '<img src=/never>' : ''}`);
}); await new Promise(ok => s.listen(0, '127.0.0.1', ok)); const port = s.address().port;
const at = (host, p) => `http://${host}.localhost:${port}${p}`;
const k = new Seek(9815, { SEEK_LISTS: 'off', SEEK_REST_SECONDS: '4', SEEK_SLEEP_SECONDS: '14' });
const tab = p => `S.tabs.find(t=>t.label===${JSON.stringify(p)})`;
const heap = async p => Math.round((await p.send('Runtime.getHeapUsage')).totalSize / 1e6);
const page = p => k.target(t => t.type === 'page' && t.url.endsWith(p));
let a, before;
process.exit(await run('memory', k, [
  ['a page that is left clears its waste', async () => { a = await k.go(at('one', '/a')); await sleep(500); before = await heap(a); await k.go(at('two', '/b')); await k.until(async () => { const now = await heap(a); return now < before / 2 ? `${before} to ${now}` : Promise.reject(Error(`${before} to ${now} MB`)); }, 'the waste to go', 9000); }],
  ['and keeps what it needs', async () => { same(await a.ev('keep.length+keep[49999].s'), '50000row 49999', 'its rows'); }],
  ['a page that hangs holds up no other', async () => { await k.go(at('three', '/hang')); await k.go(at('four', '/c')); await k.go(at('five', '/d')); await k.until(() => k.S(tab('/c') + '.asleep'), 'the page left after it to sleep', 24000); }],
  ['the window still answers', async () => { await k.S(`say({a:'go',kind:'url',value:'${at('six', '/slow')}',fresh:true})`); await page('/slow'); await sleep(700); same(await k.S(tab('/slow') + '.loading'), true, 'still coming in'); await k.S(`say({a:'show',id:${tab('/c')}.id})`); const c = await page('/c'); await k.until(() => c.ev('keep.length===50000'), 'the sleeping page back'); }],
]) ? 1 : 0);
