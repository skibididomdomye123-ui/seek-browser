(()=>{const sites=__SITES__,paused=__PAUSED__,host=location.hostname.replace(/^www\./,'');const css=(paused.includes(host)?'':__ALL__)+(Object.hasOwn(sites,host)?sites[host]:'');
let s=window.__seekWorn;if(!s&&!css)return;
const put=()=>{try{if(!document.adoptedStyleSheets.includes(s))document.adoptedStyleSheets=[...document.adoptedStyleSheets,s]}catch(e){}};
if(s){s.replaceSync(css);put();return}
s=new CSSStyleSheet();s.replaceSync(css);Object.defineProperty(window,'__seekWorn',{value:s});put();document.addEventListener('DOMContentLoaded',put);addEventListener('load',put);
/* A page that sets its own sheets anew would drop this one. */
try{const d=Object.getOwnPropertyDescriptor(Document.prototype,'adoptedStyleSheets');Object.defineProperty(document,'adoptedStyleSheets',{configurable:true,enumerable:true,get(){return d.get.call(document)},set(v){const a=[...v];d.set.call(document,a.includes(s)?a:[...a,s])}})}catch(e){}})()
