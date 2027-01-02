// Finding on a page: count, marks, Enter and arrows, and what happens to a search when the page or the tab changes.
//   node tests/find.mjs          on pages served from here
//   node tests/find.mjs --web    also example.org and Wikipedia, where the fault was first seen
import { Seek, serve, run, same, sleep } from './seek.mjs';
const fill = n => '<p>' + 'The river runs over stones and reeds near the red mill. '.repeat(n) + '</p>';
const css = '<style>body{font:18px sans-serif;background:#fff;color:#111}</style>';
const pdf = (() => { const o = ['<</Type/Catalog/Pages 2 0 R>>', '<</Type/Pages/Count 1/Kids[3 0 R]>>', '<</Type/Page/Parent 2 0 R/MediaBox[0 0 400 500]/Contents 4 0 R/Resources<</Font<</F 5 0 R>>>>>>']; const s = 'BT /F 30 Tf 40 400 Td (Heron and heron) Tj ET'; o.push(`<</Length ${s.length}>>stream\n${s}\nendstream`, '<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>'); let b = '%PDF-1.5\n'; const at = o.map((x, i) => { const y = b.length; b += `${i + 1} 0 obj${x}endobj\n`; return y; }); const x = b.length; return Buffer.from(b + `xref\n0 6\n0000000000 65535 f \n${at.map(a => String(a).padStart(10, '0') + ' 00000 n \n').join('')}trailer<</Size 6/Root 1 0 R>>\nstartxref\n${x}\n%%EOF`, 'latin1'); })();
const at = await serve({
  '/short': `<title>Short</title>${css}<h1>Short</h1><p>heron one</p><p>heron two</p><p>heron three</p>`,
  '/other': `<title>Other</title>${css}<h1>Other</h1><p>heron alone</p>`,
  '/long': `<title>Long</title>${css}<h1>Long</h1><p>A kingfisher retrieves its catch.</p>${fill(40).repeat(60)}<h2 id=down>Far down</h2>${fill(40).repeat(10)}`,
  '/paper.pdf': pdf
});
const k = new Seek(9811), W = 'Find on page';
const count = async () => (await k.windows(`list|${W}`)).split(' / ').slice(1, -3).join(' ');
const says = async want => { let c; for (let i = 0; i < 12; i++) { c = await count(); if (c === want) return c; await sleep(150); } same(c, want, 'the count'); };
const write = t => k.windows(`type|${W}|${W}|;chars|${W}|${t}`), key = c => k.windows(`key|${W}|${c}`), Enter = 13, Up = 38, Down = 40;
const top = p => p.ev('Math.round(scrollY)');
let p;
const tests = [
  ['typing shows position, count and marks', async () => { p = await k.go(at + '/short'); await k.do('find'); await write('heron'); await says('1 of 3'); await sleep(200); const m = await k.marks(); if (!m.current || !m.others) throw Error('marks: ' + JSON.stringify(m)); }],
  ['Enter goes on, and round to the first', async () => { await key(Enter); await says('2 of 3'); await key(Enter); await says('3 of 3'); await key(Enter); await says('1 of 3'); }],
  ['the arrow keys go on and back', async () => { await key(Down); await says('2 of 3'); await key(Up); await says('1 of 3'); await key(Up); await says('3 of 3'); }],
  ['so do the buttons', async () => { await k.windows(`do|${W}|Next`); await says('1 of 3'); await k.windows(`do|${W}|Previous`); await says('3 of 3'); }],
  ['words that are not there say None, and the next ones are found', async () => { await write('zebra'); await says('None'); await write('two'); await says('1 of 1'); }],
  ['another page in the tab: no old count, and Enter finds there', async () => { await write('heron'); await says('1 of 3'); await p.ev(`location.href='${at}/other';1`).catch(() => { }); await k.until(() => k.S("S.tabs.find(t=>t.active).label==='Other'&&!S.loading"), 'the other page'); await says(''); await key(Enter); await says('1 of 1'); }],
  ['from far down a long page to a word at its top', async () => { p = await k.go(at + '/long'); await k.do('find'); await p.ev("document.getElementById('down').scrollIntoView()"); await sleep(300); const was = await top(p); if (was < 5000) throw Error('not far down: ' + was); await write('retrieves'); await says('1 of 1'); await key(Enter); await says('1 of 1'); await sleep(300); const y = await top(p); if (y > 200) throw Error('still at ' + y); if (!(await k.marks()).current) throw Error('not marked'); }],
  ['the only one, left behind, is come back to', async () => { await p.ev("document.getElementById('down').scrollIntoView()"); await sleep(300); await key(Down); await sleep(500); const y = await top(p); if (y > 200) throw Error('still at ' + y); }],
  ['one search right after another, ten times, and none is lost', async () => { for (let i = 0; i < 5; i++) { await write('river'); await says('1 of 2800'); await write('kingfisher'); await says('1 of 1'); } }],
  ['another tab: no marks left behind, and Enter finds there', async () => { await write('heron'); await says('None'); await k.S("say({a:'show',id:S.tabs[0].id})"); await k.until(() => k.S('S.tabs[0].active'), 'the first tab'); await says(''); await key(Enter); await says('1 of 1'); }],
  ['closing takes the marks away, Find Next brings box and words back', async () => { await k.windows(`do|${W}|Close`); await sleep(400); const m = await k.marks(); if (m.current) throw Error('marks left: ' + JSON.stringify(m)); await k.do('findNext'); await says('1 of 1'); }],
  ['in a PDF', async () => { await k.shell.ev(`say({a:'go',kind:'url',value:'${at}/paper.pdf',fresh:true})`); await k.target(t => t.url.includes('edge_pdf')); await sleep(1500); await k.do('find'); await write('heron'); await says('1 of 2'); await key(Down); await says('2 of 2'); }],
];
if (process.argv.includes('--web')) tests.push(
  ['example.org: documentation', async () => { await k.go('https://example.org/'); await k.do('find'); await write('documentation'); const c = await k.until(async () => { const c = await count(); return /^1 of [1-9]/.test(c) && c; }, 'a count'); await key(Enter); await key(Down); await sleep(200); if (!(await k.marks()).current) throw Error('not marked'); return c; }],
  ['Wikipedia: from History to retrieves in the opening', async () => { const p = await k.go('https://en.wikipedia.org/wiki/Web_browser'); await p.ev("document.getElementById('History').scrollIntoView()"); await sleep(400); const was = await top(p); await k.do('find'); await write('retrieves'); await says('1 of 1'); await key(Enter); await key(Down); await sleep(500); const y = await top(p); if (y >= was) throw Error(`still at ${y}`); if (!(await k.marks()).current) throw Error('not marked'); return `${was} to ${y}`; }]);
process.exit(await run('find', k, tests) ? 1 : 0);
