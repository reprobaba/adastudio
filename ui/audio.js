'use strict';
// PCM streams from Windows speech synthesis and the live model share a single playback clock.
const sound = (() => {
 let gain,level=.8,context, analyser, bins, next=0, generation=0;
 const nodes=new Set();
 function resume(){
  if(!context){
   context=new AudioContext({latencyHint:'interactive'});
   analyser=context.createAnalyser();analyser.fftSize=512;
   bins=new Uint8Array(analyser.frequencyBinCount);gain=context.createGain();gain.gain.value=level;analyser.connect(gain);gain.connect(context.destination);
  }
  if(context.state==='suspended')context.resume().catch(()=>{});
 }
 document.addEventListener('pointerdown',resume,{once:true});
 document.addEventListener('keydown',resume,{once:true});
 function pcm(bytes,rate){
  const samples=new Int16Array(bytes.buffer);
  const buffer=context.createBuffer(1,samples.length,rate),output=buffer.getChannelData(0);
  for(let i=0;i<samples.length;i++)output[i]=samples[i]/32768;
  return buffer;
 }
 function bytes(data){return Uint8Array.from(atob(data),c=>c.charCodeAt(0));}
 async function play(m){
  resume();const id=generation,raw=bytes(m.data);
  const buffer=m.wav?await context.decodeAudioData(raw.buffer):pcm(raw,24000);
  if(id!==generation)return;
  let src=context.createBufferSource();src.buffer=buffer;src.connect(analyser);nodes.add(src);
  src.onended=()=>{nodes.delete(src);src.disconnect();};
  const at=Math.max(context.currentTime+.025,next);src.start(at);next=at+buffer.duration;
 }
 function stop(){generation++;next=0;for(const n of nodes){try{n.stop();}catch{}}nodes.clear();}
 function levels(){
  if(!nodes.size)return null;analyser.getByteFrequencyData(bins);
  function band(a,b){let sum=0;for(let i=a;i<b;i++)sum+=bins[i];return Math.min(1,sum/(b-a)/175);}
  return [band(1,30),band(1,5),band(12,54)];
 }
 function measure(data){
  const samples=new Int16Array(bytes(data).buffer);
  let total=0,low=0,high=0,filtered=0;
  for(let i=0;i<samples.length;i++){
   const x=samples[i]/32768;filtered+=.08*(x-filtered);
   total+=x*x;low+=filtered*filtered;high+=(x-filtered)**2;
  }
  return [total,low,high].map(v=>Math.min(1,Math.sqrt(v/samples.length)*9));
 }
 function volume(value){level=Math.max(0,Math.min(1,value/100));if(gain)gain.gain.setTargetAtTime(level,context.currentTime,.015);}
 return {play,stop,levels,measure,volume};
})();
