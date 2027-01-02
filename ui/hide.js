(()=>{if(window.__seekHide)return;
const W=__WORDS__,list=__HAD__.map(h=>({s:h.selector}));
const box=document.createElement('div');box.style.cssText='all:initial;position:fixed;inset:0;z-index:2147483647;pointer-events:none';const root=box.attachShadow({mode:'closed'});
const sheet=new CSSStyleSheet();sheet.replaceSync(':host{all:initial}.o{position:fixed;border:2px solid #ef4444;background:rgba(239,68,68,.12);border-radius:6px;transition:all .06s;pointer-events:none}.o.back{border-color:#22c55e;background:rgba(34,197,94,.14)}.p{position:fixed;left:50%;bottom:24px;transform:translateX(-50%);background:#171717;color:#fff;font:13px/1 "Segoe UI",sans-serif;border-radius:99px;padding:6px 6px 6px 18px;display:flex;align-items:center;gap:2px;box-shadow:0 0 0 1px rgba(255,255,255,.14),0 8px 30px rgba(0,0,0,.4);pointer-events:auto;white-space:nowrap}span{margin-right:8px}button{all:unset;padding:8px 12px;border-radius:99px;cursor:pointer}button:hover{background:#333}button:focus-visible{outline:2px solid #888}.u{background:#fff;color:#171717;font-weight:600}.u:hover{background:#ddd}');root.adoptedStyleSheets=[sheet];
const make=(t,c,s)=>{const e=document.createElement(t);if(c)e.className=c;if(s)e.textContent=s;return e},show=(e,on)=>{e.style.display=on?'':'none'};
const o=make('div','o'),p=make('div','p'),text=make('span','',W.pick),undo=make('button','u',W.undo),like=make('button'),all=make('button'),done=make('button','',W.done);undo.title='Ctrl+Z';show(o);p.append(text,undo,like,all,done);root.append(o,p);document.documentElement.append(box);
let over=null,kin=null;const post=m=>chrome.webview.postMessage(m),find=s=>{try{return[...document.querySelectorAll(s)]}catch{return[]}},one=s=>find(s).length===1;

/* What is hidden has to be known again tomorrow: on another video, in another language, with the page built anew.
   So it goes by what the site calls its parts. Names made up for one visit, for one item or for how a thing is just now
   don't count, and neither do labels, which are written for people and change with what a button does. */
const passing=s=>/(^|[-_])(active|hover(ed)?|focus(ed)?|selected|open(ed)?|closed|expanded|collapsed|visible|hidden|show(n|ing)?|hide|loading|loaded|playing|paused|current|checked|disabled|autohide|pressed|dragging|animating)$/i.test(s);
const made=s=>/^(ember|react|radix|headlessui|yui|:r)/i.test(s)||s.split(/[-_:]+/).some(x=>{const u=(x.match(/[A-Z]/g)||[]).length;return/\d{4,}/.test(x)||x.length>=7&&/[a-z]\d+[a-z]|\d[a-z]+\d/i.test(x)||x.length>=9&&u/x.length>.3&&u<x.length});
const steady=s=>s&&s.length<60&&!made(s)&&!passing(s);
const kinds=e=>[...e.classList].filter(steady).slice(0,5),kind=e=>e.localName+kinds(e).map(c=>'.'+CSS.escape(c)).join('');
const calls=e=>{const r=[],c=kinds(e).map(x=>'.'+CSS.escape(x));if(steady(e.id))r.push('#'+CSS.escape(e.id),e.localName+'#'+CSS.escape(e.id));for(const a of['data-testid','data-test','data-test-id','itemprop']){const v=e.getAttribute(a);if(v&&v.length<80&&!made(v))r.push(e.localName+'['+a+'='+JSON.stringify(v)+']')}for(const x of c)r.push(e.localName+x);for(let i=0;i<c.length;i++)for(let j=i+1;j<c.length;j++)r.push(e.localName+c[i]+c[j]);if(c.length>2)r.push(e.localName+c.join(''));if(e.localName.includes('-'))r.push(e.localName);return r};
const nth=e=>{const same=[...e.parentElement.children].filter(x=>x.localName===e.localName);return e.localName+(same.length>1?':nth-of-type('+(same.indexOf(e)+1)+')':'')};
const among=e=>calls(e).find(s=>[...e.parentElement.children].filter(x=>x.matches(s)).length===1)||nth(e);
function name(e){if(e===document.body||e===document.documentElement||!e.parentElement)return e.localName;return calls(e).find(one)||name(e.parentElement)+'>'+among(e)}
/* One of a row of the same: a video among videos, a story among stories. */
const row=t=>{for(let x=t;x.parentElement&&x!==document.body;x=x.parentElement){const k=kind(x);if(k===x.localName&&!/-|^(li|tr|article)$/.test(k))continue;const same=[...x.parentElement.children].filter(y=>kind(y)===k);if(same.length>2)return{x,same,k}}return null};
const part=(x,t)=>t===x?'':(s=>s?' '+s:part(x,t.parentElement)+'>'+among(t))(calls(t).find(s=>x.querySelectorAll(s).length===1));
/* This one alone is known by where it leads, for its place in the row will be another's. */
const link=({x,same,k})=>{const a=x.matches('a[href]')?x:x.querySelector('a[href]'),h=a&&a.getAttribute('href'),key=h&&h.split('&')[0];if(!key||key.length<4||/^(#|javascript)/.test(key)||/[{}<]/.test(key)||same.filter(y=>[y,...y.querySelectorAll('a[href]')].some(b=>(b.getAttribute('href')||'').split('&')[0]===key)).length!==1)return null;
  const q='[href='+JSON.stringify(key)+'],[href^='+JSON.stringify(key+'&')+']';return(k===x.localName?name(x.parentElement)+'>':'')+k+(a===x?':is('+q+')':':has(a:is('+q+'))')};
function aim(t){const r=row(t);if(!r)return{s:name(t)};const rest=part(r.x,t),l=link(r);const s=l?l+rest:name(t);const every=name(r.x.parentElement)+'>'+r.k+rest;return{s,every,n:find(every).length}}

const at=e=>{const t=document.elementFromPoint(e.clientX,e.clientY);return !t||t===box||t===document.documentElement||t===document.body?null:t};
/* Up to the whole box a thing sits in, when it fills that box. */
const whole=t=>{while(t.parentElement&&t.parentElement!==document.body){const a=t.getBoundingClientRect(),b=t.parentElement.getBoundingClientRect();if(b.width>a.width+4||b.height>a.height+4)break;t=t.parentElement}return t};
const frame=(t,back)=>{const r=t.getBoundingClientRect();o.className=back?'o back':'o';show(o,true);o.style.left=r.left-2+'px';o.style.top=r.top-2+'px';o.style.width=r.width+'px';o.style.height=r.height+'px'};
const move=e=>{const t=e.composedPath().includes(box)?null:at(e);over=t&&whole(t);if(!over)return show(o);frame(over)};
const stop=e=>{if(e.composedPath().includes(box))return;e.preventDefault();e.stopImmediatePropagation()};
/* The last thing hidden that would be seen on this page if it came back, whenever it was hidden. */
const last=()=>{for(let i=list.length-1;i>=0;i--){const els=find(list[i].s).filter(e=>e.parentElement&&(e.parentElement===document.body||e.parentElement.getClientRects().length));if(els.length)return{i,els}}return null};
const tell=()=>{show(undo,!!last());all.textContent=W.all.replace('{0}',list.length);show(all,list.length>0);like.textContent=kin?W.like.replace('{0}',kin.n):'';show(like,!!kin)};
const put=(s,t,label)=>{const was=t.style.getPropertyValue('display'),pr=t.style.getPropertyPriority('display');t.style.setProperty('display','none','important');const g={s,t,was,pr,label};g.back=()=>{bare(g);gone.delete(g)};gone.add(g);list.push(g);post({seek:'hide',selector:s,label})};
const gone=window.__seekGone||Object.defineProperty(window,'__seekGone',{value:new Set}).__seekGone;
const bare=g=>{gone.delete(g);if(g.t)g.was?g.t.style.setProperty('display',g.was,g.pr):g.t.style.removeProperty('display')};
const click=e=>{if(e.composedPath().includes(box))return;stop(e);move(e);if(!over)return;const t=over,a=aim(t),label=(t.innerText||t.getAttribute('aria-label')||t.title||t.localName).trim().replace(/\s+/g,' ').slice(0,70)||t.localName;
  show(o);over=null;put(a.s,t,label);kin=a.every&&a.every!==a.s&&a.n>2?{s:a.every,n:a.n,t,label}:null;text.textContent=W.gone;tell()};
like.onclick=()=>{const k=kin,g=list.pop();if(!k||!g)return;kin=null;bare(g);post({seek:'show',selector:g.s});put(k.s,k.t,k.label);tell()};
let fade;const back=()=>{const l=last();if(!l)return;const g=list.splice(l.i,1)[0];kin=null;bare(g);post({seek:'show',selector:g.s});text.textContent=W.back;tell();
  clearTimeout(fade);fade=setTimeout(()=>{const e=l.els.find(x=>x.isConnected&&x.getClientRects().length);if(!e)return tell();const r=e.getBoundingClientRect();if(r.bottom<0||r.top>innerHeight)e.scrollIntoView({block:'center'});frame(e,true);tell();fade=setTimeout(()=>{if(o.classList.contains('back'))show(o)},1100)},220)};
undo.onclick=back;all.onclick=()=>{end();post({seek:'list'})};
const key=e=>{if(e.key==='Escape'){stop(e);end();post({seek:'done'})}else if((e.ctrlKey||e.metaKey)&&!e.shiftKey&&!e.altKey&&e.code==='KeyZ'){stop(e);back()}};
function end(){clearTimeout(fade);for(const t of['pointerdown','mousedown','mouseup','pointerup'])removeEventListener(t,stop,true);removeEventListener('mousemove',move,true);removeEventListener('click',click,true);removeEventListener('keydown',key,true);box.remove();delete window.__seekHide}
done.onclick=()=>{end();post({seek:'done'})};tell();
for(const t of['pointerdown','mousedown','mouseup','pointerup'])addEventListener(t,stop,true);addEventListener('mousemove',move,true);addEventListener('click',click,true);addEventListener('keydown',key,true);
Object.defineProperty(window,'__seekHide',{value:end,configurable:true})})()
