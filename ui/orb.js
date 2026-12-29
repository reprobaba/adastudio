// Layered point geometry is projected in the vertex shader. No texture or motion clip is used.
(() => {
'use strict';
const TAU=Math.PI*2;
const profiles={
 idle:[[.32,1,.80],[.24,.40,1],.16,0,0],
 listening:[[.32,1,.77],[.08,.63,1],.29,.65,0],
 thinking:[[.64,.51,1],[.25,.39,1],.78,0,0],
 speaking:[[.80,1,.97],[.06,.78,1],.45,1,0],
 executing:[[.13,.76,1],[.20,.36,1],.65,.12,1],
 confirmation:[[1,.76,.34],[1,.48,.12],.095,0,0],
 success:[[.43,1,.64],[.02,.83,.61],.31,.12,0],
 error:[[1,.32,.42],[.97,.12,.28],.32,0,0]
};
const vs=`
attribute vec3 seed;
uniform vec2 aspect, pointer;
uniform float phase, clock, level, bass, treble, intro, ripple, ring, burst, contraction, shake, density, scale, pointScale;
uniform vec3 tint, edge;
varying vec3 col; varying float power;
float hash(float x){return fract(sin(x*78.233)*43758.5453);}
void main(){
 float a=seed.x,b=seed.y,layer=seed.z, phi=a*6.2831853, theta=b*3.14159265;
 float s=sin(theta), k=phase;vec3 p; float bright=1.,size=1.;
 if(layer<.5){
  p=vec3(s*cos(phi+k*.22),cos(theta),s*sin(phi+k*.22));
  float wobble=.013*sin(3.*phi+theta*6.+k)*s+.015*bass*sin(theta*10.-k*4.);
  p*=1.+wobble;float fres=pow(1.-abs(p.z),1.7);
  bright=(.10+.60*fres+.16*max(p.z,0.))*(.70+.30*sin(phi*5.+theta*7.+k));
  size=1.05+.51*fres;
 } else if(layer<3.5){
  float l=layer-1.,u=3.14159265*a,x=-cos(u),z=sin(u),f=k*(.96+l*.13)+l*2.45;
  float v=b*2.-1.,w=.34*sin(2.*u+f)+.18*sin(4.2*u-f*.78)+.16*sin(1.6*u+f*.3);
  float amp=(.31+.13*bass)*cos(2.*u-f*.7),depth=cos(v*1.2+f+3.*u);
  p=vec3(x*(.97-.06*v*v)+.025*depth*z,z*sin(w+amp*v+.10*v*v*sin(f+u*3.))+z*.07*depth,z*(.38*depth+.18));
  float hem=pow(abs(v),4.);
  bright=(.48+hem*1.4)*(.81+.19*depth);size=1.22+.80*hem;
 } else if(layer<4.5){
  float rr=1.05+.39*hash(a*18.+b);
  p=vec3(rr*s*cos(phi+k*.14),rr*cos(theta),rr*s*sin(phi+k*.14));
  bright=.33+.20*sin(a*100.+clock*.8);size=.85;
 } else{
  float ang=phi+k*.85;
  p=vec3(1.14*cos(ang),.26*sin(ang)+.21*cos(ang+layer),sin(ang));
  bright=ring*.67;size=1.1;
 }
 // Tilt all inner sheets and the shell together, retaining front-to-back shading.
 float c=.902, r=.432;p.xy=mat2(c,r,-r,c)*p.xy;
 float v=.11*sin(k*.24);p.yz=mat2(cos(v),sin(v),-sin(v),cos(v))*p.yz;
 vec3 axis=normalize(p+vec3(.001));float scatter=hash(a*100.+b*197.+layer);
 p+=axis*(1.-intro)*(1.0+scatter*1.7);
 p+=axis*burst*scatter*.34;
 float dist=length(p.xy-pointer);
 p.xy+=.024*exp(-dist*dist*5.)*(pointer-p.xy);
 p+=axis*.029*ripple*sin(dist*13.-clock*10.)*exp(-dist*.9);
 p.x+=shake*.037;p*=scale*(1.-contraction*.075);
 float perspective=1./(1.-p.z*.065);
 gl_Position=vec4(p.xy*aspect*perspective,0.,1.);
 float side=smoothstep(-.62,1.5,p.x-p.y*.74);
 col=mix(tint,edge,side*.91);
 if(layer>.5 && layer<3.5)col=mix(col,vec3(1.),.13+bright*.15);
 power=bright*(.64+.36*smoothstep(-1.,1.,p.z))*(1.+level*.62+treble*.14)*smoothstep(.0,.58,intro);
 gl_PointSize=clamp(size*pointScale*(1.+.25*level)*density,1.,5.);
}`;
const fs=`precision mediump float;varying vec3 col;varying float power;void main(){vec2 p=gl_PointCoord*2.-1.;float d=dot(p,p);if(d>1.)discard;float a=exp(-2.65*d)*power;gl_FragColor=vec4(col*a,a);}`;
const qvs=`attribute vec2 pos;varying vec2 uv;void main(){uv=pos;gl_Position=vec4(pos,0.,1.);}`;
const qfs=`precision highp float;varying vec2 uv;uniform vec2 aspect;uniform vec3 tint,edge;
uniform float scale,intro,contraction,level,phase,burst;
void main(){
 vec2 n=uv/(aspect*scale*(1.-contraction*.075));float r=length(n);
 float side=smoothstep(-.65,1.35,n.x-n.y*.65);vec3 color=mix(tint,edge,side);
 float rim=exp(-abs(r-1.)*115.)*.61+exp(-abs(r-1.)*32.)*.16;
 float bg=exp(-pow(abs(r-1.)*3.4,2.))*.075;
 float glass=r<1.?(.027+.08*pow(r,3.)+.038*max(0.,n.y-n.x)):0.;
 vec2 xy=mat2(.902,-.432,.432,.902)*n;
 if(r<1. && abs(xy.x)<.96){
  float u=acos(clamp(-xy.x/.97,-1.,1.)),z=sin(u);
  for(int i=0;i<3;i++){float f=phase*(.96+float(i)*.13)+float(i)*2.45;
   float w=.34*sin(2.*u+f)+.18*sin(4.2*u-f*.78)+.16*sin(1.6*u+f*.3);
   float y=z*sin(w)+z*.07*cos(f+3.*u);float d=xy.y-y;
   glass+=.13*exp(-d*d/(.0015+.013*z*z))*z;}
 }
 float echo=burst*exp(-abs(r-1.06-(1.-burst)*.24)*70.)*.5;
 float amount=(rim+bg+glass+echo)*(1.+level*.24)*intro;
 gl_FragColor=vec4(color*amount,min(.98,amount));
}`;
function program(gl,v,f){
 const shaders=[v,f].map((src,i)=>{const s=gl.createShader(i?gl.FRAGMENT_SHADER:gl.VERTEX_SHADER);gl.shaderSource(s,src);gl.compileShader(s);
 if(!gl.getShaderParameter(s,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(s));return s;});
 const p=gl.createProgram();shaders.forEach(s=>gl.attachShader(p,s));gl.linkProgram(p);
 if(!gl.getProgramParameter(p,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(p));shaders.forEach(s=>gl.deleteShader(s));return p;
}
function geometry(){
 const a=[];function grid(u,v,l){for(let j=0;j<v;j++)for(let i=0;i<u;i++)a.push((i+.5*(j%2))/u,(j+.5)/v,l);}
 grid(326,112,0);for(let l=1;l<=3;l++)grid(272,42,l);
 for(let i=0;i<440;i++)a.push(((i*.61803399)%1),Math.acos(1-2*(i+.5)/440)/Math.PI,4);
 grid(480,1,5);grid(480,1,6);
 // Strided order leaves every layer visible at the lower particle budgets.
 const data=new Float32Array(a.length);let n=a.length/3;
 for(let i=0;i<n;i++){let j=(i*2731)%n;data.set(a.slice(j*3,j*3+3),i*3);}return data;
}
class Orb{
 constructor(canvas){this.el=canvas;this.mode='idle';this.age=0;this.phase=0;this.intro=0;this.target=1;this.pointer=[0,0];this.energy=[0,0,0];this.last=0;this.quality=1;this.clock=0;this.low=0;this.level=0;this.phaseAge=0;this.colors=[...profiles.idle[0],...profiles.idle[1],.16,0,0];this.contract=0;
 this.data=geometry();this.count=this.data.length/3;
 const gl=canvas.getContext('webgl',{alpha:true,antialias:false,premultipliedAlpha:true,preserveDrawingBuffer:false});
 if(!gl)throw Error('WebGL başlatılamadı. Ekran sürücüsünü ve WebView2 donanım hızlandırmasını kontrol et.');
 this.gl=gl;this.p=program(gl,vs,fs);this.q=program(gl,qvs,qfs);this.vb=this.buffer(this.data);this.qb=this.buffer(new Float32Array([-1,-1,1,-1,-1,1,1,1]));
 this.locs=new Map();canvas.onpointermove=e=>{const b=canvas.getBoundingClientRect();this.pointer=[2.6*((e.clientX-b.left)/b.width-.5),-2.6*((e.clientY-b.top)/b.height-.5)];};
 canvas.onpointerleave=()=>this.pointer=[3,3];canvas.onpointerdown=()=>this.pulse=this.clock;
 canvas.addEventListener('webglcontextlost',e=>{e.preventDefault();});canvas.addEventListener('webglcontextrestored',()=>location.reload());
 requestAnimationFrame(t=>this.draw(t));}
 buffer(arr){let b=this.gl.createBuffer();this.gl.bindBuffer(this.gl.ARRAY_BUFFER,b);this.gl.bufferData(this.gl.ARRAY_BUFFER,arr,this.gl.STATIC_DRAW);return b;}
 uniform(p,name){let key=(p===this.p?'p':'q')+name;if(!this.locs.has(key))this.locs.set(key,this.gl.getUniformLocation(p,name));return this.locs.get(key);}
 state(s){if(profiles[s]&&s!==this.mode){this.mode=s;this.phaseAge=0;}}
 draw(t){requestAnimationFrame(n=>this.draw(n));if(document.hidden)return;
 const gap=this.last?t-this.last:16;const reduced=this.reduced||matchMedia('(prefers-reduced-motion: reduce)').matches;
 const interval=reduced?90:document.hasFocus()?15:45;if(this.last&&gap<interval-1)return;
 let dt=Math.min(.15,gap/1000);this.last=t;this.age+=dt;this.phaseAge+=dt;
 const gl=this.gl;if(gl.isContextLost())return;
 if(document.hasFocus()&&!reduced && this.age>2){this.low=gap>35?this.low+1:Math.max(0,this.low-1);if(this.low>18){this.quality=Math.max(.43,this.quality-.17);this.low=0;}}
 const mini=document.body.classList.contains('mini');
 // Use layout dimensions so the transition never resizes the drawing buffer on each frame.
 const width=this.el.clientWidth,height=this.el.clientHeight;
 if(width<1||height<1)return;
 const dpr=Math.min(devicePixelRatio,mini?1.8:1.5);
 const w=Math.round(width*dpr),h=Math.round(height*dpr);
 if(this.el.width!==w||this.el.height!==h){this.el.width=w;this.el.height=h;}
 gl.viewport(0,0,w,h);gl.clearColor(0,0,0,0);gl.clear(gl.COLOR_BUFFER_BIT);gl.enable(gl.BLEND);gl.blendFunc(gl.ONE,gl.ONE);
 const prof=profiles[this.mode],end=[...prof[0],...prof[1],...prof.slice(2)],blend=1-Math.exp(-dt*5.4);
 this.colors=this.colors.map((v,i)=>v+(end[i]-v)*blend);this.clock+=dt*(reduced?.16:1);this.phase+=dt*this.colors[6]*(reduced?.14:1);
 this.intro+=(this.target-this.intro)*(1-Math.exp(-dt*(reduced?13:3.7)));
 this.contract+=((this.mode==='thinking'?1:0)-this.contract)*blend;
 this.level+=(this.energy[0]*this.colors[7]-this.level)*Math.min(1,dt*11);
 const scale=1+.026*Math.sin(this.clock*TAU/5.4)+this.level*.052;
 const size=Math.min(w,h)*(mini?.37:.405);const aspect=[2*size/w,2*size/h];
 const echo=this.mode==='success'&&!reduced?Math.exp(-this.phaseAge*2.4):0;
 const attr=(p,b,n,dim)=>{gl.useProgram(p);gl.bindBuffer(gl.ARRAY_BUFFER,b);const a=gl.getAttribLocation(p,n);gl.enableVertexAttribArray(a);gl.vertexAttribPointer(a,dim,gl.FLOAT,false,0,0);return a;};
 const common=p=>{let u=n=>this.uniform(p,n);gl.uniform2fv(u('aspect'),aspect);gl.uniform3fv(u('tint'),this.colors.slice(0,3));gl.uniform3fv(u('edge'),this.colors.slice(3,6));for(let [n,v] of Object.entries({scale,intro:this.intro,contraction:this.contract,level:this.level,phase:this.phase,burst:echo}))gl.uniform1f(u(n),v);};
 let a=attr(this.q,this.qb,'pos',2);common(this.q);gl.drawArrays(gl.TRIANGLE_STRIP,0,4);gl.disableVertexAttribArray(a);
 a=attr(this.p,this.vb,'seed',3);common(this.p);let u=n=>this.uniform(this.p,n);
 gl.uniform2fv(u('pointer'),this.pointer);
 const shake=this.mode==='error'&&!reduced&&this.phaseAge<.43?Math.sin(this.phaseAge*29.2)*(1-this.phaseAge/.43):0;
 for(let [n,v] of Object.entries({clock:this.clock,bass:this.energy[1]*this.colors[7],treble:this.energy[2]*this.colors[7],ripple:Math.exp(-3*(this.clock-(this.pulse??-50))),ring:this.colors[8],shake,density:1/Math.sqrt(this.quality),pointScale:Math.max(.72,1.34*dpr*size/200)}))gl.uniform1f(u(n),v);
 gl.drawArrays(gl.POINTS,0,Math.floor(this.count*this.quality));gl.disableVertexAttribArray(a);
 if(!mini){
  const lamp=document.getElementById('reflection');
  lamp.style.transform='translate(-50%,-50%) scale('+(scale+.35*this.level)+')';
  lamp.style.top=(50+scale*(1.-this.contract*.075)*41.3)+'%';
  lamp.style.opacity=.8*this.intro;
 }}
}
window.AdaOrb=Orb;
})();
