const el=(tag,cls,...kids)=>{const e=document.createElement(tag);if(cls)e.className=cls;for(const k of kids)if(k!=null)e.append(k);return e};
/* The words in the language chosen; English is what the code says. */
const W=/*@words*/{},LANG=W['New tab']?'vi':undefined,T=(s,...a)=>{s=W[s]??s;return a.length?s.replace(/\{(\d)\}/g,(_,i)=>a[i]):s};document.documentElement.lang=LANG||'en';
const plain=s=>s.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g,'').replace(/đ/g,'d');
const paths={sum:'<path d="M3.500 6h9M3.500 10h9"/>',search:'<circle cx="7" cy="7" r="4.5"/><path d="M10.5 10.5 14 14"/>',globe:'<circle cx="8" cy="8" r="6"/><path d="M2 8h12M8 2c4 4 4 8 0 12M8 2c-4 4-4 8 0 12"/>',command:'<path d="m5 4 4 4-4 4"/>',tab:'<rect x="2" y="3" width="12" height="10" rx="2"/><path d="M6 3v10"/>',
back:'<path d="M10 3 5 8l5 5"/>',forward:'<path d="m6 3 5 5-5 5"/>',reload:'<path d="M13 8a5 5 0 1 1-1.6-3.7M13 2v3h-3"/>',stop:'<path d="m4 4 8 8M12 4l-8 8"/>',plus:'<path d="M8 3v10M3 8h10"/>',close:'<path d="m4.5 4.5 7 7M11.5 4.5l-7 7"/>',
gear:'<g transform="scale(.6667)" stroke-width="2.1"><circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-2.82 1.17V21a2 2 0 0 1-4 0v-.09a1.65 1.65 0 0 0-2.91-1.08l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06A1.65 1.65 0 0 0 3.090 14H3a2 2 0 0 1 0-4h.09a1.65 1.65 0 0 0 1.080-2.910l-.06-.06a2 2 0 1 1 2.830-2.830l.06.06A1.65 1.65 0 0 0 10 3.090V3a2 2 0 0 1 4 0v.09a1.65 1.65 0 0 0 2.910 1.080l.06-.06a2 2 0 1 1 2.830 2.830l-.06.06A1.65 1.65 0 0 0 20.910 10H21a2 2 0 0 1 0 4h-.09a1.65 1.65 0 0 0-1.510 1z"/></g>',sliders:'<path d="M2 4h6M12 4h2M2 8h1M7 8h7M2 12h7M13 12h1"/><circle cx="10" cy="4" r="1.6"/><circle cx="5" cy="8" r="1.6"/><circle cx="11" cy="12" r="1.6"/>',shield:'<path d="M8 2 3 4v4c0 3 2 5 5 6 3-1 5-3 5-6V4z"/>',bookmark:'<path d="M4 2.5h8v11l-4-3-4 3z"/>',down:'<path d="M8 2.5v8M4.5 7 8 10.5 11.5 7M3 13.5h10"/>',puzzle:'<path d="M6 3.5a1.5 1.5 0 1 1 3 0V4h3v3h.5a1.5 1.5 0 1 1 0 3H12v3H4V4h2z"/>',
sound:'<path d="M3 6v4h2l3 2.5v-9L5 6z"/><path d="M10.5 6a3 3 0 0 1 0 4M12.3 4.2a5.5 5.5 0 0 1 0 7.6"/>',mute:'<path d="M3 6v4h2l3 2.5v-9L5 6z"/><path d="m11 6.5 3 3M14 6.5l-3 3"/>',pause:'<path d="M5.5 4v8M10.5 4v8"/>',mask:'<path d="M2 6c4-1.5 8-1.5 12 0 0 4-1.500 5-3 5S9 9.500 8 9.500 6.500 11 5 11 2 10 2 6z"/>',lock:'<rect x="3.500" y="7" width="9" height="6.500" rx="1.500"/><path d="M5.500 7V5a2.500 2.500 0 0 1 5 0v2"/>',more:'<path d="M3.500 8h.01M8 8h.01M12.500 8h.01" stroke-width="2.200"/>',folder:'<path d="M2 4.500h4l1.500 1.500H14v7H2z"/>',pencil:'<path d="m3 13 .5-2.500L11 3l2 2-7.500 7.500z"/>'};
const icon=(n,size=16)=>{const s=document.createElementNS('http://www.w3.org/2000/svg','svg');s.setAttribute('viewBox','0 0 16 16');s.setAttribute('width',size);s.setAttribute('height',size);s.innerHTML=paths[n];return s};
const say=o=>chrome.webview.postMessage(o);
const look={icons:{},glyph:'icons'};
function mark(host,label){const src=look.glyph==='icons'&&look.icons[host];if(src){const i=el('img','mark');i.src=src;i.draggable=false;return i}return el('span','letter',((host||label||'?').match(/[\p{L}\p{N}]/u)||['·'])[0])}

/* The one field: an address, some words, a command, or a tab you have open. */
class Omni{
  constructor(root,o){this.o=o;this.n=0;this.items=[];this.at=0;this.typed='';
    this.input=el('input');this.input.spellcheck=false;this.input.autocomplete='off';this.input.setAttribute('aria-label',T('Address or search'));this.input.placeholder=o.placeholder||T('Search or type an address');
    this.list=el('div','rows');this.list.setAttribute('role','listbox');
    root.classList.add('omni');root.append(el('div','field',this.input),this.list);
    this.input.addEventListener('input',e=>{this.typed=this.input.value;this.grew=!(e.inputType||'').startsWith('delete');this.touched=true;this.ask()});
    this.input.addEventListener('keydown',e=>this.key(e));
  }
  ask(){say({a:'ask',q:this.typed,n:++this.n,over:!!this.o.over,tabs:!!this.o.tabs})}
  reset(v){this.input.value=this.typed=v||'';this.items=[];this.touched=false;this.draw()}
  answers(m){if(m.n!==this.n)return;const was=this.items[this.at];this.items=m.items;
    if(this.moved&&was){const k=this.items.findIndex(i=>i.kind===was.kind&&i.value===was.value);this.at=k<0?0:k}else{this.at=0}
    const c=m.complete;
    if(c&&this.grew&&!this.moved&&this.input===document.activeElement&&this.input.selectionStart>=this.typed.length){
      const bare=this.typed.toLowerCase();if(c.startsWith(bare)){this.input.value=this.typed+c.slice(bare.length);this.input.setSelectionRange(this.typed.length,this.input.value.length)}}
    this.moved=false;this.draw()}
  draw(){this.list.replaceChildren(...this.items.map((i,k)=>{
      const g=i.kind==='url'||i.kind==='tab'?(i.host?mark(i.host,i.lead):icon('globe')):icon(i.kind==='command'||i.kind==='sum'?i.kind:'search');
      const r=el('div','row'+(k===this.at&&(this.typed||this.moved||this.o.tabs)?' on':''),g,el('span','lead',i.lead),el('span','after',i.after&&i.after!==i.lead?i.after:''),i.key||i.kind==='tab'?el('span','key',i.kind==='tab'?T('Switch to Tab'):i.key):null);
      r.setAttribute('role','option');
      /* A row that comes up under a pointer at rest isn't a choice; only moving it is. */
      r.onmousemove=e=>{const p=e.screenX+' '+e.screenY,still=this.spot==null||this.spot===p;this.spot=p;if(still)return;if(this.at!==k||!r.classList.contains('on')){this.at=k;this.moved=true;[...this.list.children].forEach((x,j)=>x.classList.toggle('on',j===k))}};
      r.onmousedown=e=>e.preventDefault();r.onclick=e=>this.go(i,e.ctrlKey);return r}));
    this.o.drawn&&this.o.drawn()}
  go(i,fresh){say({a:'go',kind:i.kind==='search'?'text':i.kind,value:i.kind==='search'?'':i.value,...(i.kind==='search'?{kind:'search',value:i.value}:{}),fresh:!!fresh})}
  key(e){
    if(e.key==='ArrowDown'||e.key==='ArrowUp'){e.preventDefault();if(!this.items.length)return;const first=!this.typed&&!this.moved&&!this.o.tabs;this.at=first?(e.key==='ArrowDown'?0:this.items.length-1):(this.at+(e.key==='ArrowDown'?1:-1)+this.items.length)%this.items.length;this.moved=true;const i=this.items[this.at];if(!this.o.tabs&&(i.kind==='url'||i.kind==='search'))this.input.value=i.value;this.draw()}
    else if(e.key==='Enter'){e.preventDefault();const i=this.items[this.at];
      if(i&&(this.touched||this.moved||this.o.tabs)&&(this.moved||this.o.tabs||this.answered()))this.go(i,e.altKey);
      else if(this.input.value.trim()&&!this.o.tabs)say({a:'go',kind:'text',value:this.input.value,fresh:e.altKey})}
    else if(e.key==='Escape'){e.preventDefault();this.o.escape&&this.o.escape()}
  }
  /* What is listed belongs to what is in the field, not to a letter ago. */
  answered(){const i=this.items[0];return i&&(i.kind==='command'||i.value.toLowerCase().includes(this.typed.trim().toLowerCase())&&this.last!==this.typed)}
}
