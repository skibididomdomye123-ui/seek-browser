/* YouTube sends its ads inside the answer that describes the video, from its own address, so no list of hosts can stop them.
   Here they are taken out of that answer before the player reads it. Runs in YouTube's pages alone, and not where blocking is off. */
(()=>{
  if(!/(^|\.)youtube(-nocookie)?\.com$/.test(location.hostname))return;
  const ads=['adPlacements','playerAds','adSlots','adBreakHeartbeatParams'];
  const clean=(o,deep=0)=>{
    if(!o||typeof o!=='object'||deep>2)return o;
    if(Array.isArray(o)){if(o.length<20)for(const x of o)clean(x,deep+1);return o}
    for(const k of ads)if(o[k]&&typeof o[k]==='object')delete o[k];
    if(o.playerResponse)clean(o.playerResponse,deep+1);
    /* Shorts: an ad is one more in the row of them. */
    if(Array.isArray(o.entries))o.entries=o.entries.filter(e=>!e?.command?.reelWatchEndpoint?.adClientParams?.isAd);
    return o};
  const wrap=(on,name,then)=>{on[name]=new Proxy(on[name],{apply:(f,self,args)=>then(Reflect.apply(f,self,args))})};
  wrap(JSON,'parse',v=>{try{return clean(v)}catch{return v}});
  wrap(Response.prototype,'json',p=>p.then(v=>{try{return clean(v)}catch{return v}}));
  let first;try{Object.defineProperty(window,'ytInitialPlayerResponse',{configurable:true,enumerable:true,get:()=>first,set:v=>{first=clean(v)}})}catch{}
  /* One that came all the same is taken to its end. Only where the player says an ad is on and what plays isn't the video itself. */
  const pass=e=>{const v=e.target,p=v?.closest?.('.html5-video-player.ad-showing');if(!p)return;
    const whole=+p.getPlayerResponse?.()?.videoDetails?.lengthSeconds||0;
    if(whole&&isFinite(v.duration)&&v.duration<400&&Math.abs(v.duration-whole)>2&&v.currentTime<v.duration-.2)v.currentTime=v.duration;
    p.querySelector('.ytp-skip-ad-button,.ytp-ad-skip-button,.ytp-ad-skip-button-modern')?.click()};
  for(const n of['loadedmetadata','playing','timeupdate'])document.addEventListener(n,pass,true);
  /* And the ones around it. */
  const s=new CSSStyleSheet();s.replaceSync('ytd-ad-slot-renderer,ytd-rich-item-renderer:has(>#content>ytd-ad-slot-renderer),#masthead-ad,#player-ads,ytd-display-ad-renderer,ytd-in-feed-ad-layout-renderer,ytd-promoted-video-renderer,ytd-promoted-sparkles-web-renderer,ytd-action-companion-ad-renderer,ytd-companion-slot-renderer,ytd-engagement-panel-section-list-renderer[target-id="engagement-panel-ads"],ad-slot-renderer,ytm-promoted-video-renderer,.ytp-ad-overlay-container,.ytp-ad-image-overlay{display:none!important}');
  const put=()=>{try{if(!document.adoptedStyleSheets.includes(s))document.adoptedStyleSheets=[...document.adoptedStyleSheets,s]}catch{}};put();document.addEventListener('DOMContentLoaded',put);addEventListener('load',put);
})();
