/* seek://setup: what is worth choosing before the first page. Every choice is made as it is pressed, so leaving half way loses nothing. */
const Setup=(()=>{
  const box=$('setup');let was='',at=-1;
  const set=(key,value)=>say({a:'set',key,value}),to=step=>say({a:'setup',step}),line=(t,c)=>el('p',c||'sub',T(t));
  /* One of several. The arrows move along them, as in any group of the kind. */
  const pick=(name,cls,all,now,run)=>{const g=el('div','pick '+cls);g.setAttribute('role','radiogroup');g.setAttribute('aria-label',T(name));
    const any=all.some(o=>o[0]===now);
    all.forEach(([v,label,art],i)=>{const b=el('button','opt'+(v===now?' on':''),art||null,el('span','',label));b.dataset.k=name+v;b.setAttribute('role','radio');b.setAttribute('aria-checked',v===now);b.tabIndex=v===now||!any&&!i?0:-1;b.onclick=()=>{if(v!==now)run(v)};g.append(b)});
    g.onkeydown=e=>{const d={ArrowRight:1,ArrowDown:1,ArrowLeft:-1,ArrowUp:-1}[e.key];if(!d)return;e.preventDefault();const n=all.length,b=g.children[([...g.children].indexOf(document.activeElement)+d+n)%n];b.focus();b.click()};return g};
  const flip=(title,sub,on,run)=>{const b=el('button','line flip'+(on?' on':''),el('span','what',el('b','',T(title)),el('span','',T(sub))),el('i'));b.dataset.k=title;b.setAttribute('role','switch');b.setAttribute('aria-checked',on);b.onclick=()=>run(!on);return b};
  const row=(title,sub,word,run)=>{const b=word?el('button','small',T(word)):null;if(b){b.dataset.k=title;b.setAttribute('aria-label',T(word)+': '+title);b.onclick=run}return el('div','line',el('span','what',el('b','',title),sub?el('span','',sub):null),b)};
  /* A window in little, drawn as Seek would draw it. */
  const mini=(cls,side)=>el('span','mini '+cls+(side?' side':' over'),el('span','m-tabs',el('i'),el('i'),el('i')),el('span','m-page',el('i'),el('i'),el('i')));
  const steps=[
    s=>{const i=el('img','badge');i.src=s.badge;i.alt='';return[s.badge?i:null,el('h1','',T('Welcome to Seek')),line('A few choices, and you are on the web. All of them can be changed later in Settings.'),
      el('h2','',T('Language')),pick('Language','two',[['vi','Tiếng Việt'],['en','English']],s.lang,v=>set('language',v))]},
    s=>{const tone=S.dark?'dark':'light';return[el('h1','',T('Make it yours')),
      el('h2','',T('Look')),pick('Look','three',[['light',T('Light'),mini('light',s.side)],['dark',T('Dark'),mini('dark',s.side)],['system',T('System'),mini('both',s.side)]],s.look,v=>set('look',v)),
      el('h2','',T('Tabs')),pick('Tabs','two',[[true,T('On the side'),mini(tone,true)],[false,T('On top'),mini(tone,false)]],s.side,v=>set('sidebar',v))]},
    s=>[el('h1','',T('Search and privacy')),el('h2','',T('Search engine')),pick('Search engine','four',s.engines.map(e=>[e.id,e.name]),s.engine,v=>set('engine',v)),
      el('div','lines',flip('Suggestions from your search engine','Sends it what you type, except in private tabs.',s.suggest,v=>set('suggest',v)),
        flip('Block ads and trackers','Stopped before the page loads. Turn it off for one site from the shield.',s.block,v=>set('block',v)))],
    s=>[el('h1','',T(s.from.length?'Coming from another browser?':'Open links with Seek')),line(s.from.length?'Bookmarks are copied. Nothing changes in the other browser.':'Links from your other apps can open here.'),
      el('div','lines',...s.from.map(f=>row(f.name,f.got==null?null:f.got?T(f.got===1?'One bookmark brought over':'{0} bookmarks brought over',f.got):T('Nothing new to bring over'),f.got==null?'Bring over':null,()=>say({a:'setup',bring:f.name}))),
        row(T('Default browser'),T(s.ours?'Links from other apps open in Seek.':'Windows asks you to choose it in its own settings.'),s.ours?null:'Choose',()=>say({a:'do',id:'default'})))],
    s=>[el('h1','',T("You're all set")),line('Keys worth knowing. The rest are in Settings, under Keyboard.'),
      el('div','lines keys',...s.keys.map(k=>el('div','line',el('span','what',el('b','',k.name)),el('kbd','',k.keys))))]];
  return s=>{
    box.hidden=!s;if(!s){was='';at=-1;return}
    const k=JSON.stringify([s,S.dark]);if(k===was)return;was=k;
    const fresh=at!==s.step,held=!fresh&&box.contains(document.activeElement)?document.activeElement.dataset.k:null,scroll=fresh?0:box.scrollTop;at=s.step;
    const last=s.step===steps.length-1,next=el('button','solid',T(last?'Start browsing':'Continue')),prev=el('button','plain',T('Back')),skip=el('button','plain',T('Skip setup'));
    next.dataset.k='next';prev.dataset.k='prev';skip.dataset.k='skip';
    next.onclick=()=>last?say({a:'setup',done:true}):to(s.step+1);prev.onclick=()=>to(s.step-1);skip.onclick=()=>say({a:'setup',done:true});
    const bar=el('div','so-far',...steps.map((_,i)=>el('i',i<=s.step?'on':'')));bar.setAttribute('role','img');bar.setAttribute('aria-label',T('Step {0} of {1}',s.step+1,steps.length));
    box.replaceChildren(el('div','sheet',bar,el('div','body',...steps[s.step](s)),el('div','feet',s.step?prev:null,last?null:skip,el('span','gap'),next)));
    box.scrollTop=scroll;const f=held&&box.querySelector(`[data-k="${CSS.escape(held)}"]`);if(f)f.focus();else if(fresh)next.focus({preventScroll:true})}
})();
