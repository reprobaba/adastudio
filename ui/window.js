'use strict';

let activeMotion=[],modeFrame=0,collapsing=false;
const modeDuration=700;
function quietMotion(){
 return document.body.classList.contains('reduce')||matchMedia('(prefers-reduced-motion: reduce)').matches;
}
function clearModeMotion(){
 cancelAnimationFrame(modeFrame);
 for(const animation of activeMotion)animation.cancel();
 activeMotion=[];
 document.body.classList.remove('mode-pending');
}
async function miniMode(){
 if(mini){post('window',{op:'restore'});return;}
 if(collapsing||confirmId||$('mic-permission').open)return;
 collapsing=true;
 try{
  const target=await request('miniTarget');
  if(!target||confirmId||$('mic-permission').open)return;
  if(!quietMotion()){
   const opening=activeMotion.find(a=>a.id==='mode-sphere'&&a.playState==='running');
   const elapsed=opening?Math.max(0,modeDuration-opening.currentTime):0;
   clearModeMotion();
   if(page!=='home')go('home');
   $('demo').hidden=true;
   if($('share-picker').matches(':popover-open'))$('share-cancel').click();
   $('shell').inert=true;
   playModeMotion(target,true,elapsed);
   await Promise.all(activeMotion.map(a=>a.finished));
  }
  // Keep the full viewport until the very last frame of the closing animation.
  if(!confirmId&&!$('mic-permission').open)await request('window',{op:'mini'});
 }catch(error){
  if(error.name!=='AbortError')renderState('error',error.message);
 }finally{
  if(!mini)clearModeMotion();
  $('shell').inert=false;
  collapsing=false;
 }
}
function transitionMode(m){
 clearModeMotion();
 mini=!!m.value;
 $('quick').hidden=true;
 go('home');
 renderState(state,$('utterance').textContent);
 const root=document.body;
 root.classList.toggle('mini',mini);
 const sphere=$('sphere');
 sphere.setAttribute('aria-label',mini?'Ana ekrana dön':'Etkileşimli üç boyutlu parçacık küresi');
 if(mini){
  sphere.setAttribute('role','button');sphere.tabIndex=0;
 }else{
  sphere.removeAttribute('role');sphere.removeAttribute('tabindex');
 }
 if(mini||quietMotion())return;
 // The native resize and the WebView layout can arrive in either order.
 let frames=0;
 function begin(){
  if(innerWidth<400&&frames++<18){
   root.classList.add('mode-pending');
   modeFrame=requestAnimationFrame(begin);
   return;
  }
  root.classList.remove('mode-pending');
  playModeMotion(m,false);
 }
 begin();
}
function playModeMotion(m,reverse,elapsed=0){
  // Mirror both the easing curves and the stagger about one shared timeline.
  const animate=(id,keys,duration,delay=0,easing='cubic-bezier(.19,.82,.25,1)')=>{
   const tail=modeDuration-duration-delay;
   const animation=$(id).animate(keys,{
    duration,easing,delay:reverse?tail:delay,endDelay:reverse?delay:tail,
    direction:reverse?'reverse':'normal',fill:reverse?'both':'backwards'
   });
   if(elapsed)animation.currentTime=elapsed;
   animation.id='mode-'+id;
   activeMotion.push(animation);
  };
  const w=innerWidth,h=innerHeight;
  const clamp=(value,min,max)=>Math.min(max,Math.max(min,value));
  const x=clamp(m.x??w/2,78,w-78),y=clamp(m.y??h/2,78,h-78);
  const bounds=$('sphere').getBoundingClientRect();
  const dx=x-(bounds.left+bounds.width/2),dy=y-(bounds.top+bounds.height/2);
  const ratio=clamp(59/(.405*Math.min(bounds.width,bounds.height)),.1,1);
  const inset=(radius)=>'inset('+(y-radius)+'px '+(w-x-radius)+'px '+(h-y-radius)+'px '+(x-radius)+'px round '+radius+'px)';
  const expand='cubic-bezier(.30,.06,.15,1)';
  animate('shell',[{clipPath:inset(74)},{clipPath:'inset(0 0 0 0 round 0px)'}],540,0,expand);
  animate('sphere',[
   {transform:'translate('+dx+'px,'+dy+'px) scale('+ratio+')',easing:expand},
   {transform:'translate(0,0) scale(1.035)',offset:540/modeDuration,easing:'ease-in-out'},
   {transform:'translate(0,0) scale(1)'}
  ],modeDuration,0,'linear');
  animate('halo',[{opacity:0,transform:'scale(.4)'},{opacity:1,transform:'scale(1)'}],490,120);
  animate('reflection',[{opacity:0},{opacity:.8}],320,265);
  for(const [id,from,delay] of [
   ['rail','translateX(-18px)',335],['titlebar','translateY(-11px)',340],
   ['dialogue','translateY(16px)',255],['dock','translateY(24px)',315]
  ])animate(id,[{opacity:0,transform:from},{opacity:1,transform:'none'}],360,delay);
  if(orb&&!reverse)orb.pulse=orb.clock;
}

function showMicPermission(m){
 const box=$('mic-permission');
 const allow=$('permission-allow'),deny=$('permission-deny'),remember=$('permission-save');
 box.dataset.token=m.token;
 $('permission-mode').textContent=m.mode;
 $('permission-title').textContent=m.hotword?'“Hey Ada” etkinleştirilsin mi?':'Mikrofon açılsın mı?';
 $('permission-detail').textContent=m.info;
 remember.checked=true;
 allow.textContent=m.hotword?'Etkinleştir':'Mikrofonu aç';
 let finished=false;
 function answer(ok){
  if(finished||!box.open||box.dataset.token!==m.token)return;
  finished=true;
  post('micDecision',{token:m.token,allow:ok,remember:ok&&remember.checked});
 }
 allow.onclick=()=>answer(true);
 deny.onclick=$('permission-close').onclick=()=>answer(false);
 box.oncancel=e=>{e.preventDefault();answer(false);};
 if(!box.open)box.showModal();
 deny.focus({preventScroll:true});
}
function dismissMicPermission(token){
 const box=$('mic-permission');
 if(box.dataset.token===token){
  box.close();
  delete box.dataset.token;
 }
}
