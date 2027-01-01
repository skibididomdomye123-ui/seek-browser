(()=>{const sites=__SITES__,paused=__PAUSED__,host=location.hostname.replace(/^www\./,'');const css=(paused.includes(host)?'':__ALL__)+(Object.hasOwn(sites,host)?sites[host]:'');
let s=window.__seekWorn;if(!s&&!css)return;
const put=()=>{try{if(!document.adoptedStyleSheets.includes(s))document.adoptedStyleSheets=[...document.adoptedStyleSheets,s]}catch(e){}};
if(s){s.replaceSync(css);put();return}
s=new CSSStyleSheet();s.replaceSync(css);Object.defineProperty(window,'__seekWorn',{value:s});put();document.addEventListener('DOMContentLoaded',put);addEventListener('load',put)})()
