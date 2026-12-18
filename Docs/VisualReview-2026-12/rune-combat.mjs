// Run from project root with <pixelfx> <pixelcore> <review-dir> [study|unity].
// All sources are computed at native pixel scale. No writes to the original art.
import {createRequire} from 'node:module';
import {mkdirSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {pathToFileURL} from 'node:url';
import {existsSync,readFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
import assert from 'node:assert/strict';
const {createCanvas,loadImage,ImageData,GlobalFonts}=createRequire(import.meta.url)('@napi-rs/canvas');
const [fx,pc,out,mode='study']=process.argv.slice(2);
mkdirSync(out,{recursive:true});
const moduleAt=(root,file)=>import(pathToFileURL(join(root,file)));
const {createFrame,painterFor,hex,composite,createFx,clearFrame,sparkle:glint,Rng,flare,band}=await moduleAt(fx,'src/core/index.js');
const {litRamp,rampFrom,hexToLinear}=await moduleAt(pc,'assets/engine/gfx/palette.js');
GlobalFonts.registerFromPath(process.env.MAGICCATS_FONT||'C:/Windows/Fonts/malgunbd.ttf','MC');
const {sin,cos,round,floor,min,max,hypot,abs,PI}=Math, tau=2*PI;
const sat=x=>min(1,max(0,x)),u=(x,a,b)=>sat((x-a)/(b-a)),ease=t=>t*t*(3-2*t),wave=x=>sin(PI*sat(x));
const frac=x=>x-floor(x),rand=(j,k=0)=>frac(sin(j*45.271+k*81.78+8.9)*83935.031);
function ctx(w,h){const g=createCanvas(w,h).getContext('2d');g.imageSmoothingEnabled=false;return g}
const swatch=stops=>{
 const ramp=rampFrom(stops,9),lit=litRamp(ramp,hexToLinear(stops[3]),{steps:9,fill:[.47,.40,.59],litClamp:1});
 const pal=ramp.map(n=>'#'+n.toString(16).padStart(6,'0'));
 return {pal,c:pal.map(n=>hex(n)),lit:lit.map(n=>hex('#'+n.toString(16).padStart(6,'0')))}
};
function pixels(g,w,h,fn){
 const f=createFrame(w,h),dest=new Uint8ClampedArray(w*h*4);
 fn(painterFor(f));composite(f,dest);const c=ctx(w,h);c.putImageData(new ImageData(dest,w,h),0,0);g.drawImage(c.canvas,0,0)
}
const library={};
async function prepare(name,file,palette,steps,adjustY=0,opts={}){
 const lib=await moduleAt(fx,'src/fx/'+file+'.js'),{size:[w,h],origin:[x,y],duration}=lib.meta;
 const sim=createFx(lib,{x,y,seed:18,light:.28,...(palette?{palette:palette.pal}:{}),...opts});
 const f=createFrame(w,h),data=new Uint8ClampedArray(w*h*4),frames=[];
 for(let i=0;i<steps;i++){
   sim.update(duration/steps);clearFrame(f);sim.draw(f);composite(f,data);
   const c=ctx(w,h);c.putImageData(new ImageData(data,w,h),0,0);frames.push(c.canvas)
 }
 library[name]={frames,w,h,x,y:y+adjustY}
}
function effect(g,name,t,x,y,r=1,a=1){
 if(a<=0)return;
 const s=library[name],i=min(s.frames.length-1,floor(sat(t)*s.frames.length));
 g.globalAlpha=sat(a);g.drawImage(s.frames[i],round(x-s.x*r),round(y-s.y*r),round(s.w*r),round(s.h*r));g.globalAlpha=1;
}

const {drawRock,stoneShape,drawLeaf,gasPuff}=await moduleAt(fx,'src/fx/nature/_lib.js');
const {bead,ring}=await moduleAt(fx,'src/fx/water/_lib.js');
const palettes=[
 swatch([0x4d0c26,0xb92125,0xff5c1d,0xffcf44,0xfff7d3]),
 swatch([0x311b2b,0x8a3f22,0xda812b,0xffcc64,0xfff7c2]),
 swatch([0x062a34,0x116a43,0x6cbd24,0xc3ff52,0xf7ffe0]),
 swatch([0x0c1840,0x204abf,0x04aaf2,0x6ef6ff,0xf6ffff])
];
const types=['Fire','Earth','Wood','Water'],root='Assets/Resources/Effects/',art={};
const rng=new Rng(48),rock=Array.from({length:24},()=>stoneShape(rng));
const transient=t=>1-(1-sat(t))**3;
const power=(t,a,b)=>transient(t/a)*(1-ease(u(t,b,1)));
const leaf=c=>[c[0],c[7],c[3],c[5]];
const spark=(p,x,y,len,c,k)=>glint(p,x,y,len,c[8],c[5],k);
const motes=(p,x,y,n,r,t,idx,tag)=>{
 const c=palettes[idx].c;
 for(let j=0;j<n;j++){
   const phase=rand(j,2)*tau,q=u(t,rand(j,5)*.12,.7+rand(j,7)*.3);
   if(q<=0||q>=1)continue;
   const w=wave(q)**.65,d=(.45+.55*rand(j))*r*(tag==='in'?1-q:transient(q)),a=phase+q*(tag==='in'?1.36:.57);
   const px=x+cos(a)*d,py=y+sin(a)*d*.89+q*q*(idx===1?7:-5);
   if(j%3===0)spark(p,px,py,3*w,c,.27*w);
   else if(idx===1)drawRock(p,px,py,2.8*w,a,rock[j],c,w);
   else if(idx===2)drawLeaf(p,px,py,7*w,2*w,a+q,phase+q*3,leaf(c),w);
   else if(idx===3)bead(p,px,py,cos(a)*67,sin(a)*67,w*1.45,c,w);
   else {
     for(let i=0;i<5;i++)p.dot(px-i*.32,py+i,c[7-i],w*(1-i/6));
     p.glow(px,py,5,c[4],w*.4);
   }
 }
};
function strip(name,size,len,draw){
 const g=ctx(len*size,size);
 for(let i=0;i<len;i++){
   const a=ctx(size,size);
   draw(a,i,i/(len-1),size);
   g.drawImage(a.canvas,i*size,0);
 }
 art[name]={sheet:g.canvas,size,len};
 if(mode==='unity'){
   const file=root+'Rune'+name+'.png',meta=readFileSync(root+'AstralSpark.png.meta','utf8');
   assert.ok(g.canvas.width<=2048);assert.match(meta,/filterMode: 0/);
   writeFileSync(file,g.canvas.toBuffer('image/png'));
   if(!existsSync(file+'.meta'))writeFileSync(file+'.meta',meta.replace(/^guid: .+$/m,'guid: '+createHash('md5').update('MagicCats/'+file).digest('hex')));
 }
}
await prepare('fire','fire/fireball',palettes[0],8);
await prepare('water','water/water-orb',palettes[3],8,-52);
for(const [k,name] of types.entries()){
 const P=palettes[k],c=P.c;
 strip(name+'Bolt',48,8,(g,i,t,w)=>{
   const x=25,y=24,ph=i*tau/8;
   pixels(g,w,w,p=>{
     p.glow(x,y,17,c[5],k===1?.27:.5);
     for(let j=0;j<4;j++){
       const q=frac(i/8+j*.25),a=ph+j*PI*.5,dx=20*q,dy=sin(a+q)*6;
       p.line(x-dx,y+dy,x-dx-3,y+dy,c[6-j],.92*(1-q));
     }
     if(k===1){
       drawRock(p,x,y,8,ph,rock[0],c.slice(0,7));
       p.line(x-4,y,x+1,y+2,c[2]);p.line(x+1,y+2,x+4,y,c[3]);
       for(let j=0;j<3;j++){
          const a=ph+tau*j/3;
          drawRock(p,x-3+cos(a)*9,y+sin(a)*8,2.7,a,rock[3+j],c);
       }
       spark(p,x+4,y-3,3,c,.5);
     }else if(k===2){
       drawLeaf(p,x-6,y-4,13,3.5,.5+sin(ph)*.25,.1,leaf(c));
       drawLeaf(p,x-6,y+5,13,3.5,-.52+sin(ph)*.2,.1,leaf(c));
       drawLeaf(p,x,y,20,5,.18*sin(ph),sin(ph)*.45,leaf(c));
       p.line(x-7,y,x+6,y+sin(ph),c[8]);spark(p,x+7,y,2,c,.45);
     }
   });
   if(k===0)effect(g,'fire',i/8,x,y,.54);
   if(k===3){
     effect(g,'water',i/8,x,y,.396);
     g.clearRect(0,37,w,w-37);
     pixels(g,w,w,p=>{spark(p,x+4,y-4,2,c,.25);bead(p,x-10,y+2*cos(ph),80,0,1.8,c);});
   }
 });
 strip(name+'Spark',48,16,(g,i,t,w)=>pixels(g,w,w,p=>{
    const x=w/2,y=x,h=power(t+.06,.22,.32);
    p.glow(x,y,18,c[5],h*.78);
    motes(p,x,y,10,17,t,k,'out');
    flare(p,x,y,h*12,h,c);spark(p,x,y,5*h,c,.52*h);
 }));
 strip(name+'Cast',64,16,(g,i,t,w)=>pixels(g,w,w,p=>{
   const x=w/2,y=x,open=transient(u(t,.04,.37)),release=1-ease(u(t,.52,.96)),h=power(t,.25,.62);
   motes(p,x,y,14,23,min(1,t*1.84),k,'in');
   const r=(4+open*12)*release;
   if(h>0){
     if(k===3)ring(p,x,y,r,.68,h,c,{n:2,gap:3,wob:.1,glint:t});
     else band(p,x,y,r,.9,1.7,h,c,a=>cos(a*4-4*t)>-.74);
     for(let j=0;j<4;j++){
       const a=t*1.8+j*PI/2,px=x+cos(a)*r,py=y+sin(a)*r*.9;
       spark(p,px,py,3*h,c,h*.4);
     }
   }
   p.glow(x,y,21,P.lit[6],h*.63);
   if(k===0)for(let j=-1;j<=1;j++){
     const n=4+5*(1-abs(j));
     for(let a=0;a<n;a++){
       const px=x+j*4+sin(t*9+a*.45)*1.7,py=y+4-a*1.38;
       p.line(px-.5,py,px+1,py,c[round(7-a/n*4)],h);
     }
   }
   if(k===1)for(let j=-1;j<=1;j++)drawRock(p,x+j*6,y+abs(j)*4-2,(6-abs(j)*3)*h,t,rock[1+j],c,h);
   if(k===2)drawLeaf(p,x,y,16*h,5*h,-.85,.2,leaf(c),h);
   if(k===3)bead(p,x,y,0,11,4*h,c,h);
   const flash=wave(u(t,.38,.84));spark(p,x,y,8*flash,c,.5*flash);
   motes(p,x,y,9,24,u(t,.46,1),k,'out');
 }));
}
const ember=palettes[1].c,dust=swatch([0x251422,0x693836,0xc36a42,0xfcc982,0xfffae0]).c;
strip('HoofDust',80,16,(g,i,t,w)=>pixels(g,w,w,p=>{
 for(let j=0;j<12;j++){
    const a=u(t,rand(j,2)*.23,.68+rand(j,7)*.32),h=wave(a);
    if(h<.03)continue;
    const x=44-(13+rand(j)*18)*transient(a),y=43-11*rand(j,3)*a-a*a*9+rand(j,6)*9;
    gasPuff(p,x,y,(3+rand(j,5)*6)*h**.48,.88*(1-a),dust[1],dust[3],dust[5],dust[6]);
 }
 for(let j=0;j<13;j++){
   const h=wave(t),x=42-(13+rand(j)*25)*t,y=45-h*(6+rand(j,3)*21);
   if(t<1)drawRock(p,x,y,2.7*h,6*t+j,rock[j],dust,h);
 }
}));
strip('Brake',80,16,(g,i,t,w)=>pixels(g,w,w,p=>{
 const h=power(t+.08,.19,.34),x=40,y=40;
 p.glow(x,y,24,ember[5],.48*h);
 for(let j=0;j<14;j++){
    const a=PI+(rand(j)-.5)*PI*.98,q=u(t,rand(j,3)*.14,.64+rand(j,4)*.35),v=wave(q);
    const l=transient(q)*(15+rand(j,6)*17),px=x+cos(a)*l,py=y+sin(a)*l+q*q*6;
    if(j%3===0&&v>.1)drawRock(p,px,py,3.4*v,4*t+j,rock[j],dust,v);
    else if(q<1)p.line(px,py,px-8*v*cos(a),py-8*v*sin(a),ember[7-j%3],v);
 }
 flare(p,x,y,15*h,h,ember);
 if(h>.01)spark(p,x,y,7*h,ember,h*.7);
}));
const rows=[...types.map(t=>[t+'Spark',t+'Bolt',t+'Cast']),['HoofDust','Brake']];
const board=ctx(1080,5*128+44);board.fillStyle='#14182b';board.fillRect(0,0,1080,684);
board.font='bold 18px MC';board.textAlign='center';
for(const [i,label] of ['지팡이','발사체','원소 설치'].entries()){
 board.fillStyle='#ffdc92';board.fillText(label,238+i*326,29);
}
for(const [row,names] of rows.entries()){
 board.fillStyle='#dddffe';board.fillText(['불','땅','나무','물','돌진'][row],43,117+128*row);
 for(const [k,n] of names.entries()){
   const {sheet,size,len}=art[n];
   const x=80+k*(row===4?486:326),y=44+row*128;
   board.fillStyle='#37334c';board.fillRect(x,y,row===4?480:320,122);
   for(const [j,f]of (row===4?[2,5,9]:len===8?[0,3,5]:[2,6,10]).entries()){
     let sz=size*2;
     board.drawImage(sheet,f*size,0,size,size,x+(row===4?80:54)*(2*j+1)-sz/2,y+61-sz/2,sz,sz);
   }
 }
}
writeFileSync(join(out,'rune-study.png'),board.canvas.toBuffer('image/png'));
