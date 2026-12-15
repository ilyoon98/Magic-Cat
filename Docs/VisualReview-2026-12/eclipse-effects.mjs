// From project root: node Docs/VisualReview-2026-12/eclipse-effects.mjs <pixelfx> <pixelcore> <out> [contact.png]
// pixelfx 5294518, pixelcore 0.2, @napi-rs/canvas. See pixelfx-LICENSE.txt.
// Every frame is painted from its seed. No actor or background pixels in the game strips.
import { createRequire } from 'node:module';
import { pathToFileURL } from 'node:url';
import { join } from 'node:path';
import { writeFileSync, mkdirSync } from 'node:fs';
import assert from 'node:assert/strict';
const { createCanvas, ImageData }=createRequire(import.meta.url)('@napi-rs/canvas');
const [fxRoot,pcRoot,out,contact]=process.argv.slice(2);
mkdirSync(out,{recursive:true});
const mod=(dir,path)=>import(pathToFileURL(join(dir,path)));
const {createFrame,clearFrame,createFx,composite,painterFor,hex,sparkle,Rng,stockActor}=await mod(fxRoot,'src/core/index.js');
const {bowed,stroke}=await mod(fxRoot,'src/fx/lightning/_lib.js');
const {rampFrom,litRamp,buildPaletteLUT,hexToLinear}=await mod(pcRoot,'assets/engine/gfx/palette.js');
const {PI,sin,cos,abs,max,min,round,floor}=Math, turn=2*PI;
const clamp=x=>max(0,min(1,x));
const canvas=(w,h)=>{const c=createCanvas(w,h).getContext('2d');c.imageSmoothingEnabled=false;return c};
const swatch=anchors=>{
 const ramp=rampFrom(anchors,9);
 const colors=[...ramp,...litRamp(ramp,hexToLinear(anchors[3]),{fill:[.32,.32,.38],steps:13,litClamp:1}),
  ...rampFrom([0x1b132d,0x473755,0x957488],5),0xffffff];
 const palette=ramp.map(n=>'#'+n.toString(16).padStart(6,'0'));
 return {palette,px:palette.map(c=>hex(c)),colors,lut:buildPaletteLUT(colors,{size:32}).data};
};
const silver=swatch([0x132243,0x5775a2,0x95bddc,0xc9e9ff,0xffffff]);
const dusk=swatch([0x130826,0x36135f,0x7518cb,0xba52fc,0xf09cff,0xffefff,0xffffff]);
const dawn=swatch([0x331e3b,0xa45528,0xf09b2b,0xffd654,0xfff696,0xfffce4,0xffffff]);
const spring=swatch([0x113852,0x0f8278,0x38cf9d,0x77ffe0,0xeaffad,0xffffff]);
const astral=process.argv.includes('--astral');
const prefix=astral?'Astral':'Eclipse';
const clips=[];
function strip(name,ink,fly=false){
 const size=fly?64:96,count=fly?8:16,mid=size/2,stack=[];
 const sheet=canvas(size*count,size);
 function paint(fn){
  const frame=createFrame(size,size),rgba=new Uint8ClampedArray(size*size*4),inkpad=canvas(size,size);
  stack.push(i=>{
   clearFrame(frame);fn(painterFor(frame),i,ink.px,mid);
   composite(frame,rgba);inkpad.putImageData(new ImageData(rgba,size,size),0,0);
   sheet.drawImage(inkpad.canvas,0,0);
  });
 }
 // A layer samples the live effect at keyed source times. The draw pass leaves the host sprite to Unity.
 async function layer(path,beats,scale,dx,dy,{pass,alpha=1,light=.42,seed=17,options={}}={}){
  const api=await mod(fxRoot,'src/fx/'+path+'.js');
  const {size:[w,h],origin:[ox,oy]}=api.meta;
  const buffer=new Uint8ClampedArray(w*h*4),frame=createFrame(w,h),src=canvas(w,h);
  const actor=api.meta.actor?{...stockActor(2),pixels:null}:undefined;
  const fx=createFx(api,{x:ox,y:oy,light,palette:ink.palette,seed,actor,...options});
  let time=0;
  stack.push(i=>{
   const u=i*(beats.length-1)/(count-1),j=min(beats.length-2,floor(u));
   const next=beats[j]+(beats[j+1]-beats[j])*(u-j);
   if(next<0||next>=api.meta.duration)return;
   while(next-time>1/60){fx.update(1/60);time+=1/60}
   fx.update(next-time);time=next;
   clearFrame(frame);fx.draw(frame,pass);composite(frame,buffer);
   src.putImageData(new ImageData(buffer,w,h),0,0);
   sheet.globalAlpha=typeof alpha==='function'?alpha(i):alpha;
   sheet.drawImage(src.canvas,round(mid+dx-ox*scale),round(mid+dy-oy*scale),round(w*scale),round(h*scale));
   sheet.globalAlpha=1;
  });
 }
 function finish(){
  for(let i=0;i<count;i++){
   sheet.save();sheet.translate(i*size,0);sheet.beginPath();sheet.rect(0,0,size,size);sheet.clip();
   for(const draw of stack)draw(i);
   sheet.restore();
  }
  const im=sheet.getImageData(0,0,size*count,size),d=im.data;
  const pixels=Array(count).fill(0);
  for(let j=0;j<d.length;j+=4){
   const x=(j/4)%size,y=floor(j/(4*count*size)),f=floor((j/4)/size)%count;
   const a=round(d[j+3]*clamp(min(x,y,size-1-x,size-1-y)/5)*(fly?1:clamp((15-f)/3)));
   if(a<9){d.fill(0,j,j+4);continue}
   const idx=(d[j]>>3)+32*(d[j+1]>>3)+1024*(d[j+2]>>3);
   const color=ink.colors[ink.lut[idx*4]];
   d[j]=color>>16;d[j+1]=(color>>8)&255;d[j+2]=color&255;d[j+3]=a;
   pixels[f]++;
  }
  assert(fly?pixels.every(n=>n>12):pixels[15]===0&&pixels.filter(n=>n>10).length>=5,name+' '+pixels);
  sheet.putImageData(im,0,0);
  writeFileSync(join(out,prefix+name+'.png'),sheet.canvas.toBuffer('image/png'));
  clips.push({name,sheet:sheet.canvas,size,count});
 }
 return {paint,layer,finish};
}
if(astral){
 const {buildAstral}=await import('./astral-effects.mjs');
 await buildAstral({strip,swatch,sparkle});
}else{
// Authored tips read as a silver cleft, a forked violet blade and an eight-point star.
// Tip stays on the gameplay origin throughout the loop, with a short woven wake.
const tips=[
 ['...3.......','...64......','..3754.....','.2577654...','25788888753','.2577654...','..3754.....','...64......','...3.......'],
 ['3................','.53..............','..653............','...74333.........','..363113443......','.46311122235543..','45677777788888875','.46311122235543..','..363113443......','...74333.........','..653............','.53..............','3................'],
 ['.....3.......','.....5.......','..3..6..3....','...45754.....','...57875.....','.356888653...','4678888888754','.356888653...','...57875.....','...45754.....','..3..6..3....','.....5.......','.....3.......']
];
for(const [k,[name,ink]] of [['Silver',silver],['Umbral',dusk],['Ivory',dawn]].entries()){
 const s=strip(name,ink,true);
 s.paint((p,i,C,m)=>{
  const tip=tips[k],a=i*turn/8;
  p.glow(m,m,13+2*cos(a),C[4],.65);
  for(let d=0;d<29;d++){
   const t=1-d/30,x=m-d;
   const wave=(k===1?5:2.6)*sin(a+d*.27)*(1-t*.5);
   p.dot(x,m,C[6],t);
   for(const side of [-1,1])p.dot(x,m+side*wave,C[side<0?5:3],t);
   if((d+i*3)%8===0)p.dot(x,m+7*cos(d*.53+a),C[5],t);
  }
  for(const [y,row] of tip.entries())for(const [x,n] of [...row].entries()){
   if(n!=='.')p.dot(m+x-round(row.length*.65),m+y-floor(tip.length/2),C[+n]);
  }
  if(k===1){
   for(const side of [-1,1]){
    for(let j=0;j<11;j++){
     const t=j/10;
     const x=m-6-j,y=m+side*(5+round(3*sin(t*PI)-2*t+cos(a)*t));
     p.dot(x,y,C[j<5?5:4],1-t*.7);
     if(j<7)p.dot(x,y-side,C[2]);
    }
   }
  }
  if(k===2){
   sparkle(p,m-9,m+4,1.5+cos(a),C[8],C[5]);
   sparkle(p,m-14,m-4,1.5-sin(a),C[7],C[4]);
  }
 });
 s.finish();
}
for(const [name,ink] of [['NightCast',dusk],['DayCast',dawn]]){
 const s=strip(name,ink);
 await s.layer('arcane/rune-circle',[0,.24,.54,.98,1.32],.72,0,14,{alpha:i=>min(1,(i+2)/4)});
 s.paint((p,i,C,m)=>{
  const a=i*turn/24;
  for(let j=0;j<7;j++){
   const t=a+j*turn/7,r=27-i*.38;
   const x=m+cos(t)*r,y=m+13+sin(t)*r*.32-i*1.4;
   p.glow(x,y,9,C[3],.43);
   if(ink===dawn||j%2===0)sparkle(p,x,y,1+j%3,C[7],C[4],.36);
   else {
    p.dot(x-1,y,C[2]);p.line(x,y-3,x,y+2,C[4]);
    p.line(x+1,y-2,x+1,y+1,C[6]);p.dot(x+2,y,C[7]);
   }
  }
 });
 s.finish();
}
{
 const s=strip('MoonBreak',dusk);
 await s.layer('shadow/dark-explosion',[.49,.74,1.22,1.82,2.05,2.7],.349,0,18,{light:.36});
 await s.layer('impacts/hit-spark',[0,.28,.54],.49,0,9,{alpha:.72});
 s.finish();
}
{
 const s=strip('Daymark',dawn);
 s.paint((p,i,C,m)=>{
  const h=m-21-12*(1-clamp(i/6))**3;
  const r=round(3+sin(PI*i/16)*3);
  p.glow(m,h,10,C[4],.4);
  sparkle(p,m,h,r,C[8],C[5],.62);
  for(const d of [-1,1])for(let a=0;a<6;a++){
   p.dot(m+d*(10-a),h+a-2,C[5]);
   p.dot(m+d*(10-a),h+a-1,C[3]);
  }
 });
 s.finish();
}
{
 const s=strip('Chain',dusk);
 s.paint((p,i,C,m)=>{
  const rng=new Rng(237+floor(i/3)),k=1-i/15;
  const link=bowed(rng,m-24,m,m+24,m,3,.19,.14);
  stroke(p,link,k,C,.88,{light:.35,hero:i===1,upTo:clamp(.55+i*.26),a:k});
  if(i>=2&&i<10)sparkle(p,m+24,m,8-i*.6,C[8],C[5],k);
 });
 s.finish();
}
{
 const s=strip('Seal',dawn);
 await s.layer('holy/holy-pillar',[.28,.67,1.28,2.18,2.52,3.3],.254,0,9,{light:.61});
 s.paint((p,i,C,m)=>{
  for(let j=0;j<4;j++){
   const a=j*PI/2+i*.06,r=11+i*.7;
   sparkle(p,m+r*cos(a),m+r*sin(a),1+2*sin(PI*i/16),C[7],C[4],.4);
  }
 });
 s.finish();
}
{
 const s=strip('Smite',dawn);
 await s.layer('holy/smite',[.45,.58,.72,1.09,1.57,2.34],.49,0,10,{light:.58});
 s.finish();
}
{
 const s=strip('Mercy',spring);
 s.paint((p,i,C,m)=>{
  for(const side of [-1,1]){
   const u=i/15;
   const x=m+side*(16+3*sin(turn*u)),y=m+21-52*u;
   if(i>2&&i<14){
    p.glow(x,y,8,C[3],.36);
    sparkle(p,x,y,3,C[6],C[4]);
   }
  }
 });
 await s.layer('holy/heal',[.08,.29,.59,.9,1.12,1.84],.83,0,19,{light:.47});
 s.finish();
}
{
 const s=strip('Grace',dawn);
 s.paint((p,i,C,m)=>{
  for(let j=0;j<3;j++){
   const a=j*turn/3+turn*i/30,r=14+7*sin(i*PI/16);
   sparkle(p,m+cos(a)*r,m+sin(a)*r*.53-i,3,C[7],C[4]);
  }
 });
 await s.layer('holy/feather-burst',[.17,.52,1.25,2.8],.49,0,8,{alpha:.73});
 s.finish();
}
{
 const s=strip('Coronation',dawn);
 await s.layer('holy/feather-burst',[0,.18,.55,1,1.65,2.78],.79,0,-4,{light:.44});
 s.paint((p,i,C,m)=>{
  const q=clamp(i/8),r=33*cos(PI*.5*q);
  for(const side of [-1,1]){
   const col=side===-1?dusk.px:C;
   sparkle(p,m+side*r,m+10-q*39,3+3*q,col[7],col[4]);
  }
 });
 s.finish();
}
// The ground opens at contact. Lateral wall collisions have their own, shorter debris burst.
const granite=swatch([0x180e23,0x4b2a39,0xb45c36,0xf08a32,0xffcc65,0xffecab,0xfffee5]);
{
 const s=strip('Slam',granite);
 s.paint((p,i,C,m)=>{
   const reach=clamp(i/5),power=clamp((14-i)/8);
   for(let j=0;j<9;j++){
     const a=turn*(j+.12)/9,ca=cos(a),sa=sin(a);
     let zig=0;
     for(let l=0;l<39;l++){
       if(l%4===0)zig=round(3*sin(j*14+l*3.92));
       if(l>reach*(31+7*cos(j)))continue;
       const x=round(m+l*ca-zig*sa),y=round(m+7+(l*sa+zig*ca)*.68);
       p.dot(x+1,y+1,C[0],power);p.dot(x,y,C[i<4?6:i<8?3:1],power);
     }
   }
 });
 await s.layer('impacts/ground-slam',[.03,.19,.39,.86,1.25,1.85,2.72],.345,0,7,{light:.36,options:{stone:'#564058'}});
 s.finish();
}
{
 const s=strip('WallCrash',granite);
 await s.layer('impacts/blunt-hit',[.04,.18,.4,.73,1.15,1.72],.64,0,1,{light:.32});
 s.finish();
}
// Forward is +X. The dark border keeps the direction readable on red hatching and brown brick.
{
 const frame=createFrame(48,48),p=painterFor(frame),rgba=new Uint8ClampedArray(48*48*4),tile=canvas(48,48);
 const rows=['0111110000','0165210000','0017651000','0001765100','0000176510','0000017651','0000176510','0001765100','0017651000','0165210000','0111110000'];
 for(const x of [9,20])rows.forEach((line,y)=>[...line].forEach((n,j)=>{
   if(+n)p.dot(x+j,18+y,granite.px[n]);
 }));
 for(const y of [10,36])for(let k=0;k<7;k++){
   p.dot(30+k,y+(y<24?k:-k),granite.px[1]);
   p.dot(30+k,y+(y<24?k+1:-k-1),granite.px[6]);
 }
 composite(frame,rgba);tile.putImageData(new ImageData(rgba,48,48),0,0);
 writeFileSync(join(out,'EclipseWallRoute.png'),tile.canvas.toBuffer('image/png'));
}
}
if(contact){
 const page=canvas(100+96*8,clips.length*96);
 for(const [j,{name,sheet,size,count}] of clips.entries()){
  page.fillStyle='#182036';page.fillRect(0,j*96,100,96);page.fillStyle='#ffffff';page.font='14px Arial';page.fillText(name,8,j*96+52);
  for(let i=0;i<8;i++){
   const x=100+i*96,y=j*96;
   page.fillStyle=i%2?'#384451':'#2d3949';page.fillRect(x,y,96,96);
   page.drawImage(sheet,i*count/8*size,0,size,size,x+48-size/2,y+48-size/2,size,size);
  }
 }
 writeFileSync(contact,page.canvas.toBuffer('image/png'));
}
