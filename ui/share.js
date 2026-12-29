'use strict';
(() => {
 const trigger=$('share'), picker=$('share-picker'), list=$('share-list');
 const search=$('share-filter'), start=$('share-start'), refresh=$('share-refresh');
 const screens=$('screens'), windows=$('windows'), info=$('share-info');
 let visible=false, saving=false, epoch=0, kind='screen', sources=[], selected=null, motion;
 const previews=new Map();
 // A card has at most one pending frame. Removing the card invalidates late replies.
 const viewport=new IntersectionObserver(entries=>{
  for(const {target,isIntersecting,intersectionRatio} of entries){
   if(!list.contains(target))continue;
   if(isIntersecting&&intersectionRatio>0 && !document.hidden)watch(target);
   else unwatch(target);
  }
 },{root:list,threshold:[0,.01]});
 function unwatch(card,keepFrame=false){
  const job=previews.get(card);
  if(!job)return;
  clearTimeout(job.timer);
  previews.delete(card);
  if(keepFrame)return;
  card.classList.remove('has-frame','unavailable');
  card.querySelector('.preview img').removeAttribute('src');
  card.querySelector('.preview-status').textContent='Önizleme hazırlanıyor';
 }
 function pause(keepFrame=false){
  viewport.disconnect();
  for(const card of previews.keys())unwatch(card,keepFrame);
  if(visible)post('sharePause');
 }
 function observe(){
  if(visible&&!document.hidden&&!saving)
   list.querySelectorAll('.source-row').forEach(card=>viewport.observe(card));
 }
 async function loadIcon(card){
  const slot=card.querySelector('.app-icon');
  if(!slot||slot.querySelector('img'))return;
  const item=sources.find(s=>s.id===card.dataset.source);
  if(!item)return;
  // Cache per source until the list is refreshed or dismissed.
  item.icon??=request('shareIcon',{selection:item.id}).catch(()=>null);
  const url=await item.icon;
  if(!url?.startsWith('data:image/png;base64,')||!list.contains(card))return;
  const image=new Image();
  image.alt='';image.draggable=false;
  image.onload=()=>{if(list.contains(card))slot.replaceChildren(image);};
  image.src=url;
 }
 function watch(card){
  if(!visible||saving||previews.has(card))return;
  loadIcon(card);
  const job={};
  previews.set(card,job);
  const picture=card.querySelector('.preview img'),status=card.querySelector('.preview-status');
  const active=()=>visible&&!saving&&previews.get(card)===job;
  async function next(){
   if(!active())return;
   const now=performance.now();
   let frame;
   try{frame=await request('sharePreview',{selection:card.dataset.source});}catch{}
   if(!active())return;
   if(frame?.image){
    picture.src=frame.image;
    card.classList.remove('unavailable');
    card.classList.add('has-frame');
   }else{
    picture.removeAttribute('src');
    card.classList.remove('has-frame');
    card.classList.add('unavailable');
    status.textContent=frame?.reason||'Önizleme bekleniyor';
   }
   const delay=frame?.image?(kind==='screen'?420:620):1700;
   job.timer=setTimeout(next,Math.max(100,delay-(performance.now()-now)));
  }
  next();
 }
 document.addEventListener('visibilitychange',()=>{
  if(document.hidden)pause();else observe();
 });
 const reduced=()=>document.body.classList.contains('reduce') || matchMedia('(prefers-reduced-motion: reduce)').matches;
 const fold=s=>s.toLocaleLowerCase('tr').normalize('NFKD').replace(/[\u0300-\u036f]/g,'').replace(/ı/g,'i');
 refresh.innerHTML=icon('refresh');
 $('share-close').innerHTML=icon('close');

 function position(){
  if(!visible)return;
  const rect=trigger.getBoundingClientRect();
  const x=rect.left+rect.width/2;
  const left=Math.max(12,Math.min(x-picker.offsetWidth/2,innerWidth-picker.offsetWidth-12));
  picker.style.left=left+'px';
  picker.style.bottom=(innerHeight-rect.top+12)+'px';
  picker.style.maxHeight=Math.max(0,rect.top-24)+'px';
  picker.style.setProperty('--anchor',(x-left)+'px');
 }
 function animate(open){
  motion?.cancel();
  const small={opacity:0,transform:'translateY(14px) scale(.92)'};
  const full={opacity:1,transform:'translateY(0) scale(1)'};
  if(!reduced()){
   motion=picker.animate(open?[small,full]:[full,small],{
    duration:open?275:145, easing:open?'cubic-bezier(.2,.84,.22,1.08)':'ease-in'
   });
   if(!open)motion.onfinish=finishClose;
  }else if(!open)finishClose();
 }
 function finishClose(){
  if(visible)return;
  picker.hidePopover();
  list.replaceChildren();
  sources=[];selected=null;search.value='';
 }
 function hint(error){
  info.classList.toggle('problem',!!error);
  let message='Komut verdiğinde seçtiğin görüntü model sağlayıcına gönderilir.';
  if(prefs.provider==='Gemini')message='Gemini Live açıkken Google’a yaklaşık saniyede bir kare gönderilir.';
  if(prefs.provider==='local')message='Yerel komutlarda görüntü cihazında kalır.';
  info.querySelector('span').textContent=error||message;
 }
 function select(item,row){
  selected=item;
  if(item)hint();
  list.querySelector('[aria-pressed="true"]')?.setAttribute('aria-pressed','false');
  row?.setAttribute('aria-pressed','true');
  start.disabled=!item;
 }
 function sourceRow(item){
  const row=button('',()=>select(item,row),'source-row');
  row.setAttribute('aria-pressed','false');
  const screen=item.kind==='screen';
  row.dataset.source=item.id;
  const preview=node('span','','preview'+(screen?' monitor':''));
  const picture=new Image();
  picture.alt='';picture.draggable=false;
  const status=node('span','Önizleme hazırlanıyor','preview-status');
  const live=node('span','Canlı','preview-live');
  live.setAttribute('aria-hidden','true');
  preview.append(picture,status,live);
  const foot=node('span','','source-foot');
  const art=node('i','','source-art '+(screen?'screen-icon':'app-icon'));
  art.setAttribute('aria-hidden','true');
  art.innerHTML=icon(screen?'screen':'windows');
  const label=node('span','','source-label');
  const title=node('span',item.title,'source-name');
  title.dir='auto';
  const detail=node('span',item.detail,'source-detail');
  label.append(title,detail);
  if(item.primary)detail.append(node('span','Ana ekran','primary-tag'));
  const mark=node('i','','share-mark');
  mark.innerHTML=icon('check');
  row.title=item.title+' · '+item.detail;
  foot.append(art,label,mark);
  row.append(preview,foot);
  return row;
 }
 function placeholder(text){
  const message=node('div',text,'source-empty');
  message.setAttribute('role','status');
  list.replaceChildren(message);
 }
 function render(){
  pause();
  select(null);
  list.scrollTop=0;
  const term=kind==='window'?fold(search.value.trim()):'';
  const items=sources.filter(s=>s.kind===kind && (!term||fold(s.title+' '+s.detail).includes(term)));
  list.classList.toggle('single-screen',items.length===1&&kind==='screen');
  list.replaceChildren(...items.map(sourceRow));
  if(!items.length)placeholder(term?'Eşleşen pencere yok.':kind==='screen'?'Bağlı ekran bulunamadı.':'Paylaşılabilir pencere bulunamadı.');
  observe();
 }
 function tab(next){
  const isWindow=next==='window';
  kind=next;
  picker.classList.toggle('window-tab',isWindow);
  screens.setAttribute('aria-pressed',String(!isWindow));
  windows.setAttribute('aria-pressed',String(isWindow));
  search.parentElement.hidden=!isWindow;
  if(isWindow)search.focus({preventScroll:true});
 }
 async function load(){
  const serial=++epoch;
  pause();
  select(null);sources=[];hint();
  placeholder('Kaynaklar aranıyor…');
  list.setAttribute('aria-busy','true');
  refresh.disabled=screens.disabled=windows.disabled=search.disabled=true;
  try{
   const items=await request('shareList');
   if(serial!==epoch)return;
   sources=items;
   render();
  }catch(e){
   if(serial!==epoch)return;
   placeholder('Listeyi yenileyerek tekrar dene.');
   hint(e.message);
  }finally{
   if(serial===epoch){
    list.setAttribute('aria-busy','false');
    refresh.disabled=screens.disabled=windows.disabled=search.disabled=false;
   }
  }
 }
 function open(initial='screen'){
  if(demo)stopDemo();
  $('demo').hidden=true;
  visible=true;
  trigger.setAttribute('aria-expanded','true');
  picker.inert=false;
  search.value='';
  tab(initial);
  list.classList.toggle('single-screen',initial==='screen');
  picker.showPopover();
  position();animate(true);
  $('share-close').focus({preventScroll:true});
  load();
 }
 function close(accepted=false,restore=true){
  if(!visible||saving)return;
  pause(true);
  ++epoch;visible=false;
  if(!accepted)post('shareCancel');
  trigger.setAttribute('aria-expanded','false');
  if(restore)trigger.focus({preventScroll:true});
  picker.inert=true;
  animate(false);
 }
 trigger.addEventListener('pickwindow',()=>{if(!visible&&!share&&!mic&&!busy)open('window');});
 trigger.onclick=()=>{
  if(visible)close();
  else if(share)post('shareStop');
  else open();
 };
 for(const [button,next] of [[screens,'screen'],[windows,'window']]){
  button.onclick=()=>{
   if(next!==kind){
    const from=picker.offsetHeight;
    tab(next);render();
    const to=picker.offsetHeight;
    if(!reduced()&&from!==to){
     const timing={duration:240,easing:'cubic-bezier(.18,.8,.22,1)'};
     picker.animate([{height:from+'px'},{height:to+'px'}],timing);
     list.animate([{opacity:.1,transform:'translateY(5px)'},{opacity:1,transform:'none'}],timing);
    }
   }
   else if(kind==='window')search.focus();
  };
 }
 search.oninput=render;
 refresh.onclick=()=>{
  if(!reduced())refresh.firstChild.animate([{transform:'rotate(0)'},{transform:'rotate(360deg)'}],{duration:440,easing:'ease-out'});
  load();
 };
 start.onclick=async()=>{
  if(saving||!selected)return;
  saving=picker.inert=start.disabled=true;
  pause(true);
  try{
   await request('shareSelect',{selection:selected.id});
   saving=false;
   close(true);
  }catch(e){
   saving=picker.inert=false;
   select(null);hint(e.message);refresh.focus();observe();
  }
 };
 $('share-close').onclick=$('share-cancel').onclick=()=>close();
 window.addEventListener('resize',position);
 new ResizeObserver(position).observe(trigger);
 window.addEventListener('pointerdown',e=>{
  if(visible&&!picker.contains(e.target)&&!trigger.contains(e.target))close(false,false);
 },true);
 window.addEventListener('keydown',e=>{
  if(!visible)return;
  if(e.key==='Tab'){
   const buttons=[...picker.querySelectorAll('button:enabled,input:enabled')].filter(b=>b.offsetWidth);
   const first=buttons[0],last=buttons[buttons.length-1];
   if((e.shiftKey&&document.activeElement===first)||(!e.shiftKey&&document.activeElement===last)){
    e.preventDefault();(e.shiftKey?last:first)?.focus();
   }
  }
  if(e.key.startsWith('Arrow')){
   const row=e.target.closest('.source-row');
   if(!row&&(e.target!==search||e.key!=='ArrowDown'))return;
   e.preventDefault();
   const cards=[...list.querySelectorAll('button')],index=cards.indexOf(row);
   const offset={ArrowDown:2,ArrowUp:-2,ArrowRight:1,ArrowLeft:-1}[e.key];
   const next=!row?cards[0]:cards[index+offset];
   (next||(e.key==='ArrowUp'&&kind==='window'?search:row)||search).focus();
  }
 },true);
 native?.addEventListener('message',e=>{
  const m=e.data;
  if(visible&&(m.type==='mini'||m.type==='shutdown'||m.type==='stopped'||m.type==='micPrompt'||
    m.type==='state'&&m.state==='confirmation'))close(false,false);
 });
 new MutationObserver(()=>{if($('home').hidden)close(false,false);})
  .observe($('home'),{attributes:true,attributeFilter:['hidden']});
})();
