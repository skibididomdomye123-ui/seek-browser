(()=>{if(window.__seekHide)return;
const box=document.createElement('div');box.style.cssText='all:initial;position:fixed;inset:0;z-index:2147483647;pointer-events:none';const root=box.attachShadow({mode:'closed'});
const sheet=new CSSStyleSheet();sheet.replaceSync(':host{all:initial}.o{position:fixed;border:2px solid #ef4444;background:rgba(239,68,68,.12);border-radius:6px;transition:all .06s;pointer-events:none}.p{position:fixed;left:50%;bottom:24px;transform:translateX(-50%);background:#171717;color:#fff;font:13px/1 "Segoe UI",sans-serif;border-radius:99px;padding:6px 6px 6px 18px;display:flex;align-items:center;gap:8px;box-shadow:0 8px 30px rgba(0,0,0,.3);pointer-events:auto;white-space:nowrap}button{all:unset;padding:8px 12px;border-radius:99px;cursor:pointer}button:hover{background:#333}');root.adoptedStyleSheets=[sheet];
const o=document.createElement('div');o.className='o';const p=document.createElement('div');p.className='p';const text=document.createElement('span');text.textContent='Click what you don\u2019t want to see';const undo=document.createElement('button');undo.textContent='Undo';undo.hidden=true;undo.style.display='none';const done=document.createElement('button');done.textContent='Done';p.append(text,undo,done);root.append(o,p);document.documentElement.append(box);
let over=null;const gone=[];const post=m=>chrome.webview.postMessage(m);
const steady=s=>s&&s.length<60&&!/\d{4,}|[0-9a-f]{8,}|^(ember|react|radix|headlessui|:r)/i.test(s);
const one=s=>{try{return document.querySelectorAll(s).length===1}catch(e){return false}};
function name(e){
  if(steady(e.id)&&one('#'+CSS.escape(e.id)))return '#'+CSS.escape(e.id);
  for(const a of['data-testid','data-test','aria-label','role','name']){const v=e.getAttribute(a);if(v&&v.length<80){const s=e.localName+'['+a+'='+JSON.stringify(v)+']';if(one(s))return s}}
  const c=[...e.classList].filter(steady).slice(0,3);if(c.length){const s=e.localName+c.map(x=>'.'+CSS.escape(x)).join('');if(one(s))return s}
  const up=e.parentElement;if(!up||e===document.body)return e.localName;
  const same=[...up.children].filter(x=>x.localName===e.localName);return name(up)+'>'+e.localName+(same.length>1?':nth-of-type('+(same.indexOf(e)+1)+')':'')}
const at=e=>{const t=document.elementFromPoint(e.clientX,e.clientY);return !t||t===box||t===document.documentElement||t===document.body?null:t};
/* Up to the whole box a thing sits in, when it fills that box. */
const whole=t=>{while(t.parentElement&&t.parentElement!==document.body){const a=t.getBoundingClientRect(),b=t.parentElement.getBoundingClientRect();if(b.width>a.width+4||b.height>a.height+4)break;t=t.parentElement}return t};
const move=e=>{const t=e.composedPath()[0]===undefined||e.composedPath().includes(box)?null:at(e);over=t&&whole(t);if(!over){o.style.display='none';return}const r=over.getBoundingClientRect();o.style.display='';o.style.left=r.left-2+'px';o.style.top=r.top-2+'px';o.style.width=r.width+'px';o.style.height=r.height+'px'};
const stop=e=>{if(e.composedPath().includes(box))return;e.preventDefault();e.stopImmediatePropagation()};
const click=e=>{if(e.composedPath().includes(box))return;stop(e);move(e);if(!over)return;const s=name(over),t=over;const words=(t.getAttribute('aria-label')||t.innerText||t.localName).trim().replace(/\s+/g,' ').slice(0,70)||t.localName;
  const was=t.style.getPropertyValue('display'),pr=t.style.getPropertyPriority('display');t.style.setProperty('display','none','important');gone.push({s,t,was,pr});o.style.display='none';over=null;text.textContent='Hidden on this site';undo.style.display='';post({seek:'hide',selector:s,label:words})};
undo.onclick=()=>{const g=gone.pop();if(!g)return;g.was?g.t.style.setProperty('display',g.was,g.pr):g.t.style.removeProperty('display');post({seek:'show',selector:g.s});if(!gone.length){undo.style.display='none';text.textContent='Click what you don\u2019t want to see'}};
const key=e=>{if(e.key==='Escape'){stop(e);end();post({seek:'done'})}};
function end(){for(const t of['pointerdown','mousedown','mouseup','pointerup'])removeEventListener(t,stop,true);removeEventListener('mousemove',move,true);removeEventListener('click',click,true);removeEventListener('keydown',key,true);box.remove();delete window.__seekHide}
done.onclick=()=>{end();post({seek:'done'})};
for(const t of['pointerdown','mousedown','mouseup','pointerup'])addEventListener(t,stop,true);addEventListener('mousemove',move,true);addEventListener('click',click,true);addEventListener('keydown',key,true);
Object.defineProperty(window,'__seekHide',{value:end,configurable:true})})()
