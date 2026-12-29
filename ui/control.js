'use strict';
let computerDraft='Yeni sekme aç sonra yakınlaştır';
function syncComputer(){
 const target=$('pc-name'),choose=$('pc-choose'),toggle=$('pc-auto');
 if(!target)return;
 target.title=target.textContent=share||'Pencere seçilmedi';
 $('pc-type').textContent=singleWindow?'Seçili pencere':share?'Seçili ekran':'Kontrol hedefi';
 choose.textContent=share?'Paylaşımı durdur':'Pencere seç';
 choose.disabled=!share&&(busy||mic);
 toggle.checked=autoControl;
 toggle.disabled=busy;
 $('pc-note').textContent=autoControl?'Gezinme adımlarını kendim yaparım. Riskli veya belirsiz işlemlerde sana sorarım.':'Bilgisayara müdahale etmeden önce her adım için onay isterim.';
}
function controlPanel(body){
 const section=node('div','','pc'), card=node('section','','pc-card');
 body.append(section);
 $('panel').scrollTop=0;
 const top=node('div','','pc-line'), badge=node('i','','pc-badge'),info=node('div','','pc-grow');
 badge.innerHTML=icon('computer');
 const caption=node('small',''),name=node('strong','');
 caption.id='pc-type';name.id='pc-name';info.append(caption,name);
 const choose=button('',()=>{
  if(share){post('shareStop');return;}
  go('home');$('share').dispatchEvent(new Event('pickwindow'));
 },'pc-action');choose.id='pc-choose';
 top.append(badge,info,choose);
 const nav=node('label','','pc-line pc-nav'),details=node('div','','pc-grow'),note=node('small','');
 note.id='pc-note';details.append(node('b','Otomatik kontrol'),note);
 const quick=input();quick.type='checkbox';quick.id='pc-auto';quick.setAttribute('role','switch');
 quick.onchange=async()=>{
  quick.disabled=true;
  try{autoControl=await request('automatic',{enabled:quick.checked});syncComputer();}
  catch(e){syncComputer();note.textContent=e.message;}
 };
 nav.append(details,quick);card.append(top,nav);
 const help=node('details','','pc-help');
 help.append(node('summary','Hangi işlemler onay ister?'),
   node('small','Mesaj gönderme, silme, ödeme, dosya değişikliği, yapıştırma ve tanınmayan tıklamalar için onay gerekir. Şifre alanlarına yazmam.'),
   node('small','Gemini Live ile çalışmak için önce bir ekran veya pencere seç, ardından mikrofonu aç. Durdurmak için Ctrl + Alt + F8 kullanabilir veya üstteki kareye basabilirsin.'));
 card.append(help);section.append(card);
 syncComputer();
 const header=node('div','','pc-line pc-head');
 header.append(node('h2','Komut provası'),node('small','Yerel önizleme'));
 const row=node('div','','pc-line'),cmd=input(computerDraft,'Bir bilgisayar komutu yaz…'),chips=node('div','','pc-chips');
 cmd.id='pc-command';cmd.maxLength=1000;cmd.setAttribute('aria-label','Denenecek komut');
 const preview=button('Önizle',review,'pc-action pc-main'),plan=node('div','','pc-plan');
 preview.id='pc-preview';plan.id='pc-plan';plan.hidden=true;plan.setAttribute('aria-live','polite');
 let turn=0;
 function reset(){
  ++turn;computerDraft=cmd.value;plan.hidden=true;plan.replaceChildren();preview.disabled=!cmd.value.trim();
 }
 cmd.oninput=reset;cmd.onkeydown=e=>{if(e.key==='Enter')preview.click();};
 async function review(){
  const text=cmd.value.trim(),seq=++turn;
  if(!text)return;
  preview.disabled=true;
  try{
   const steps=await request('previewControl',{text});
   if(seq!==turn||!plan.isConnected)return;
   const items=node('ol','');
   for(const step of steps)items.append(node('li',step));
   const run=button('Çalıştır',()=>{
    if(mic||busy||confirmId){plan.replaceChildren(node('small','Önce etkin dinlemeyi veya işlemi durdur.'));return;}
    command(text);
   },'pc-action');
   run.id='pc-run';plan.replaceChildren(items,run);plan.hidden=false;
  }catch(e){if(seq===turn){plan.textContent=e.message;plan.hidden=false;}}
  finally{if(seq===turn)preview.disabled=false;}
 }
 row.append(cmd,preview);
 for(const text of ['Sonraki sekmeye geç','Üç adım aşağı kaydır','Pencereyi sola yasla','Not defterini aç']){
  chips.append(button(text,()=>{cmd.value=text;reset();review();}));
 }
 section.append(header,row,chips,plan);
 const heading=node('div','','pc-line pc-head'),count=node('small',''),refresh=button('Yenile',()=>load(true),'pc-link');
 heading.append(node('h2','Uygulamalar'),count,refresh);
 const search=input('','Uygulama ara…'),list=node('div','','pc-apps');
 search.id='pc-search';search.type='search';search.setAttribute('aria-label','Uygulama ara');
 list.id='pc-apps';
 let programs=[];
 const fold=s=>s.toLocaleLowerCase('tr').replaceAll('ı','i').normalize('NFD').replace(/[\u0300-\u036f]/g,'');
 function draw(){
  const matches=programs.filter(n=>fold(n).includes(fold(search.value.trim())));
  count.textContent=matches.length+' uygulama';list.replaceChildren();
  if(!matches.length){list.append(node('small','Eşleşen uygulama yok.'));return;}
  for(const title of matches){
   const item=button('',()=>{
    cmd.value='Uygulama '+title+' aç';reset();review();cmd.focus({preventScroll:true});
    row.scrollIntoView({block:'center',behavior:prefs.reduce?'instant':'smooth'});
   });
   item.title=title+' için komut hazırla';
   item.append(node('span',title),node('i','↗'));list.append(item);
  }
 }
 async function load(refreshList=false){
  refresh.disabled=search.disabled=true;count.textContent='Taranıyor…';
  try{programs=await request('programs',{refresh:refreshList});draw();}
  catch(e){count.textContent='';list.textContent=e.message;}
  finally{refresh.disabled=search.disabled=false;}
 }
 search.oninput=draw;
 section.append(heading,search,list,node('small','Bir uygulamaya tıklayarak açma komutunu hazırla. Açılan uygulama kendiliğinden paylaşılmaz.','pc-hint'));
 load();
}
