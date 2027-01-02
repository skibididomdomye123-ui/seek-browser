// A page that builds itself with a script, saved and opened again, is the page that was saved.
import fs from 'fs'; import os from 'os'; import path from 'path'; import { pathToFileURL } from 'url'; import { Seek, serve, run, same, sleep } from './seek.mjs';
const at = await serve({ '/built': "<!doctype html><meta charset=utf-8><title>Built</title><p>First</p><script>for(const t of['Hai','Три','Learn more']){const p=document.createElement('p');p.textContent=t;document.body.append(p)}document.body.prepend('Top ')</script>" });
const out = fs.mkdtempSync(path.join(os.tmpdir(), 'seek-saved-')), k = new Seek(9814, { SEEK_SAVE_TO: out }); // what the dialog starts with, without asking
const words = p => p.ev("document.body.innerText.replace(/\\s+/g,' ').trim()"); let was;
const bad = await run('save', k, [
  ['one file', async () => { const p = await k.go(at + '/built'); was = await words(p); same(was, 'Top First Hai Три Learn more', 'the page'); await k.do('save'); await k.until(() => fs.readdirSync(out).length, 'the file'); await sleep(800); same(fs.readdirSync(out).join(), 'Built.mhtml', 'what was saved'); }],
  ['opened again, nothing twice and in the same order', async () => { const p = await k.go(pathToFileURL(path.join(out, 'Built.mhtml')).href); same(await words(p), was, 'the page'); }],
]);
fs.rmSync(out, { recursive: true, force: true }); process.exit(bad ? 1 : 0);
