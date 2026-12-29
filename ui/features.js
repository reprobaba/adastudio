'use strict';
let resultView=null;
function draft(example){
 go('home');
 const field=$('entry');field.value=example;field.dispatchEvent(new Event('input'));field.focus();
}
function featureMessage(m){
 if(['guide','privateRows','review'].includes(m.type)||(m.type==='suggest'&&m.examples.length)){
  resultView=m;go('results');return;
 }
 if(m.type==='navigate')go(m.page);
 if(m.type==='volume'){prefs.extra.volume=m.value;sound.volume(m.value);}
 if(m.type==='stopped'){
  if(prefs.extra)prefs.extra.includeContext=false;
  const box=$('context-permission');if(box)box.checked=false;
  if(page==='results')go('home');
 }
}
function resultsPanel(body){
 const m=resultView;if(!m)return;
 const title=$('panel-title');
 body.append(button('‹  Ana ekrana dön',()=>go('home'),'back-link'));
 if(m.type==='privateRows'){
  title.textContent=m.title;
  body.append(node('p',m.rows.length?'Yalnızca bu ekranda gösterilir.':'Eşleşen kayıt yok.'));
  for(const value of m.rows)body.append(node('div',value,'local-row'));return;
 }
 if(m.type==='review'){
  title.textContent='Komutu kontrol et';
  const line=field(body,'Duyduğum komut',input(m.line));
  if(m.suggestion)body.append(button('Bunu mu demek istedin? · '+m.suggestion,()=>{line.value=m.suggestion;line.focus();}));
  if(m.alt)body.append(button('Öneriyi kullan · '+m.alt,()=>{line.value=m.alt;line.focus();}));
  line.onkeydown=e=>{if(e.key==='Enter')command(line.value);};
  body.append(button('Gönder',()=>command(line.value),'primary'),button('Vazgeç',()=>go('home')));
  line.focus();return;
 }
 title.textContent=m.type==='guide'?'Komut rehberi':'Bunları deneyebilirsin';
 body.append(node('p','Bir örneği seçip yazı alanında düzenleyebilirsin.'));
 if(m.type==='suggest'){for(const e of m.examples)body.append(button(e,()=>draft(e),'example'));return;}
 const filter=field(body,'Komut ara',input('','Örneğin disk, not, ekran'));
 const list=node('div','','guide-list');body.append(list);
 function refresh(){
  list.replaceChildren();
  const slug=s=>s.toLocaleLowerCase('tr').normalize('NFD').replace(/[\u0300-\u036f]/g,'').replaceAll('ı','i');
  const items=m.items.filter(x=>slug([x.Label,x.Category,...x.Examples].join(' ')).includes(slug(filter.value)));
  if(!items.length)list.append(node('p','Eşleşen örnek yok.'));
  for(const category of new Set(items.map(x=>x.Category))){
   list.append(node('h2',category));
   for(const item of items.filter(x=>x.Category===category)){
    const card=node('section','','local-row');card.append(node('strong',item.Label));
    for(const e of item.Examples)card.append(button(e,()=>draft(e),'example'));
    list.append(card);
   }
  }
 }
 filter.oninput=refresh;refresh();
}
function featureSettings(body){
 const p=prefs.extra;if(!p)return;
 const save=(name,val)=>{p[name]=val;post('extra',{name,value:String(val)});};
 const pick=(parent,key,label,values)=>{
  const control=field(parent,label,select(values,p[key]));
  if(control.selectedIndex<0)control.selectedIndex=0;
  control.onchange=()=>save(key,control.value);
 };
 const range=(parent,key,label,min,max)=>{
  const s=input();s.type='range';s.min=min;s.max=max;s.value=p[key];
  const l=node('label','','level'),amount=node('span',s.value+'%');
  l.append(document.createTextNode(label),amount,s);parent.append(l);
  s.oninput=()=>{amount.textContent=s.value+'%';if(key==='volume')sound.volume(+s.value);};
  s.onchange=()=>save(key,+s.value);
 };
 const group=title=>{const el=node('details','','settings-group');el.append(node('summary',title));body.append(el);return el;};
 body.append(button('Komut rehberini aç',async()=>featureMessage({type:'guide',items:await request('guide')})));
 const personality=group('Kişilik ve yanıtlar');
 pick(personality,'address','Hitap biçimi',[['auto','Konuşmaya göre'],['sen','Sen'],['siz','Siz']]);
 pick(personality,'tone','Konuşma tarzı',[['balanced','Dengeli'],['warm','Samimi'],['formal','Resmî'],['bright','Neşeli'],['serious','Ciddi']]);
 pick(personality,'length','Yanıt uzunluğu',[['auto','Otomatik'],['brief','Kısa'],['detail','Ayrıntılı']]);
 const voice=group('Ses ve mikrofon');
 pick(voice,'voice','Yerel ses',[['ilkiz','İlkiz · Türkçe'],...p.voices]);
 const levels=node('div','','levels');voice.append(levels);
 range(levels,'volume','Ada’nın sesi',0,100);range(levels,'rate','Konuşma hızı',70,140);range(levels,'pitch','Ses perdesi',85,115);
 const feedback=node('p','');
 const preview=button('Sesi dene',async()=>{preview.disabled=true;feedback.textContent='Ses hazırlanıyor…';
  try{await request('voicePreview');feedback.textContent='';}catch(e){feedback.textContent=e.message;}finally{preview.disabled=false;}});
 voice.append(preview,feedback);
 pick(voice,'inputDevice','Mikrofon',[['','Windows varsayılanı'],...p.devices]);
 range(voice,'sensitivity','Mikrofon hassasiyeti',0,100);
 pick(voice,'recognition','Yerel konuşma tanıma',[['vosk','Vosk · yerel'],['whisper','Vosk + Whisper · yerel']]);
 check(voice,'Sesli komutları önce düzenle',p.review,v=>save('review',v));
 voice.append(node('p','Mikrofon ayarları bir sonraki açılışta uygulanır. Whisper kısa komutlarda ikinci bir metin önerebilir. Gemini Live kendi ses tanımasını kullanır.'));
 const privacy=group('Oturum ve gizlilik');
 check(privacy,'Bu oturumda profilimi, son sohbetleri ve notlarımı metin modeline gönder',p.includeContext,v=>save('includeContext',v)).id='context-permission';
 privacy.append(node('p','Son 10 mesaj ve 20 not, toplam 16.000 karakterle sınırlı. Durdurduğunda veya sağlayıcı değiştiğinde izin kapanır.'));
 if(p.registeredF10)privacy.append(node('p','Acil durdurma · Ctrl + Alt + F10'));
}
