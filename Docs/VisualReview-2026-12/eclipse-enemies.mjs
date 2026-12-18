// node Docs/VisualReview-2026-12/eclipse-enemies.mjs <pixelfx> <pixelcore> <out> [review.png]
// Unity takes wind-up, contact and recovery from a horizontal strip at the board's native grid.
// All coordinates below are local pixels in the original 64x64 board art. No portrait data.
import {createRequire} from 'node:module';
import {pathToFileURL} from 'node:url';
import {join} from 'node:path';
import {mkdirSync,writeFileSync} from 'node:fs';
import assert from 'node:assert/strict';
const {createCanvas,loadImage,ImageData}=createRequire(import.meta.url)('@napi-rs/canvas');
const [fxRoot,pcRoot,out,review]=process.argv.slice(2);
mkdirSync(out,{recursive:true});
const mod=(root,path)=>import(pathToFileURL(join(root,path)));
const {createFrame,clearFrame,painterFor,composite,createFx,hex,sparkle}=await mod(fxRoot,'src/core/index.js');
const {rampFrom,litRamp,hexToLinear}=await mod(pcRoot,'assets/engine/gfx/palette.js');
const {min,max,floor,round,abs,cos,sin,hypot,PI}=Math;
const clamp=x=>max(0,min(1,x));
const ctx=(w,h)=>{const c=createCanvas(w,h).getContext('2d');c.imageSmoothingEnabled=false;return c};
const pad=ctx(64,64),board=ctx(96*9,96*3);
const smooth=(lo,hi,x)=>clamp((x-lo)/(hi-lo));
const rand=(i,j)=>{const v=sin(i*11.234+j*73.331)*91253.31;return v-floor(v)};
const rgb=n=>'#'+n.toString(16).padStart(6,'0');
function ink(anchors){
 const stops=rampFrom(anchors,9);
 const lit=litRamp(stops,hexToLinear(anchors[3]),{fill:[.3,.27,.37],steps:9,litClamp:1});
 return {stops,palette:stops.map(rgb),dots:stops.map(n=>hex(rgb(n))),lit};
}
const monsters=[
 ['Eye','Eyeball_Stage2',ink([0x1b0d28,0x671552,0xcf317b,0xff7478,0xffdf9f,0xfffee6]),'impacts/hit-spark'],
 ['Claw','ShadowHand_Stage2',ink([0x120820,0x3b186c,0x7646c1,0xa684ff,0xe7dcff,0xffffff]),'shadow/dark-explosion'],
 ['Marten','EclipseMarten',ink([0x200f2e,0x703971,0xbf71b3,0xff979f,0xffd68f,0xfffee6]),'holy/feather-burst']
];
function raster(size,fn){
 const frame=createFrame(size,size),buf=new Uint8ClampedArray(4*size*size);
 fn(painterFor(frame));composite(frame,buf);
 const c=ctx(size,size);c.putImageData(new ImageData(buf,size,size),0,0);return c.canvas;
}
function sample(source,x,y){
 if(x<0||x>=64||y<0||y>=64)return 0;
 return source[x+y*64];
}
// Repaint articulated parts, looking up exact texels around the hand and tail joints.
function joint(src,dst,inPart,px,py,theta,dx=0,dy=0){
 const ca=cos(theta),sa=sin(theta);
 for(let y=0;y<64;y++)for(let x=0;x<64;x++){
   const u=x-px-dx,v=y-py-dy,a=round(px+ca*u+sa*v),b=round(py-sa*u+ca*v);
   if(!inPart(a,b))continue;
   const c=sample(src,a,b);if(c>>>24)dst[x+y*64]=c;
 }
}
function eye(src,dst,key){
 const shift=[1,3,1,2][key];
 for(let y=0;y<64;y++)for(let x=0;x<64;x++){
   const u=x-26,v=y-32,iris=hypot(u,v);
   let c=src[x+y*64];
   if(!(c>>>24))continue;
   // Fold the maroon upper lid down, preserving the original rim and horns.
   const d=abs(x-27),arch=25+floor(d*.43);
   const seam=(key===3?37:33)-floor(d*d*.039);
   if(key>=2&&x>=18&&x<=38&&y>=arch&&y<=seam+1){
     const shades=[0xff2b0b21,0xff421639,0xff59204e,0xff742b68,0xffa651a0];
     const tone=round(clamp(.91-.055*d-.064*(y-arch)+.15*sin(x*.63))*4);
     c=y===seam?shades[0]:y===seam+1?shades[1]:shades[tone];
     if(y===seam-1&&d<4)c=shades[3];
   }else if(iris<6&&key<2){
     const index=key===0?(iris<2.5?0:iris<3?7:iris<5?4:2):(iris<3?8:iris<5?6:3);
     const n=monsters[0][2].stops[index];
     c=0xff000000|((n&255)<<16)|(n&0xff00)|(n>>16);
   }
   dst[x+shift+(y-(key===0?2:0))*64]=c;
 }
}
function claw(src,dst,k){
 // Four articulated fingers, a thumb and the smoke tether. Keep the knuckles attached.
 const finger=(x,y)=>{
   if(x<19&&y>=35)return 0;
   if(x<24&&y<36)return 1;
   if(x>=20&&x<32&&y<34)return 2;
   if(x>=32&&x<=40&&y>=24&&y<=34)return 3;
   if(x>=30&&y>=43&&x+y>=78)return 4;
   return -1;
 };
 const angles=[[-.24,-.19,-.14,.14,-.24],[-.58,-.58,-.52,-.54,.35],
   [-.22,-.31,-.26,-.34,.18],[.18,.27,.33,.45,-.2]][k];
 const dx=[2,-4,-1,2][k],dy=[-4,2,3,1][k];
 const bases=[[19,39],[23,35],[28,34],[35,34],[38,43]];
 joint(src,dst,(x,y)=>finger(x,y)<0,30,36,0,dx,dy);
 for(let i=3;i>=0;i--){
   const [x,y]=bases[i];
   joint(src,dst,(u,v)=>finger(u,v)===i||hypot(u-x,v-y)<=3,x,y,angles[i],dx,dy);
 }
 joint(src,dst,(x,y)=>finger(x,y)===4||hypot(x-37,y-43)<4,37,43,angles[4],dx,dy);
}
function marten(src,dst,k){
 const tail=(x,y)=>y<=28||(y<=34&&x>=42);
 const head=(x,y)=>x<31&&y>=32&&y<=49;
 const paw=(x,y)=>x<=19&&y>=48;
 const dx=[2,-4,-2,2][k],dy=[3,-4,2,0][k];
 joint(src,dst,tail,44,33,[.24,-.19,.12,.34][k],dx,dy);
 joint(src,dst,(x,y)=>!tail(x,y)&&!head(x,y)&&!paw(x,y)||hypot(x-43,y-34)<4,36,42,[.0,.14,-.06,-.09][k],dx,dy);
 joint(src,dst,(x,y)=>paw(x,y)||hypot(x-17,y-48)<3,17,48,[.47,.54,-.2,-.2][k],dx,dy);
 joint(src,dst,(x,y)=>head(x,y)||hypot(x-29,y-45)<5,29,42,[-.09,.12,-.03,.12][k],dx,dy);
}
// A second pass beneath the hand. The fingers lift cleanly out of their wavering reflection.
const smoke=monsters[1][2],inkpad=ctx(64,64);
inkpad.drawImage(await loadImage('Assets/Resources/Units/Stage2/ShadowHand_Stage2.png'),0,0);
const imprint=inkpad.getImageData(0,0,64,64).data;
save('ClawRise',Array.from({length:16},(_,k)=>raster(96,p=>{
 const C=smoke.dots,t=k/15,fade=clamp((1-t)*2.7),wave=sin(PI*t);
 for(let y=11;y<54;y++)for(let x=6;x<58;x++){
   if(!imprint[4*(x+y*64)+3])continue;
   const i=48+(x-31)*(.47+.74*wave)+sin(y*.27-t*6)*1.9,j=65+(y-36)*.29+sin(x*.33+t*6)*.9;
   p.dot(i,j,C[y<22?2:0],fade*.86);
 }
 for(let n=0;n<19;n++){
   const a=n*2.399,u=rand(n,77),s=smooth(u*.4,1,t),x=48+cos(a)*(12+11*u)+4*sin(a+6*s);
   const y=66+sin(a)*5-s*(8+29*u);
   for(let j=0;j<7;j++)p.dot(x+sin(j*.54+a)*1.6,y+j,C[j>2?1:4],fade*wave*(1-j/8));
   p.dot(x,y,C[7],fade*wave);
 }
})));
function accents(p,id,k,C){
 if(k===3){
   const [x,y]=[[26,34],[26,38],[22,44]][id];
   for(let n=0;n<4;n++)for(let i=0;i<4;i++)p.dot(x-11+n*7-i,y-4-(n%2)*8-i,C[6-i]);
   sparkle(p,x-4,y,2,C[8],C[5]);return;
 }
 if(id===0){
   const x=[27,29,27][k],y=k===0?30:32;
   if(k===0)for(let i=0;i<9;i++){
     const a=i*.698,d=11+i%3;
     for(let l=0;l<4;l++)p.dot(x+cos(a)*(d+l),y+sin(a)*(d+l),C[7-l],.82);
   }
   // The in-game ray already points to the target, including vertical attacks.
   if(k===0)sparkle(p,x-3,y-3,1.5,C[8],C[5]);
   if(k===1)sparkle(p,x,y,9,C[8],C[5]);
 }else if(id===1){
   if(k===0)for(const [x,y] of [[13,36],[17,26],[25,18],[39,24]])sparkle(p,x,y,1.5,C[8],C[5],.72);
   if(k===1)for(let n=0;n<3;n++){
     for(let j=0;j<=21;j++){
       const x=6+6*n+floor(.038*(21-j)**2),y=18+j+n*3;
       p.dot(x+1,y,C[4]);p.dot(x,y,C[7],min(1,(j+1)*.16));
       if(j>7&&j<18)p.dot(x-1,y,C[8]);
     }
   }
   sparkle(p,[29,23,26][k],[36,42,43][k],k===1?4:2,C[8],C[5]);
 }else{
   // Interlocked cream and lilac trails only follow the tail tip.
   if(k!==0)for(let j=0;j<58;j++){
     const a=3.09+j*.030,x=32+cos(a)*[0,27,24][k],y=31+sin(a)*[0,26,21][k];
     const alpha=clamp((58-j)*.05)*(k===2?.58:1);
     p.dot(x,y,C[7],alpha);p.dot(x+1,y+1,C[5],alpha);
     if(j>4&&j<21)p.dot(x-1,y-1,C[8],alpha);
   }
   sparkle(p,[20,11,15][k],[21,29,25][k],k===1?5:2,C[8],C[5]);
   if(k===0)sparkle(p,25,47,1.5,C[8],C[6]);
 }
}
function pose(src,id,k,colors){
 const pixels=new Uint32Array(4096);
 [eye,claw,marten][id](src,pixels,k);
 const c=ctx(64,64);
 c.putImageData(new ImageData(new Uint8ClampedArray(pixels.buffer),64,64),0,0);
 c.drawImage(raster(64,p=>accents(p,id,k,colors.dots)),0,0);
 return c.canvas;
}
async function burst(path,colors,id){
 const api=await mod(fxRoot,'src/fx/'+path+'.js');
 const {size:[w,h],origin:[x,y]}=api.meta;
 const fx=createFx(api,{x,y,light:.33,palette:colors.palette,seed:154+id});
 const frame=createFrame(w,h),data=new Uint8ClampedArray(w*h*4),c=ctx(w,h);
 let t=0;
 return (dst,i)=>{
   const target=api.meta.duration*[.78,.84,.92][id]*(i+1)/12;
   while(target-t>1/60){fx.update(1/60);t+=1/60}
   fx.update(target-t);t=target;
   clearFrame(frame);fx.draw(frame);composite(frame,data);
   c.putImageData(new ImageData(data,w,h),0,0);
   const s=[.48,.29,.48][id];
   dst.globalAlpha=[.85,.69,.83][id]*clamp((11-i)/4);
   dst.drawImage(c.canvas,round(46-s*x),round([47,64,51][id]-s*y),round(w*s),round(h*s));
   dst.globalAlpha=1;
 };
}
// The iris bursts outwards, fingers retreat into the floor, and the tail unravels from the feet.
function disperse(src,id,colors,i,draw){
 const c=ctx(96,96),buf=new Uint32Array(96*96),t=i/11;
 const C=colors.dots;
 const fx=raster(96,p=>{
   for(let y=0;y<64;y++)for(let x=0;x<64;x++){
     const a=src[x+64*y];if(!(a>>>24))continue;
     const u=floor(x/3),v=floor(y/3),noise=rand(u,v),r=hypot(x-28,y-32);
     const edge=[r/34,(y-8)/58,(58-y)/52][id]*.33+noise*.21+.024;
     const progress=t-edge;
     let ax=x+16,ay=y+16;
     if(id===1)ay+=round(17*t+30*t*t);
     if(id===2){ay-=round(11*t);ax+=round(7*t)}
     if(progress<0){
       if(progress>-.095&&i>0){
         const v=colors.lit[round(3+4*noise)];
         buf[ax+ay*96]=0xff000000|((v&255)<<16)|(v&0xff00)|(v>>16);
       }else buf[ax+ay*96]=a;
     }else if(progress<.39&&noise>.18){
       const s=progress*2.5,angle=Math.atan2(v-10,u-9)+noise*.32;
       const vx=[cos(angle)*(8+16*noise),sin(u*4+v+3*t)*6,6+15*noise][id];
       const vy=[sin(angle)*13-9+17*s,7,-19*noise-7][id];
       p.dot(ax+vx*s,ay+vy*s,C[round(7-5*s)],1-s);
     }
   }
   for(let m=0;m<19;m++){
     const state=clamp(1.4*t-.35*rand(m,1));
     if(!state||state>=1)continue;
     const a=m*2.399,d=rand(m,3)*21+11;
     const x=48+[cos(a)*d*(.24+state),cos(a)*d,cos(a+state)*20+state*17][id];
     const y=[47+sin(a)*d*state,43+21*state+sin(a)*9,59-d*state+sin(a)*19][id];
     sparkle(p,x,y,(1-state)*(m%3+1),C[7],C[4],1-state);
   }
 });
 c.putImageData(new ImageData(new Uint8ClampedArray(buf.buffer),96,96),0,0);
 c.drawImage(fx,0,0);draw(c,i);
 const im=c.getImageData(0,0,96,96);
 for(let k=0;k<96*96;k++){
   const x=k%96,y=floor(k/96);
   im.data[4*k+3]*=clamp(min(x,y,95-x,95-y)/4)*clamp((11-i)/2);
 }
 c.putImageData(im,0,0);return c.canvas;
}
function save(name,frames){
 const sz=frames[0].width,c=ctx(sz*frames.length,sz);
 frames.forEach((fr,n)=>{assert.equal(fr.width,fr.height);c.drawImage(fr,n*sz,0)});
 writeFileSync(join(out,'Eclipse'+name+'.png'),c.canvas.toBuffer('image/png'));
}
for(const [id,[name,path,colors,effect]] of monsters.entries()){
 const img=await loadImage('Assets/Resources/Units/Stage2/'+path+'.png');
 assert.equal(img.width,64);assert.equal(img.height,64);
 pad.clearRect(0,0,64,64);pad.drawImage(img,0,0);
 const src=new Uint32Array(pad.getImageData(0,0,64,64).data.buffer);
 const poses=[0,1,2,3].map(k=>pose(src,id,k,colors));
 const hurt=ctx(64,64);hurt.drawImage(poses[3],0,0);
 const deathSrc=new Uint32Array(hurt.getImageData(0,0,64,64).data.buffer);
 const draw=await burst(effect,colors,id);
 const death=Array.from({length:12},(_,i)=>disperse(deathSrc,id,colors,i,draw));
 save(name+'Cast',poses.slice(0,3));save(name+'Hurt',poses.slice(3));save(name+'Vanish',death);
 [img,...poses,...[2,4,6,8].map(n=>death[n])].forEach((f,n)=>{
   board.fillStyle=(n+id)%2?'#344354':'#293544';board.fillRect(n*96,id*96,96,96);
   board.drawImage(f,n*96+(96-f.width)/2,id*96+(96-f.height)/2);
 });
}
if(review){
 const c=ctx(1728,576);c.drawImage(board.canvas,0,0,1728,576);
 writeFileSync(review,c.canvas.toBuffer('image/png'));
}
