// Export the approved combat variants using archmage.mjs <pixelfx> <pixelcore> <out> unity
import {existsSync,writeFileSync,readFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
import {createRequire} from 'node:module';
const {loadImage}=createRequire(import.meta.url)('@napi-rs/canvas');
import {join} from 'node:path';
import assert from 'node:assert/strict';

// Preserve the original silhouette. Merge neighbouring materials before animating.
// The eyes, gem and lit hat band deliberately keep a separate value range.
const groups=[
 ['160e25','1d0e18 1f131e 2b1624 2d132c'],
 ['271537','271d3a 341f38 342540 3a163e 43184b 481c4a 48304d'],
 ['2d255c','322a66'],
 ['484194','383178 3d3788'],
 ['4a205e','511d5c 5a1e68 5f2369 622862 5a3f55'],
 ['793186','722b7b 782190 842f8d'],
 ['c25aab','ab4a96'],
 ['372037','321d19 452733 492f1e 563836'],
 ['764031','614738 654122 695347 79453c 7d5833 8e5445 985652'],
 ['ab6433','966f3f 9d683b 9e7b4b b67832 ba7869 bf874a c28436'],
 ['e5a84a','c09753 d39242 db9e45 dead5d e9bb5b'],
 ['ffe294','f0d587'],
 ['fa71c2',''],['ffdbf4','']
];
const rgb=x=>0xff000000|(parseInt(x.slice(0,2),16))|(parseInt(x.slice(2,4),16)<<8)|(parseInt(x.slice(4),16)<<16);
const palette=groups.map(([x])=>rgb(x)>>>0);
const ink=new Map();
groups.forEach(([,colors],i)=>colors.split(' ').filter(Boolean).forEach(n=>ink.set(rgb(n)>>>0,i)));
function simplify(src){
 const idx=Int8Array.from(src,(c,i)=>{
   if(!c)return -1;
   const x=i%64,y=i>>6,v=ink.get(c);
   assert.notEqual(v,undefined,'Unmapped material at '+x+','+y);
   if(x>=26&&x<=39&&y>=24&&y<=29&&v<7)return 0;
   if(x>22&&y>=40&&v>=7&&v<=10){
     if(y<=49&&x>=39)return v>=9?5:4;
     if(x>26&&x<=34&&y<49)return v>=9?5:4;
     if(y>=49&&x>=35&&v<=8)return 4;
   }
   if(y>=35&&x>22&&v===11)return 10;
   return v;
 });
 const original=idx.slice();
 for(let y=9;y<57;y++)for(let x=12;x<53;x++){
   const i=x+y*64,v=original[i];if(v<0)continue;
   const adj=[i-64,i+64,i-1,i+1].map(j=>original[j]);
   if(adj.includes(v))continue;
   const n=adj.find(a=>a>=0&&adj.filter(q=>q===a).length>=3);
   if(n!==undefined)idx[i]=n;
 }
 const pen=(x,y,v)=>{const i=x+y*64;if(src[i])idx[i]=v};
 for(const [x,y]of [[30,26],[31,27],[34,27],[35,26]])pen(x,y,12);
 pen(30,26,13);pen(35,26,13);
 for(let i=0;i<5;i++)for(let j=-1;j<=1;j++){
   if(i===0&&j!==0||i===4&&j!==0)continue;
   pen(17+j,14+i,j<0?12:j>0?6:i<2?13:12);
 }
 pen(32,20,12);pen(32,21,12);
 const reduced=Uint32Array.from(idx,c=>c<0?0:palette[c]);
 assert.equal(src.filter(Boolean).length,reduced.filter(Boolean).length);
 return reduced;
}
export async function bake({dir,ctx,ImageData,srcPx,pose,arc,silk,sun,mint,stitch,embroidery,pixels,sparkle,effect,wave,ease,u,frac,tau,rand}){
 const {sin,cos,round,floor,abs,min,max}=Math;
 const original=srcPx.slice(),slim=simplify(srcPx);
 const count=a=>new Set(a.filter(Boolean)).size;
 const folder='Assets/Resources/Effects/';
 const template=readFileSync(folder+'EclipseMartenCast.png.meta','utf8');
 function strip(name,size,len,draw){
   const sheet=ctx(size*len,size);
   for(let i=0;i<len;i++){
     const g=ctx(size,size);draw(g,i,i/(len-1));sheet.drawImage(g.canvas,i*size,0);
   }
   const file=folder+'Archmage'+name+'.png';
   writeFileSync(file,sheet.canvas.toBuffer('image/png'));
   if(!existsSync(file+'.meta'))writeFileSync(file+'.meta',template.replace(/^guid: .+$/m,'guid: '+createHash('md5').update('MagicCats/'+file).digest('hex')));
 }
 const comparison=ctx(944,540);
 comparison.fillStyle='#101529';comparison.fillRect(0,0,944,540);
 function title(t,x,y,size,color){
   comparison.textAlign='center';comparison.fillStyle=color;comparison.font=size+'px MC';comparison.fillText(t,x,y)
 }
 for(const [j,data]of [original,slim].entries()){
   const x=240+j*464,m=ctx(64,64);
   m.putImageData(new ImageData(new Uint8ClampedArray(data.buffer),64,64),0,0);
   title((j?'전투용':'원본')+'    /    '+count(data)+'색',x,51,26,j?'#ffda8d':'#dbe6fe');
   comparison.drawImage(m.canvas,x-160,54,320,320);
   comparison.fillStyle='#433d57';comparison.fillRect(x-70,374,140,140);
   comparison.drawImage(m.canvas,x-72,372,144,144);
 }
 writeFileSync(join(dir,'archmage-palette.png'),comparison.canvas.toBuffer('image/png'));
 console.log('Colours',count(original),count(slim));
 srcPx.set(slim);
 const A=arc.c,B=silk.c,G=sun.c;
 // Five sets of four poses. The body has no additive colour baked into its palette.
 strip('Poses',96,20,(g,i)=>{
   const n=i%4,kind=floor(i/4);
   const lift=[0,[.12,.27,.40,.54][n],[.64,.81,.94,1][n],[.61,0,0,0][n],0][kind];
   const slam=kind===3?[.18,.91,.68,.28][n]:0;
   const stun=kind===4?[.67,1,.91,.96][n]:0;
   const body=pose({k:[0,14,30,44][n],lift,slam,stun,B:0,energy:0,burst:0,hurt:0});
   g.drawImage(body.img,0,0);
 });
 strip('Circle',128,16,(g,i)=>{
   const phase=i/16,angle=phase*tau/6;
   effect(g,'rune0',phase,64,87,.9,.86);
   pixels(g,128,128,p=>{
     const r=34;
     p.glow(64,64,45,A[4],.22);
     embroidery(p,64,59,r,24,A,.98,angle);
     for(let j=0;j<6;j++){
       const a=angle+tau*j/6,b=a+tau/3,x=64+r*cos(a),y=59+r*sin(a);
       stitch(p,x,y,64+r*cos(b),59+r*sin(b),A,.76,0,phase);
       sparkle(p,x,y,2,G[8],A[5],.78);
     }
   });
 });
 strip('Break',96,16,(g,i,t)=>{
   const h=wave(t),r=13+27*t;
   pixels(g,96,96,p=>{
     p.glow(48,48,35,G[4],h*.37);
     for(let j=0;j<16;j++){
       const a=j*2.4,d=r+rand(j)*6,x=48+d*cos(a),y=46+d*sin(a)+8*t*t;
       if(j%3===0)sparkle(p,x,y,3,G[7],A[4],h);
       else for(let q=0;q<5;q++)p.dot(x+q*cos(a),y+q*sin(a),A[8-q],h);
     }
   });
 });
 strip('Release',96,16,(g,i,t)=>{
   effect(g,'burst1',.10+.86*t,48,48,.55,(1-t)*.85);
   pixels(g,96,96,p=>{
     const h=wave(t),r=13+26*ease(t);
     for(let j=0;j<9;j++){
       const a=j*tau/9,px=48+cos(a)*r,y=48+sin(a)*r;
       sparkle(p,px,y,3,B[7],B[4],h);
     }
   });
 });
 strip('Wave',96,16,(g,i,t)=>{
   const h=wave(t),len=round(31*ease(u(t,0,.55)));
   pixels(g,96,96,p=>{
     p.glow(48,48,21,B[4],.35*h);
     for(const side of [-1,1]){
       const x=48+side*11,y=31+len;
       stitch(p,x,31,x-side*4,y,B,h,.5,t);
       sparkle(p,x-side*4,y,4,G[8],B[5],h);
     }
   });
 });
 strip('Threads',96,16,(g,i,t)=>{
   const h=1-ease(u(t,.72,1)),len=round(37*ease(u(t,0,.21)));
   pixels(g,96,96,p=>{
     stitch(p,29,15,67,15,G,h,0,t);
     for(const side of [-1,1]){
       const x=48+side*19,y=15+len;
       stitch(p,x,15,x-side*4,y,B,h,2*sin(t*tau),t);
       sparkle(p,x,15,3,G[8],B[5],h);
       sparkle(p,x-side*4,y,2,B[8],B[4],h);
     }
   });
 });
 strip('Stun',96,16,(g,i,t)=>{
    effect(g,'stun',i/16,48,23,.77,.95);
 });
 const study=ctx(960,5*148);study.fillStyle='#383648';study.fillRect(0,0,960,740);
 for(const [j,name]of ['Poses','Circle','Release','Wave','Threads'].entries()){
   const a=await loadImage(folder+'Archmage'+name+'.png');
   for(let ix=0;ix<6;ix++){
     const n=j===0?[0,4,11,13,15,17][ix]:1+ix*2;
     study.drawImage(a,n*a.height,0,a.height,a.height,ix*160,j*148,148,148);
   }
 }
 writeFileSync(join(dir,'mage-study.png'),study.canvas.toBuffer('image/png'));
}
