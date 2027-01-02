// The keys that other Windows browsers have too, and the ones that gave way to them.
import fs from 'fs'; import os from 'os'; import path from 'path'; import { Seek, serve, run, same, sleep } from './seek.mjs';
const editor = "<script>window.kept=0;addEventListener('keydown',e=>{if(e.ctrlKey&&e.code==='KeyS'){e.preventDefault();kept++}})</script>";
const at = await serve({ '/plain': '<title>Plain</title><h1>Plain</h1>', '/editor': '<title>Editor</title><h1>Editor</h1>' + editor, '/framed': '<title>Framed</title><iframe src=/editor></iframe>' });
const out = fs.mkdtempSync(path.join(os.tmpdir(), 'seek-saved-')), k = new Seek(9812, { SEEK_SAVE_TO: out }); // saved there without asking
const kept = () => JSON.parse(fs.readFileSync(path.join(k.dir, 'bookmarks.json'), 'utf8')).map(b => b.url);
const marked = n => k.until(() => { try { return kept().length === n; } catch { return n === 0; } }, n + ' bookmarks');
const tabs = n => k.until(() => k.S(`S.tabs.length===${n}`), n + ' tabs');
const bad = await run('keys', k, [
  ['Ctrl+D bookmarks and opens no tab', async () => { await k.go(at + '/plain'); await sleep(500); const n = await k.S('S.tabs.length'); await k.press('17,68'); await marked(1); same(kept()[0], at + '/plain', 'the bookmark'); same(await k.S('S.tabs.length'), n, 'the number of tabs'); }],
  ['Ctrl+Shift+B still does as well', async () => { await k.press('17,16,66'); await marked(0); }],
  ['Ctrl+Shift+K duplicates the tab', async () => { const n = await k.S('S.tabs.length'); await k.press('17,16,75'); await tabs(n + 1); await sleep(800); }],
  ['Ctrl+Alt+S folds the sidebar and brings it back', async () => { await k.press('17,18,83'); await k.until(() => k.S('S.fold'), 'folding'); await k.press('17,18,83'); await k.until(() => k.S('!S.fold'), 'unfolding'); }],
  ['Ctrl+S saves the page and leaves the sidebar', async () => { await k.press('17,83'); await k.until(() => fs.readdirSync(out).length === 1, 'a saved file'); same(await k.S('!!S.fold'), false, 'folded'); }],
  ['Ctrl+S in an editor is the editor\'s', async () => { const p = await k.go(at + '/editor'); await sleep(500); await k.press('17,83'); await k.until(() => p.ev('kept===1'), 'the page to hear it'); await sleep(1200); same(fs.readdirSync(out).length, 1, 'the number of files'); }],
  ['and in an editor inside a frame', async () => { const p = await k.go(at + '/framed'); await sleep(500); await p.ev('frames[0].focus()'); await k.press('17,83'); await k.until(() => p.ev('frames[0].kept===1'), 'the frame to hear it'); await sleep(1200); same(fs.readdirSync(out).length, 1, 'the number of files'); }],
]);
fs.rmSync(out, { recursive: true, force: true }); process.exit(bad ? 1 : 0);
