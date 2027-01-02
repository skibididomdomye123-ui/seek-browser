(()=>{const old=document.getElementById('seek-reader');if(old){old.close();return 'off'}
const P=__PREFS__,T=__WORDS__,tell=o=>{try{chrome.webview.postMessage({seek:'reader',...o})}catch{}};
/* The piece of the page carrying the most prose, marked down for every link in it. */
const prose=e=>{let n=0;const ps=e.querySelectorAll('p');if(ps.length<2)return 0;for(const p of ps)n+=p.textContent.trim().length;if(n<400)return 0;let links=0;for(const a of e.querySelectorAll('a'))links+=a.textContent.length;const all=e.textContent.length||1;return links/all>.6?0:n*(1-links/all)};
let best=null,top=0;for(const e of document.querySelectorAll('article,main,[role=main],[itemprop=articleBody],section,div')){const n=prose(e);if(n>top*1.08||(best&&best.contains(e)&&n>top*.9)){top=Math.max(n,top*.97);best=e}}
/* A front page is no article: it is the headlines on it, each with its picture, its line or two, and when it came. */
const el=(t,c,...k)=>{const e=document.createElement(t);if(c)e.className=c;e.append(...k.filter(x=>x!=null&&x!==''));return e},tidy=s=>(s||'').replace(/\s+/g,' ').trim(),host=location.hostname.replace(/^www\./,''),named=tidy(document.querySelector('meta[property="og:site_name"]')?.content),site=!named||/:\/\//.test(named)||named.length>40?host:named;
/* Words set apart by the look of the page alone would otherwise run together. */
const words=e=>{let s='';for(const n of e.childNodes){if(n.nodeType===3)s+=n.data;else if(n.nodeType===1&&!/^(script|style|noscript|svg)$/i.test(n.localName)){const d=getComputedStyle(n).display;if(d==='none')continue;s+=d.startsWith('inline')&&d!=='inline-block'&&d!=='inline-flex'?words(n):' '+words(n)+' '}}return s};
const seen=e=>{const r=e.getBoundingClientRect();return r.width>20&&r.height>6&&getComputedStyle(e).visibility!=='hidden'},here=location.href.split('#')[0];
const news=(()=>{const by=new Map(),far='nav,footer,aside [role=menu],[role=navigation],#seek-reader';
  const note=(h,a)=>{const text=tidy(words(h));if(!a||!/^https?:/.test(a.href)||a.href.split('#')[0]===here||text.length<18||text.length>240||h.closest(far)||!seen(h))return;const k=a.href.split('#')[0];if(!by.has(k))by.set(k,{h,a,text,url:a.href})};
  for(const h of document.querySelectorAll('h1,h2,h3,h4'))note(h,h.querySelector('a[href]')||h.closest('a[href]'));
  if(by.size<6&&!best)for(const a of document.querySelectorAll('a[href]'))if(tidy(a.textContent).length>=28&&!a.querySelector('p,div p,h1,h2,h3,h4')&&a.parentElement.localName!=='p')note(a,a);
  return[...by.values()].slice(0,120)})();
const inside=best?news.filter(n=>best.contains(n.h)).length:0;
/* A piece of writing may have links and headlines around it: what tells is how much there is to read for each of them. */
const much=best?[...best.querySelectorAll('p')].reduce((n,p)=>{const t=p.textContent.length;return t<80||p.closest('a')?n:n+t},0):0,home=location.pathname==='/',article=best&&(!home&&document.querySelector('meta[property="og:type"][content="article" i]')||much>450*Math.max(1,inside));
const front=news.length>=6&&!article&&(!best||inside>=5||home&&news.length>=8);
if(!best&&!front)return 'none';
const time=/(\d+\s*(?:giây|phút|giờ|ngày|tuần|tháng|năm)(?:\s*trước)?|hôm qua|vừa xong|\d+\s*(?:seconds?|secs?|minutes?|mins?|hours?|hrs?|days?|weeks?|months?|[mhd])\s+ago|yesterday|just now|\d{1,2}[\/.-]\d{1,2}[\/.-]\d{2,4})/i;
const cards=()=>{const heads=news.map(n=>n.h),used=new Set();return news.map(n=>{
  /* The card is as much of the page around the headline as holds no other headline. */
  let c=n.h;for(let i=0;i<7&&c.parentElement&&c.parentElement!==document.body;i++){const up=c.parentElement;if(heads.some(h=>h!==n.h&&up.contains(h)))break;c=up}
  let pic=null,size=0,from='';for(const i of c.querySelectorAll('img')){const r=i.getBoundingClientRect(),w=r.width,h=r.height,u=i.currentSrc&&!i.currentSrc.startsWith('data:')?i.currentSrc:i.dataset.src||i.dataset.original||i.dataset.lazySrc||'';if(w>=90&&h>=60){if(w*h>size&&u&&!used.has(u)){size=w*h;pic=u}}else if(w>12&&w/h>1.4&&!from&&tidy(i.alt).length>1&&tidy(i.alt).length<30&&tidy(i.alt)!==n.text)from=tidy(i.alt)}
  if(pic)used.add(pic);
  let more='';for(const p of c.querySelectorAll('p,[class*=desc],[class*=summary],[class*=sapo],[class*=excerpt]')){if(p.contains(n.h)||n.h.contains(p))continue;const t=tidy(words(p));if(t.length>more.length&&t.length>=40&&t!==n.text)more=t}
  const t=c.querySelector('time'),rest=c===n.h?'':tidy(words(c)).replace(n.text,' ').replace(more,' '),when=t&&tidy(t.textContent).length<40&&tidy(t.textContent)||(rest.match(time)||[''])[0];
  return{...n,pic,more:more.slice(0,260),meta:[from,when].filter(Boolean).join(' · ')}})};
let kind,w=el('div');w.id='w';
if(front){kind='front';const f=el('div','f',new Date().toLocaleDateString(document.documentElement.lang||undefined,{weekday:'long',day:'numeric',month:'long'})),l=el('div','list');
  cards().forEach((n,i)=>{const im=n.pic?el('img'):null;if(im){im.src=n.pic;im.alt='';im.loading=i<6?'eager':'lazy';im.onerror=()=>im.remove()}const a=el('a','card'+(i===0&&im?' first':''),el('div','say',el('h2','',n.text),n.more?el('p','',n.more):null,n.meta?el('div','meta',n.meta):null),im);a.href=n.url;l.append(a)});
  w.className='front';w.append(el('h1','t',site),f,l)}
else{kind='on';
/* The piece found so far may be most of the page. What the page calls its article is the article, when enough is written in it;
   and then down to the one box that holds nearly all of it, past menus and titles beside it. */
const words1=es=>[...es].filter(p=>p.offsetHeight&&!p.closest('footer,aside,nav,form,[role=dialog],body [class*=popup i],body [class*=feedback i]')).map(p=>{const n=tidy(p.textContent).length;let l=0;for(const a of p.querySelectorAll('a'))l+=a.textContent.length;return n<40||l>n*.5?null:[p,n]}).filter(Boolean);
let text=words1(document.querySelectorAll('p'));const held=e=>text.reduce((n,[p,l])=>e.contains(p)?n+l:n,0);
/* Some sites write their paragraphs as plain boxes: then any box with a good line of its own counts. */
if(held(best)<400){text=words1([...document.querySelectorAll('p,div,section,li,span')].filter(e=>[...e.childNodes].reduce((n,c)=>c.nodeType===3?n+c.data.trim().length:n,0)>=60&&!e.parentElement.closest('p')));best=document.body;if(held(best)<300)return 'none'}
const all=held(best)||1,named=[...document.querySelectorAll('[itemprop=articleBody],article,.entry-content,.post-content,[class*=article-body],[class*=articleBody],[class*=article-content],[class*=detail-content],[class*=detail_content],[class*=story-body]')].filter(e=>held(e)>=Math.max(400,all*.25));
let core=named[0]||best;for(const e of named)if(e!==core&&core.contains(e)&&held(e)>=held(core)*.7)core=e;
for(;;){const n=held(core),c=n&&[...core.children].find(c=>c.localName!=='p'&&held(c)>=n*.85);if(!c)break;core=c}
const big=e=>{const r=e.getBoundingClientRect();return r.width>=200&&r.height>=100},pictures=e=>[...e.querySelectorAll('img,video,iframe,picture,canvas')].some(big);
const body=core.cloneNode(true);const live=core.querySelectorAll('*'),copy=body.querySelectorAll('*'),out=[];
const extra=/(^|[-_\s])(shar(e|ing)|social|breadcrumbs?|follow|toolbar|tool-?bar|relat(ed|e)?|recommend(ed|ation)?s?|readmore|read-more|newsletter|subscribe|ads?|adv|promo|comments?|tags?)([-_\s]|$)/i;
live.forEach((e,i)=>{const c=copy[i],s=getComputedStyle(e);if(s.display==='none'||s.visibility==='hidden')return out.push(c);
  if(e.localName==='svg'){const r=e.getBoundingClientRect();if(r.width<160||r.height<90)out.push(c);else{c.setAttribute('width',Math.round(r.width));c.setAttribute('height',Math.round(r.height))}return}
  if(e.ownerSVGElement)return;
  if(e.localName==='img'){const r=e.getBoundingClientRect(),blank=!e.currentSrc||e.currentSrc.startsWith('data:image/gif')||e.currentSrc.startsWith('data:image/svg')||e.complete&&e.naturalWidth<3,u=blank?e.dataset.src||e.dataset.original||e.dataset.lazySrc||'':e.currentSrc;
    /* Logos, faces beside a name and counting dots are not the article's pictures. */
    if(!u||r.width>0&&(r.width<56||r.height<40)&&!e.closest('p,td,li,sup,sub'))return out.push(c);c.removeAttribute('srcset');c.src=u;c.setAttribute('data-seek','');return}
  if(/^(h[1-6]|p|a|span|b|i|em|strong|td|tr|th|tbody|li|code|pre)$/.test(e.localName))return;
  const t=tidy(e.textContent).length,l=[...e.querySelectorAll('a,button')].reduce((n,a)=>n+tidy(a.textContent).length,0);
  if(/(^|[-_\s])(vjs|jw|plyr|player)/i.test(typeof e.className==='string'?e.className:'')&&!e.querySelector('video,iframe')&&!/^(video|iframe)$/.test(e.localName)&&!held(e))return out.push(c);
  /* A box of links to other stories, in the middle of this one. */
  if(/^(div|section)$/.test(e.localName)&&l>t*.6&&t>60&&!held(e)&&e.querySelectorAll('a[href]').length>1&&!e.querySelector('table,pre')&&(!e.querySelector('li')||e.querySelector('h2,h3,h4,img')))return out.push(c);
  if(e.localName==='header'&&!held(e)&&!pictures(e))return out.push(c);
  if(extra.test((typeof e.className==='string'?e.className:'')+' '+e.id+' '+(e.getAttribute('type')||''))&&(l>t*.5||t<200)&&!(pictures(e)&&l<t*.5))out.push(c)});
body.querySelectorAll('script,style,link,noscript,form,button,input,select,textarea,nav,aside,footer,dialog,template,[role=navigation],[role=complementary],[aria-hidden=true],.mw-editsection,.navbox,.infobox,.reference,.share,.social,.newsletter').forEach(e=>{if(!e.closest('svg'))out.push(e)});out.forEach(e=>e.remove());
body.querySelectorAll('*').forEach(e=>{const drawn=e.closest('svg');for(const a of[...e.attributes])if(drawn?/^on/i.test(a.name):!['href','src','srcset','alt','title','colspan','rowspan','datetime','controls','poster','sizes','dir','lang','data-seek'].includes(a.name))e.removeAttribute(a.name);if(e.localName==='a'&&/^\s*javascript:/i.test(e.getAttribute('href')||''))e.removeAttribute('href')});
/* Boxes left with nothing in them, and lines broken more than once, are only gaps. */
const media='img,video,audio,iframe,svg,canvas,picture,hr,math,object,embed';
[...body.querySelectorAll('*')].reverse().forEach(e=>{if(e.closest('svg')||e.matches(media+',br,source,track,td,th,tr,tbody,thead,col,colgroup')||tidy(e.textContent)||e.querySelector(media))return;e.remove()});
body.querySelectorAll('br').forEach(b=>{const near=(n,d)=>{while(n&&(n.nodeType===8||n.nodeType===3&&!n.data.trim()))n=n[d];return n},a=near(b.previousSibling,'previousSibling');if(!a||a.localName==='br'||/^(p|div|figure|ul|ol|table|h[1-6]|section)$/.test(a.localName||''))b.remove();else if(!near(b.nextSibling,'nextSibling'))b.remove()});
body.querySelectorAll('img[data-seek]').forEach(i=>{i.removeAttribute('data-seek');i.onerror=()=>{let e=i;while(e.parentElement&&e.parentElement!==body&&!tidy(e.parentElement.textContent)&&e.parentElement.querySelectorAll(media).length<2)e=e.parentElement;e.remove()}});
/* The line under the headline and the picture at the top often stand outside the article itself. */
{const h=document.querySelector('h1'),between=e=>h&&!h.contains(e)&&h.compareDocumentPosition(e)&4&&!core.contains(e)&&!e.contains(core)&&core.compareDocumentPosition(e)&2&&e.offsetHeight;
if(h&&!core.contains(h)){const pic=pictures(core)&&big([...core.querySelectorAll('img,video,iframe')].find(big))&&core.querySelector('img,video,iframe').getBoundingClientRect().top-core.getBoundingClientRect().top<500?null:[...document.querySelectorAll('img')].find(i=>between(i)&&i.getBoundingClientRect().width>=400&&i.currentSrc&&!i.closest('a[href]'));if(pic){const i=el('img');i.src=pic.currentSrc;i.alt=pic.alt;i.onerror=()=>i.remove();body.prepend(i)}
const said=[...document.querySelectorAll('h2,p,[class*=sapo i],[class*=standfirst i],[class*=subtitle i],[class*=summary i]')].find(e=>{const n=tidy(e.textContent).length;return between(e)&&n>=40&&n<=700&&!e.querySelector('p,h2,ul,a')&&!e.closest('nav,header nav,aside,footer,form,a')});if(said&&!body.textContent.includes(tidy(said.textContent).slice(0,60)))body.prepend(el('p','lead',tidy(words(said))))}}
if(tidy(body.textContent).length<200&&!body.querySelector(media))return 'none';
const title=(document.querySelector('meta[property="og:title"]')?.content||document.querySelector('h1')?.textContent||document.title).trim();body.querySelectorAll('h1').forEach(h=>h.remove());
const mins=Math.max(1,Math.round(body.textContent.trim().split(/\s+/).length/230));w.append(el('h1','t',title),el('p','f',location.hostname.replace(/^www\./,'')+' · '+T.mins.replace('{0}',mins)),body)}
const box=document.createElement('div');box.id='seek-reader';box.style.cssText='all:initial;position:fixed;inset:0;z-index:2147483646;display:block';const root=box.attachShadow({mode:'open'});const sheet=new CSSStyleSheet();
const tones={light:['#fff','#1a1a1a','#767676','#555','#e8e8e8','#f5f5f5'],sepia:['#f7f0e1','#3b2f20','#85745b','#665640','#e5d9c0','#eee4cf'],dark:['#1c1c1c','#e0e0e0','#949494','#a8a8a8','#333','#2a2a2a']};
sheet.replaceSync(`#s{position:absolute;inset:0;overflow:auto;background:var(--g);outline:0}#w{max-width:38em;margin:0 auto;padding:64px 24px 160px;font:400 var(--z)/1.72 Cambria,Georgia,"Times New Roman",serif;color:var(--i);overflow-wrap:break-word}
h1.t{font:600 30px/1.24 "Segoe UI",sans-serif;margin:0 0 8px;letter-spacing:-.01em}.f{font:400 13px/1.4 "Segoe UI",sans-serif;color:var(--q);margin:0 0 40px;}
p{margin:0 0 1.35em}img,video,iframe{max-width:100%;height:auto;border-radius:6px;margin:1.6em 0;display:block}p img,td img,li img{display:inline;margin:0;vertical-align:middle}figure img,figure video,figure iframe{margin:0}table:has(img) td{border:0;padding:0}.lead{font-weight:600}img{filter:var(--dim)}iframe{width:100%;aspect-ratio:16/9;border:0}svg{max-width:100%}figure{margin:1.8em 0}figcaption{font:400 13px/1.5 "Segoe UI",sans-serif;color:var(--q);margin-top:.6em}
a{color:var(--i);text-underline-offset:3px}h2,h3{font:600 20px/1.3 "Segoe UI",sans-serif;margin:2em 0 .6em}h4,h5,h6{font:600 16px/1.4 "Segoe UI",sans-serif;margin:1.8em 0 .5em}pre,code,kbd{font-family:Consolas,monospace;font-size:14px}pre{background:var(--c);padding:14px;border-radius:8px;overflow:auto}:not(pre)>code{background:var(--c);padding:.1em .35em;border-radius:4px}
blockquote{margin:1.6em 0;padding-left:1.2em;border-left:2px solid var(--r);color:var(--a)}ul,ol{margin:0 0 1.35em;padding-left:1.4em}li{margin:.3em 0}hr{border:0;border-top:1px solid var(--r);margin:2.4em 0}table{border-collapse:collapse;font:400 15px/1.5 "Segoe UI",sans-serif;display:block;overflow-x:auto;margin:1.6em 0}th,td{border-bottom:1px solid var(--r);padding:8px 12px 8px 0;text-align:left;vertical-align:top}
#w.front{max-width:820px;font:400 var(--z)/1.5 "Segoe UI",sans-serif}.front h1.t{font-size:32px;margin-bottom:4px}.front .f{margin-bottom:18px}.front .f::first-letter{text-transform:uppercase}
.card{display:flex;gap:24px;align-items:flex-start;padding:20px 0;border-top:1px solid var(--r);color:var(--i);text-decoration:none;outline-offset:4px}.card .say{flex:1;min-width:0}.card h2{font:600 calc(var(--z) + 1px)/1.35 "Segoe UI",sans-serif;margin:0}.card:hover h2{text-decoration:underline;text-decoration-thickness:1px}
.card p{font-size:calc(var(--z) - 3px);line-height:1.5;color:var(--a);margin:6px 0 0;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden}.card .meta{font-size:13px;color:var(--q);margin-top:8px}.card img{width:168px;height:105px;object-fit:cover;margin:0;flex:none;border-radius:8px;background:var(--c)}
.card.first{flex-direction:column-reverse;align-items:stretch;gap:16px;border-top:0;padding-top:6px}.card.first img{width:100%;height:auto;aspect-ratio:16/8}.card.first h2{font-size:calc(var(--z) + 8px);line-height:1.28}
@media(max-width:620px){.card{gap:14px}.card img{width:104px;height:78px}.card:not(.first) p{display:none}}
#bar{position:absolute;top:12px;right:24px;display:flex;gap:2px;padding:4px;border-radius:10px;background:var(--g);border:1px solid var(--r);font:400 13px/1 "Segoe UI",sans-serif;box-shadow:0 2px 10px #0002}
#bar button{all:unset;box-sizing:border-box;min-width:30px;height:28px;border-radius:7px;display:grid;place-items:center;color:var(--i);cursor:default}#bar button:hover{background:var(--c)}#bar button:focus-visible{outline:2px solid var(--q)}#bar i{width:14px;height:14px;border-radius:50%;border:1px solid var(--q)}#bar button.on i{box-shadow:0 0 0 2px var(--g),0 0 0 3.5px var(--i)}#bar hr{width:1px;height:16px;border:0;margin:6px 4px;background:var(--r)}@media print{#bar{display:none}}`);
const dress=()=>{const tone=tones[P.tone]?P.tone:P.dark?'dark':'light',c=tones[tone];['g','i','q','a','r','c'].forEach((n,i)=>box.style.setProperty('--'+n,c[i]));box.style.setProperty('--z',P.size+'px');box.style.setProperty('--dim',tone==='dark'?'brightness(.92)':'none');box.style.colorScheme=tone==='dark'?'dark':'light';bar.querySelectorAll('[data-tone]').forEach(b=>{b.classList.toggle('on',b.dataset.tone===tone);b.setAttribute('aria-pressed',b.dataset.tone===tone)})};
const bar=el('div');bar.id='bar';const key=(label,show,run)=>{const b=el('button','',show);b.title=label;b.setAttribute('aria-label',label);b.onclick=run;bar.append(b);return b},step=n=>()=>{P.size=Math.max(14,Math.min(28,P.size+n));dress();tell({size:P.size})};
key(T.smaller,'A−',step(-1));key(T.larger,'A+',step(1));bar.append(el('hr'));for(const t in tones){const i=el('i');i.style.background=tones[t][0];key(T[t],i,()=>{P.tone=t;dress();tell({tone:t})}).dataset.tone=t}bar.append(el('hr'));
box.close=()=>{removeEventListener('keydown',esc,true);box.remove();document.documentElement.style.overflow=window.__seekWas||''};const leave=()=>{box.close();tell({off:true})},esc=e=>{if(e.key==='Escape'&&!e.defaultPrevented){e.preventDefault();e.stopImmediatePropagation();leave()}};key(T.close,'✕',leave);
root.adoptedStyleSheets=[sheet];const s=el('div','',w);s.id='s';s.tabIndex=-1;root.append(s,bar);dress();
window.__seekWas=document.documentElement.style.overflow;document.documentElement.style.overflow='hidden';document.documentElement.append(box);addEventListener('keydown',esc,true);s.focus();
root.addEventListener('click',e=>{const a=e.target.closest&&e.target.closest('a[href^="#"]');if(a){e.preventDefault();try{root.getElementById(decodeURIComponent(a.getAttribute('href').slice(1)))?.scrollIntoView()}catch{}}});return kind})()
