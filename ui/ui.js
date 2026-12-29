'use strict';
const $=id=>document.getElementById(id);
const glyph={computer:'M3 4h18a1 1 0 0 1 1 1v11a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1ZM12 17v4m-5 0h10M8 8l3 2.5L8 13m5 0h3',home:'M3 10v4m4-8v12m5-15v18m5-14v10m4-7v4',chat:'M4 4h16a1 1 0 0 1 1 1v12a1 1 0 0 1-1 1h-9l-5 4v-4H4a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1Z',history:'M3 10a9 9 0 1 1 1 7M2 5v6h6m4-5v6l4 2',tasks:'M9 6h12M9 12h12M9 18h12M2 6l1.5 1.5L6 4m-4 8 1.5 1.5L6 10m-4 8 1.5 1.5L6 16',memory:'M4 4h6a4 4 0 0 1 2 1 4 4 0 0 1 2-1h6v15h-6a4 4 0 0 0-2 1 4 4 0 0 0-2-1H4Zm8 1v15',settings:'M2 7h12m5 0h3M2 17h4m5 0h11M19 7a2.5 2.5 0 1 1-5 0 2.5 2.5 0 1 1 5 0Zm-8 10a2.5 2.5 0 1 1-5 0 2.5 2.5 0 1 1 5 0Z',mini:'M2 4h20v15H2Zm11 8h7v5h-7Z',minus:'M4 12h16',square:'M5 5h14v14H5Z',close:'m5 5 14 14m0-14L5 19',plus:'M12 3v18M3 12h18',mic:'M9 6a3 3 0 0 1 6 0v6a3 3 0 0 1-6 0Zm-3 6a6 6 0 0 0 12 0m-6 6v4m-4 0h8',stop:'M6 6h12v12H6Z',screen:'M3 4h18v13H3Zm5 17h8m-4-4v4',spark:'m12 2 2.2 6.8L21 11l-6.8 2.2L12 20l-2.2-6.8L3 11l6.8-2.2Z',send:'m4 12 15-8-5 16-3-6Zm7 2 8-10'};
function icon(k){return '<svg viewBox="0 0 24 24" aria-hidden="true" fill="'+(k==='stop'?'currentColor':'none')+'" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"><path d="'+glyph[k]+'"/></svg>';}
Object.assign(glyph,{
 windows:'M7 4h13a1 1 0 0 1 1 1v11M4 8h12a1 1 0 0 1 1 1v10a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V9a1 1 0 0 1 1-1Zm-1 4h14',
 search:'M17 10.5a6.5 6.5 0 1 1-13 0 6.5 6.5 0 1 1 13 0Zm-1.6 4.9L21 21',
 refresh:'M20 10a8 8 0 1 0-.6 5M20 4v6h-6',
 shield:'M12 2 4 5v6c0 5 4 9 8 11 4-2 8-6 8-11V5Zm-3.5 9.5 2.5 2.6 4.8-5',
 cast:'M3 16V5h18v11h-5M3 16h5m4-6v11m-4-7 4-4 4 4',
 check:'m5 12 4.5 4.5L19 7',
 chevron:'m6 14 6-6 6 6'
});
document.querySelectorAll('[data-icon]').forEach(e=>e.innerHTML=icon(e.dataset.icon));
const names={results:'Komutlar',home:'Ana ekran',computer:'Bilgisayar',chat:'Sohbet',history:'Geçmiş',tasks:'Görevler',memory:'Hafıza',settings:'Ayarlar',profile:'Profil'};
const modes={idle:['Hazırım','#64ffda','Sana nasıl yardımcı olabilirim?'],listening:['Dinliyorum','#64ffda','Ada, not defterini aç'],thinking:['Düşünüyorum','#a399ff','Bir an…'],speaking:['Konuşuyorum','#acfff3','Elbette, yardımcı olabilirim.'],executing:['Uyguluyorum','#42baff','Not Defteri açılıyor…'],confirmation:['Onay bekliyorum','#ffbe58','Not Defteri açılsın mı?'],success:['Tamamlandı','#64ffab','Not Defteri açıldı.'],error:['Bir sorun oluştu','#ff5263','Bağlantı kesildi. Tekrar deneyebilirsin.']};
const native=window.chrome?.webview;const post=(action,data={})=>native?.postMessage({action,...data});
let orb;try{orb=new AdaOrb($('sphere'));}catch(e){$('utterance').textContent=e.message;}
let page='home',state='idle',demo=false,serial=0,mini=false,mic=false,share='',attachment='',busy=false,confirmId='',prefs={},records=[],models=[],lastInput='',energy=[0,0,0],returnTimer,modelStatus='',pendingSpeech='',demoTimer=0;
const calls=new Map();let nonce=0;
const activity=button('Durdur',emergency,'activity');
activity.hidden=true;activity.title='Mikrofonu ve ekran paylaşımını durdur';
$('titlebar').insertBefore(activity,$('sys'));
const miniActivity=node('div','','mini-activity');miniActivity.hidden=true;document.body.append(miniActivity);
let singleWindow=false,autoControl=false;
function inputs(m){
 singleWindow=!!m.singleWindow;autoControl=!!m.automatic;
 mic=m.mic;share=m.share||'';attachment=m.file||'';prefs.wake=!!m.wake;
 if(page==='computer')syncComputer();
 if($('wake-toggle'))$('wake-toggle').checked=prefs.wake;
 activity.hidden=miniActivity.hidden=!mic&&!share;
 activity.textContent=[mic?(m.wake?'Hey Ada açık':'Mikrofon açık'):'',share?'Ekran açık':'',share&&autoControl?'Otomatik':''].filter(Boolean).join(' · ')+'  ■';
 miniActivity.textContent=(mic?'● ':'')+(share?'▣':'');
 $('share').classList.toggle('on',!!share);$('share').title=share?'Paylaşımı durdur · '+share:'Paylaşılacak ekranı veya pencereyi seç';
 $('share').setAttribute('aria-label',share?'Paylaşımı durdur · '+share:'Ekran paylaşımı');
 $('share').querySelector('span').textContent=share?'Paylaşılıyor · '+share:'Ekran paylaşımı kapalı';
 $('attach').title=attachment?attachment+' · Çıkar':'Metin dosyası ekle';
 $('attach').style.color=attachment?'var(--mint)':'';
 $('attach').innerHTML=icon(attachment?'close':'plus');
 $('entry').placeholder=attachment?attachment+' hakkında sor...':'Bir komut yaz...';
 renderState(state,$('utterance').textContent);
}
function request(action,data={}){return new Promise((resolve,reject)=>{const id=String(++nonce);const timer=action==='wake'?null:setTimeout(()=>{calls.delete(id);reject(Error('İstek zamanında tamamlanmadı.'));},95000);calls.set(id,{resolve,reject,timer});post(action,{...data,id});});}
function button(label,fn,cls=''){const e=document.createElement('button');e.type='button';e.textContent=label;e.className=cls;e.onclick=fn;return e;}
function node(tag,text,cls=''){const e=document.createElement(tag);e.textContent=text;e.className=cls;return e;}
for(const key of ['home','computer','chat','history','tasks','memory','settings']){const b=button('',()=>go(key),'navbtn');b.dataset.page=key;b.setAttribute('aria-label',names[key]);b.innerHTML=icon(key);$('nav-items').append(b);}
document.querySelector('.brand').onclick=()=>go('home');document.querySelector('.avatar').onclick=()=>go('profile');
function renderState(s,text){
 if(!modes[s])return;
 if(s!=='confirmation')$('target-shot')?.remove();
 state=s;orb?.state(s);document.documentElement.style.setProperty('--tone',modes[s][1]);
 $('state-label').textContent=(demo?'Demo · ':'')+modes[s][0];$('utterance').textContent=text||modes[s][2];
 $('utterance').classList.toggle('long',$('utterance').textContent.length>58);
 $('decisions').hidden=s!=='confirmation';$('retry').hidden=s!=='error';
 $('mini-caption').textContent=$('utterance').textContent;$('mini-caption').hidden=!mini||s==='idle';
 const active=mic||busy||demo;$('mic').innerHTML=icon(active?'stop':'mic');
 $('mic').title=$('mic').ariaLabel=active?'Durdur':'Dinlemeyi başlat';
 $('mic').style.background=active?'var(--tone)':'var(--mint)';
}
function stopDemo(reset=true){clearTimeout(demoTimer);serial++;demo=false;$('demo').hidden=true;if(reset)renderState('idle');}
function showDemo(s){
 if(mic||busy||confirmId)return;
 clearTimeout(returnTimer);demo=true;renderState(s);
 [...$('demo-modes').children].forEach(b=>b.classList.toggle('selected',b.dataset.mode===s));
}
const order=['idle','listening','thinking','confirmation','executing','success','speaking','error'];
for(const key of order){const b=button(modes[key][0],()=>{serial++;clearTimeout(demoTimer);showDemo(key);});b.dataset.mode=key;const dot=node('i','');dot.style.background=modes[key][1];b.prepend(dot);$('demo-modes').append(b);}
$('demo-open').onclick=()=>{if(!busy&&!mic&&!confirmId)$('demo').hidden=!$('demo').hidden;};
$('demo-close').onclick=()=>stopDemo();$('sequence').onclick=()=>{let s=++serial;let i=0;$('demo').hidden=true;function step(){if(s!==serial)return;if(i===order.length){stopDemo();return;}const mode=order[i++];showDemo(mode);
 if(mode==='listening'){
  const line=modes.listening[2];let j=0;
  function write(){if(s!==serial||!demo||state!==mode)return;$('utterance').textContent=line.slice(0,++j);if(j<line.length)setTimeout(write,70);}
  write();
 }
 demoTimer=setTimeout(step,mode==='listening'?2850:2000);}step();};
function decision(allow){if(demo){clearTimeout(demoTimer);serial++;showDemo(allow?'success':'idle');return;}if(confirmId){post('decision',{token:confirmId,allow});confirmId='';$('decisions').hidden=true;}}
$('allow').onclick=()=>decision(true);$('deny').onclick=()=>decision(false);
function emergency(){stopDemo(false);post('stop');confirmId='';busy=false;renderState('idle','Durduruldu.');}
function microphone(){if(demo||mic||busy){emergency();return;}post('microphone');}
$('mic').onclick=microphone;
$('attach').onclick=()=>post(attachment?'detach':'attach');
function command(text){let value=text.trim();if(!value)return;if(demo)stopDemo();if(confirmId||busy&&!mic)return;lastInput=value;$('entry').value='';$('send').hidden=true;go('home');post('command',{text:value});}
$('composer').onsubmit=e=>{e.preventDefault();command($('entry').value);};$('entry').oninput=()=>$('send').hidden=!$('entry').value.trim();
$('retry').onclick=()=>{if(demo)showDemo('listening');else if(lastInput)command(lastInput);else post('microphone');};
function go(next){if(!(next in names))return;if(next!=='results')resultView=null;page=next;$('home').hidden=next!=='home';$('panel').hidden=next==='home';$('demo').hidden=true;
 document.querySelectorAll('.navbtn').forEach(b=>b.classList.toggle('active',b.dataset.page===next));
 if(next!=='home')panel();}
function field(parent,label,el){let l=node('label',label);l.append(el);parent.append(l);return el;}
function check(parent,label,value,change){let el=document.createElement('input');el.type='checkbox';el.checked=!!value;let l=node('label','','check');l.append(el,document.createTextNode(label));el.onchange=()=>change(el.checked);parent.append(l);return el;}
function input(value='',placeholder=''){let e=document.createElement('input');e.value=value;e.placeholder=placeholder;return e;}
function select(values,value){let e=document.createElement('select');for(const [v,n] of values){let op=node('option',n);op.value=v;e.append(op);}e.value=value;return e;}
function setpref(k,v){prefs[k]=v;post('pref',{name:k,value:String(v)});reflect();}
function reflect(){if(orb)orb.reduced=!!prefs.reduce;document.body.classList.toggle('reduce',!!prefs.reduce);$('model-name').textContent=prefs.provider==='local'||!prefs.provider?'Yerel komutlar':(prefs.model||prefs.provider);document.querySelector('.avatar').textContent=(prefs.profile||'A').slice(0,1).toLocaleUpperCase('tr');}
function panel(){
 let body=$('panel-body');body.replaceChildren();$('panel-title').textContent=names[page];
 if(page==='results'){resultsPanel(body);return;}
 if(page==='computer'){controlPanel(body);return;}
 if(page==='settings'){
  let pr=field(body,'Sağlayıcı',select(['local','OpenAI','Gemini','Claude','OpenRouter','Ollama','LM Studio'].map(k=>[k,k==='local'?'Yerel komutlar':k]),prefs.provider||'local'));
  let model=field(body,'Model',input(prefs.model||'','Model seç veya adını yaz'));model.setAttribute('list','available-models');let dl=document.createElement('datalist');dl.id='available-models';body.append(dl);
  let key=field(body,'API anahtarı',input('','Kayıtlı anahtarı kullan'));key.type='password';key.autocomplete='off';
  let status=node('p',modelStatus),row=node('div','','row');body.append(row,status);
  const google=button('Gemini anahtarı al ↗',()=>post('getkey'));
  body.append(google);
  function formState(){let none=pr.value==='local',local=none||pr.value==='Ollama'||pr.value==='LM Studio';model.parentNode.hidden=none;key.parentNode.hidden=local;find.hidden=none;google.hidden=pr.value!=='Gemini';row.lastElementChild.hidden=local;}
  const find=button('Modelleri bul',async()=>{const provider=pr.value;find.disabled=true;try{let list=await request('models',{provider,key:key.value});if(provider!==pr.value)return;models=list;dl.replaceChildren(...list.map(v=>{let o=document.createElement('option');o.value=v;return o;}));if(!model.value)model.value=list[0]||'';status.textContent=list.length+' model bulundu. Model alanından seçebilirsin.';}catch(e){status.textContent=e.message;}finally{find.disabled=false;}});
  pr.onchange=()=>{model.value='';key.value='';dl.replaceChildren();status.textContent='';formState();};
  row.append(find,button('Bağlantıyı sına',async()=>{if(pr.value==='local'){status.textContent='Yerel komutlar hazır.';return;}
   try{const list=await request('models',{provider:pr.value,key:key.value});status.textContent=list.includes(model.value.trim())?'Model katalogda bulundu.':'Bağlantı kuruldu. Seçtiğin model katalogda bulunamadı.';}catch(e){status.textContent=e.message;}}),button('Bağlantıyı kaydet',async()=>{try{let data=await request('saveProvider',{provider:pr.value,model:model.value,key:key.value});Object.assign(prefs,data);if($('context-permission'))$('context-permission').checked=false;model.value=data.model||'';key.value='';status.textContent=modelStatus='Seçim kaydedildi.';reflect();}catch(e){status.textContent=e.message;}},'primary'),button('Anahtarı unut',async()=>{try{await request('forget',{provider:pr.value});key.value='';status.textContent='Anahtar kaldırıldı.';}catch(e){status.textContent=e.message;}}));formState();
  body.append(node('h2','Görünüm ve ses'));check(body,'Hareketi azalt',prefs.reduce,v=>setpref('reduce',v));check(body,'Mini modda her zaman üstte kal',prefs.pin,v=>setpref('pin',v));check(body,'Yanıtları seslendir',prefs.tts,v=>setpref('tts',v));
  const wakeToggle=check(body,'“Hey Ada” ile uyandır',prefs.wake,async v=>{
   wakeToggle.disabled=true;
   try{prefs.wake=!!(await request('wake',{enabled:v}));}
   catch(e){prefs.wake=false;micStatus.textContent=e.message;}
   finally{wakeToggle.checked=prefs.wake;wakeToggle.disabled=false;}
  });
  wakeToggle.id='wake-toggle';
  body.append(node('p','Gemini Live için önce Gemini’yi seçip anahtarını kaydet. Diğer modlarda Türkçe ses tanıma bu bilgisayarda çalışır. “Hey Ada” açıkken mikrofon uyanma sözünü bekler.'));
  const micStatus=node('p','');micStatus.setAttribute('role','status');
  const clearMic=button('Mikrofon izinlerini sıfırla',async()=>{
   try{await request('resetMicPermissions');micStatus.textContent='İzinler sıfırlandı. Mikrofonu bir sonraki açışında Ada tekrar soracak.';}
   catch(e){micStatus.textContent=e.message;}
  });
  clearMic.id='reset-mic-permissions';body.append(clearMic,micStatus);
  body.append(node('p',prefs.registered?'Acil durdurma · Ctrl + Alt + F8 veya Esc':'Acil durdurma · Ada penceresindeyken Esc'));
  featureSettings(body);
  body.append(button('Animasyonları dene',()=>{go('home');$('demo').hidden=false;}));
 }else if(page==='profile'){let name=field(body,'Nasıl hitap edelim?',input(prefs.profile||''));body.append(button('Kaydet',()=>{setpref('profile',name.value.slice(0,60));go('home');},'primary'));
  body.append(node('h2','Önceki Ada kayıtları'),node('p','Güvendiğin bir Ada yedeğinden sohbetleri, geçmişi, görevleri ve notları ekle. Ayarlar ve anahtarlar taşınmaz.'));
  const info=node('p','');
  body.append(button('Eski Ada kayıtlarını içe aktar',async()=>{try{const count=await request('importDb');if(count!=null){prefs.extra.includeContext=false;info.textContent=count+' yeni kayıt eklendi.';}}catch(e){info.textContent=e.message;}}),info);}
 else if(page==='memory'){let memo=document.createElement('textarea');memo.rows=3;memo.maxLength=1200;field(body,'Ada’nın hatırlamasını istediğin bilgi',memo);body.append(button('Hafızaya ekle',()=>{if(memo.value.trim())post('memory',{text:memo.value.trim()});}));
  entries(body,'memory','Henüz kayıtlı bir bilgi yok.');}
 else if(page==='tasks'){let t=field(body,'Görev',input('','Örneğin: Not defterini aç'));body.append(button('Görev ekle',()=>{if(t.value.trim())post('task',{text:t.value.trim()});}));entries(body,'task','Henüz görev yok.');}
 else if(page==='chat'){let q=field(body,'Mesaj',input('','Ada’ya yaz…'));q.onkeydown=e=>{if(e.key==='Enter')command(q.value);};body.append(button('Gönder',()=>command(q.value),'primary'));entries(body,'chat','Sohbetin burada görünecek.');}
 else entries(body,'event','Henüz işlem yapılmadı.');
}
function entries(body,kind,empty){
 const list=records.filter(x=>x.kind===kind);if(!list.length){body.append(node('p',empty));return;}
 for(let item of list){let el=node('div','','item');el.append(node('small',(item.role||'Ada')+' · '+item.time));el.append(document.createTextNode(item.text));
 if(kind==='memory'||kind==='task')el.append(button('Kaldır',()=>post('remove',{record:item.id,kind})));
 if(kind==='task')el.append(button('Çalıştır',()=>command(item.text)));body.append(el);}
}
function host(m){
 featureMessage(m);
 if(collapsing&&(m.type==='micPrompt'||m.type==='shutdown'||m.type==='state'&&m.state==='confirmation'))clearModeMotion();
 if(m.type==='audio'){sound.play(m).catch(()=>{});return;}
 if(m.type==='sample'){energy=sound.measure(m.data);return;}
 if(m.type==='silence'){sound.stop();return;}
 if(m.type==='point'){
  $('target-shot')?.remove();let img=document.createElement('img');img.id='target-shot';img.src=m.url;
  img.alt='Tıklanacak noktanın önizlemesi';$('stage').append(img);return;
 }
 if(m.type==='reply'){let c=calls.get(m.id);if(c){clearTimeout(c.timer);calls.delete(m.id);m.error?c.reject(Error(m.error)):c.resolve(m.value);}return;}
 if(m.type==='init'){prefs=m.prefs;records=m.records;sound.volume(prefs.extra?.volume??80);reflect();if(page!=='home')panel();}
 if(m.type==='records'){records=m.items;if(page!=='home'&&page!=='settings'&&page!=='profile'&&page!=='computer'&&page!=='results')panel();}
 if(m.type==='state'){clearTimeout(returnTimer);if(demo)stopDemo(false);busy=['executing','thinking','confirmation','speaking'].includes(m.state);confirmId=m.token||'';renderState(m.state,m.text);
 if(page==='computer')syncComputer();
 if(m.state==='confirmation'){go('home');}if(m.state==='success'){returnTimer=setTimeout(()=>{if(state==='success')renderState(mic?'listening':'idle',mic?'Seni dinliyorum.':'Sana nasıl yardımcı olabilirim?');},2400);}}
 if(m.type==='inputs')inputs(m);
 if(m.type==='level')energy=m.bands;
 if(m.type==='mini')transitionMode(m);
 if(m.type==='micPrompt')showMicPermission(m);
 if(m.type==='micDismiss')dismissMicPermission(m.token);
 if(m.type==='shutdown'){if(orb)orb.target=0;setTimeout(()=>post('exit'),document.body.classList.contains('reduce')?40:470);}
}
native?.addEventListener('message',e=>host(e.data));
$('mini').onclick=miniMode;document.querySelectorAll('[data-window]').forEach(b=>b.onclick=()=>post('window',{op:b.dataset.window}));
let drag=null,orbDragged=false;
function dragStart(e){
 if(e.button!==0||e.target.closest('button'))return;
 orbDragged=false;
 drag={x:e.screenX,y:e.screenY,mini,moved:false,id:e.pointerId};
 if(e.isTrusted)e.currentTarget.setPointerCapture(e.pointerId);
}
$('titlebar').onpointerdown=dragStart;$('sphere').addEventListener('pointerdown',e=>{if(mini)dragStart(e);});
window.addEventListener('pointermove',e=>{
 if(!drag||drag.id!==e.pointerId||drag.moved||Math.hypot(e.screenX-drag.x,e.screenY-drag.y)<=4)return;
 drag.moved=true;orbDragged=drag.mini;
 post('drag',{x:drag.x,y:drag.y});
});
for(const event of ['pointerup','pointercancel','lostpointercapture']){
 window.addEventListener(event,e=>{if(drag?.id===e.pointerId)drag=null;});
}
$('sphere').addEventListener('click',e=>{
 if(mini&&e.button===0&&!orbDragged)miniMode();
 orbDragged=false;
});
$('sphere').addEventListener('keydown',e=>{
 if(mini&&!e.repeat&&(e.key==='Enter'||e.key===' ')){e.preventDefault();miniMode();}
});
window.addEventListener('contextmenu',e=>{e.preventDefault();if(mini)$('quick').hidden=!$('quick').hidden;});
document.querySelectorAll('[data-quick]').forEach(b=>b.onclick=()=>{let k=b.dataset.quick;$('quick').hidden=true;if(k==='home')miniMode();if(k==='mic')microphone();if(k==='pin')setpref('pin',!prefs.pin);if(k==='stop')emergency();});
$('titlebar').ondblclick=e=>{if(!e.target.closest('button'))post('window',{op:'max'});};
window.onkeydown=e=>{
 if(e.key!=='Escape')return;
 if($('mic-permission').open){e.preventDefault();$('permission-deny').click();return;}
 if($('share-picker').matches(':popover-open')){e.preventDefault();$('share-close').click();}
 else if(!$('demo').hidden||demo)stopDemo();
 else emergency();
};
setInterval(()=>{let v=demo&&['listening','speaking'].includes(state)?[(.5+.5*Math.sin(performance.now()*.011))*.78,.4+.35*Math.sin(performance.now()*.008),.4]:(sound.levels()||energy);
 if(orb)orb.energy=v;document.querySelectorAll('.bars b').forEach((b,i)=>b.style.height=(5+(i%3)*3+v[i%3]*17*(.65+.35*Math.sin(i+performance.now()*.01)))+'px');energy=energy.map(x=>x*.76);},85);
go('home');renderState('idle');post('ready');
window.adaTest=()=>({state,particles:orb?.count||0,renderer:orb?.gl.getParameter(orb.gl.VERSION),mini,page,rendered:orb?.age||0});

