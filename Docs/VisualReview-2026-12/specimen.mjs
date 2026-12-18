// Run from project root: node Docs/VisualReview-2026-12/specimen.mjs <pixelfx> <pixelcore> <out> study|all|unity
// Review only. The 2 turn cooldown is edited down to 2 cuts. Hit on frame 30.
import {createRequire} from 'node:module';
import {mkdirSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {pathToFileURL} from 'node:url';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import assert from 'node:assert/strict';
const {createCanvas,loadImage,ImageData,GlobalFonts}=createRequire(import.meta.url)('@napi-rs/canvas');
const [fxRoot,pc,out,mode='study']=process.argv.slice(2);
mkdirSync(out,{recursive:true});
const moduleAt=(root,file)=>import(pathToFileURL(join(root,file)));
const {createFrame,painterFor,hex,composite,createFx,clearFrame,sparkle:glint,crystal,flare,band}=await moduleAt(fxRoot,'src/core/index.js');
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
 const lib=await moduleAt(fxRoot,'src/fx/'+file+'.js'),{size:[w,h],origin:[x,y],duration}=lib.meta;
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

const H=144,W=192,X=96,Y=72,N=144,hit=30;
const honey=swatch([0x401b42,0x8d373d,0xed7536,0xffcf66,0xffffed]);
const ice=swatch([0x171039,0x342087,0x366dda,0x56eeff,0xf4ffff]);
const iris=swatch([0x140928,0x391367,0x9e31d8,0xff80cb,0xffefe7]);
const blue=swatch([0x1c103d,0x4326ac,0x7b68ff,0x83e0ff,0xfffaff]);
const asset=s=>loadImage('Assets/Resources/'+s+'.png');
const [trap,fore,idle,hurt,bg]=await Promise.all(['FloorObjects/Stage3/Trap_Stage3_Cycle','FloorObjects/Stage3/Trap_Stage3_Foreground','Effects/StarlightOwlIdle','Effects/StarlightOwlHurt','Stage/Shared/Arena3'].map(asset));
for(const [sheet,n] of [[trap,10],[fore,11],[idle,12],[hurt,1]])assert.equal(sheet.width,sheet.height*n);
await prepare('wheel','arcane/rune-circle',honey,32);
await prepare('void','shadow/black-hole',iris,30,-70);
const frame=(g,s,i,x,y,size=s.height)=>g.drawImage(s,i*s.height,0,s.height,s.height,round(x-size/2),round(y-size/2),size,size);
const fx=(g,fn)=>pixels(g,W,H,fn);
const outC=x=>1-(1-sat(x))**3;
const fade=(t,a,b,c,d)=>outC(u(t,a,b))*(1-ease(u(t,c,d)));
const glow=(p,x,y,n,c,k=.42)=>glint(p,x,y,round(n),c[8],c[5],k);
function flecks(p,t,P,kind){
 for(let j=0;j<26;j++){
   const f=u(t,6+rand(j)*5,19+rand(j,2)*9);
   if(f===0||f===1)continue;
   const a=j*2.4,d=(15+rand(j,1)*29)*outC(f)+7;
   const x=X+cos(a)*d,y=Y+5+sin(a)*d*.81-f*23+f*f*(kind===1?36:11);
   const b=1-f;
   if(kind===1&&j%3===1)crystal(p,x,y,8*b,4*b,5*b*cos(a),P.c,{a:b,glint:f});
   else if(j%4===0)glow(p,x,y,b*4,P.c,b*.35);
   else p.dot(x,y,P.c[round(3+5*b)],min(1,b*2));
 }
}
// A. Pull the four clasps of the butterfly case together with a chain of stars.
function clasp(g,t,front){
 const c=honey.c, e=fade(t,0,4,13,24),a=outC(t/7),b=ease(u(t,11,23));
 if(!front)effect(g,'wheel',t/28,X,Y+16,.86*e,e);
 fx(g,p=>{
   if(!front){
     p.glow(X,Y+10,50,c[5],.52*e);
     band(p,X,Y,41-9*a-9*b,.92,2,.83*e,c);
     for(let i=0;i<12;i++){
       const an=i*tau/12+t*.037,r=41-9*a-9*b;
       const x=X+cos(an)*r,y=Y+sin(an)*r*.92;
       glow(p,x,y,(i%3===0?4:2)*e,c);
     }
     return;
   }
   for(const side of [-1,1]){
     const points=[[0,-34],[15,-21],[33,-26],[30,-14],[22,1],[29,13],[20,23],[9,19],[0,10]];
     const pts=points.map(([x,y],j)=>[X+side*(x+(1-a)*12)*(1-.41*b),Y+y+5*(1-a)+3*b+sin(t*.22+j)*.6]);
     const n=outC(t/6)*8;
     for(let i=0;i<n;i++){
       const [x,y]=pts[i],[xx,yy]=pts[i+1],q=min(n-i,1);
       p.line(x,y,x+(xx-x)*q,y+(yy-y)*q,c[6],e);
       if(i>0)glow(p,x,y,(i%2?2:4)*e,c);
     }
     if(t<19){
       const h=fade(t,2,7,11,17),off=(1-h)*22, x=X+side*(24+off);
       p.line(x,Y+19,X-side*(24-off),Y+1,c[4],h);
       p.line(x,Y+18,X-side*(24-off),Y,c[7],h);
       glow(p,x,Y+18,4*h,c);
     }
   }
   const snap=fade(t,3,7,8,15);
   flare(p,X,Y+9,14*snap,snap,c);p.glow(X,Y+9,18,c[6],snap*.83);
   flecks(p,t,honey,0);
 });
}
// B. Back spires, side facets, then a transparent front prism with a moving highlight.
function prism(g,t,front,palette=ice){
 const c=palette.c,e=fade(t,0,4,13,23);
 fx(g,p=>{
   if(!front){
     p.glow(X,Y,47,palette.lit[6],.75*e);
     band(p,X,Y+16,28*e,.41,3,e,c);
   }
   for(const s of [-1,1])for(const [j,[dx,h,w,lean,delay]] of
     (front?[[22,45,14,6,1],[15,25,13,-4,3],[6,16,10,1,4]]:[[9,56,20,5,0],[19,42,21,11,2],[25,29,12,12,3]]).entries()){
     const offset=delay+(s===1?0:1),v=fade(t,offset,offset+5,13+j,21+j),z=Y+(front?24-j:12);
     const x=X+s*dx;
     crystal(p,x,z,h*v,w*(.48+.52*v),s*lean*v,c,{a:min(1,2*v),glint:u(t,5,14),white:t===offset+2});
     if(v>.65)glow(p,x+s*lean*v,z-h*v,3*wave(u(t,offset+1,16)),c);
   }
   if(!front)return;
   const cut=fade(t,4,8,14,21);
   if(cut>0){
     for(let i=-16;i<=16;i++){
       const top=Y-34+abs(i)*1.1,bot=Y+21-abs(i)*.58;
       for(let y=round(top);y<bot;y++){
          if(palette!==ice && abs(i)<13 && y>Y-15 && y<Y+4)continue;
          const lit=abs(y-i*.72-(Y-43+5*(t-4)))<1.6;
          if(abs(i)===16||y===round(top)||lit)p.dot(X+i,y,c[lit?8:6],cut*(lit?.9:.8));
          else if(y>Y+1||y<Y-15)p.dot(X+i,y,c[i<0?5:3],.24*cut);
       }
     }
     glow(p,X,Y-34,5*cut,c);
   }
   flecks(p,t,palette,1);
 });
}
// C. A bent accretion disk and inward streamers collapse into a single stellar flash.
function lens(g,t,front){
 const c=iris.c, q=outC(u(t,0,4))*(1-ease(u(t,5,13)));
 if(!front&&q>0)effect(g,'void',t/28,X,Y,.8*q,1);
 fx(g,p=>{
   if(!front){p.glow(X,Y,46,c[4],.63*q);return}
   if(q>0){
     for(let i=0;i<96;i++){
       const a=PI*i/96,hot=sin(a*5-t*.77),dx=cos(a)*36*q,dy=sin(a)*12*q;
       const x=X+dx,y=Y+dy-dx*.29+2;
       p.dot(x,y,c[round(6+hot)],q);
       if(hot>0)p.dot(x,y+1,c[5],q*.8);
       if(i%27===0)glow(p,x,y,3*q,c);
     }
   }
   for(let j=0;j<16;j++){
     const f=u(t,rand(j)*4,11+rand(j,1)*4),r=2+43*(1-f*f);
     if(f===0||f===1)continue;
     const theta=2.4*j+f*3.8,age=sin(PI*f);
     for(let i=0;i<19;i++){
        const a=theta-i*.036,d=r+i*.24,x=X+cos(a)*d,y=Y+sin(a)*d*(j%3?.68:.37)-cos(a)*d*.28;
        p.dot(x,y,(j%3?iris:blue).c[round(7-i*.23)],age*(1-i/20));
        if(i===0&&j%2===1)glow(p,x,y,3*age,j%3?c:blue.c);
     }
   }
   for(let j=0;j<5;j++)for(let i=0;i<82;i++){
     const f=i/82,a=t*.31+f*2.7+j*tau/5,r=(6+30*f)*q,x=X+cos(a)*r,y=Y+sin(a)*r*.74-.28*cos(a)*r;
     if(q>0&&sin(a)>-.12)p.dot(x,y,c[round(8-4*f)],q);
   }
   const flash=fade(t,8,12,13,19);
   if(flash>0){
     p.glow(X,Y,33,c[6],.85*flash);
     flare(p,X,Y+6,44*flash,flash,c);
     glow(p,X,Y+6,8*flash,c);
   }
   const ring=outC(u(t,12,22));
   if(ring>0&&ring<1)band(p,X,Y,ring*37,.67,1,1-ring,blue.c);
   if(t>12)flecks(p,(t-12)*1.48+6,iris,2);
 });
}
const palettes=[honey,ice,iris],names=['별자리 포획','수정 봉인','별빛 압축'];
function scene(kind,n){
 const g=ctx(W,H),t=n-hit,re=n-114;
 const ix=t<0||re>=8?0:t<8?1+floor(t*5/8):re<0?6:min(9,7+floor(re*3/8));
 const fn=[clasp,prism,lens][kind];
 frame(g,trap,ix,X,Y,60);
 if(t>=0&&t<28)fn(g,t,false);
 if(re>=0&&re<23){
   const P=palettes[kind],s=fade(re,0,5,8,22);
   fx(g,p=>{
     p.glow(X,Y,31,P.c[5],.39*s);
     for(let i=0;i<4;i++){
       const a=i*PI/2+tau*ease(u(re,0,9))*.25,r=26+9*(1-outC(re/8));
       glow(p,X+cos(a)*r,Y+sin(a)*r,s*4,P.c);
     }
   });
 }
 const x=X+round(64*(1-ease(u(n,17,30))-ease(u(n,59,73))));
 const bump=t>=0&&t<9?[0,-2,-2,-2,-3,-2,-1,-1,0][t]:0;
 const y=Y+round(bump-6*wave(u(n,17,30))-4*wave(u(n,59,73)));
 const hurtNow=t>=0&&t<7;
 frame(g,hurtNow?hurt:idle,hurtNow?0:floor(n/3)%12,x,y);
 if(t>=0&&t<28)fn(g,t,true);
 if(ix===6){
   // Keep the hourglass outside the health bar until the bird leaves the tile.
   const lift=round(10*(1-ease(u(n,63,71))));
   const src=(n>=94?10:6)*96;
   g.drawImage(fore,src,0,96,72,X-40,Y-40,80,60);
   g.drawImage(fore,src,72,96,24,X-40,Y+20+lift,80,20);
 }else if(ix>=7)frame(g,fore,ix,X,Y,80);
 const hp=n>=hit?2:3;
 g.fillStyle='#25172d';g.fillRect(x-25,y+22,50,8);
 for(let j=0;j<3;j++){
   g.fillStyle=j<hp?'#dfad61':t<6?'#fc655e':'#55445b';
   g.fillRect(x-24+j*16,y+23,15,6);
   g.fillStyle=j<hp?'#ffdc8b':'#806077';g.fillRect(x-24+j*16,y+23,15,1);
 }
 if(t>=0&&t<23){
   const y=Y-37-round(18*outC(t/17));
   g.globalAlpha=min(1,(23-t)/5);
   for(const d of [1,0]){
     g.fillStyle=d?'#36172c':'#fff1cc';
     for(const [x0,y0,w,h] of [[-9,-6,8,2],[4,-11,3,10],[2,-10,2,2],[1,-2,9,2]])
       g.fillRect(X+x0-d,y+y0-d,w+2*d,h+2*d);
   }
   g.globalAlpha=1;
 }
 return g.canvas;
}
function tile(g){
 g.fillStyle='#222033';g.fillRect(0,0,W,H);
 for(let j=-1;j<=1;j++)for(let i=-1;i<=1;i++){
    g.fillStyle=i===0&&j===0?'#464058':'#3e394d';g.fillRect(X+i*64-32,Y+j*64-32,63,63);
 }
}
function study(){
 const ticks=[2,5,8,10,13,16,21,89],q=ctx(8*W,H*3);
 for(let k=0;k<3;k++)for(const [i,n]of ticks.entries()){
   q.save();q.translate(W*i,H*k);tile(q);q.drawImage(scene(k,hit+n),0,0);q.restore();
 }
 writeFileSync(join(out,'specimen-study.png'),q.canvas.toBuffer('image/png'));
}
if(mode==='unity'){
 const {exportSeal}=await import('./specimen-unity.mjs');
 exportSeal({out,ctx,frame,idle,hurt,trap,fore,clasp,prism,swatch,fx,glow,honey,X,Y,W,H});
}else study();
const tones=['#ffce75','#81e8ff','#ff9fee'];
const atlasPos=n=>[n%12*W,floor(n/12)*H];
function pack(k){
 const atlas=ctx(W*12,H*12);
 for(let n=0;n<N;n++){
   const [x,y]=atlasPos(n);
   atlas.drawImage(scene(k,n),x,y);
 }
 const name='specimen-'+('ABC'[k])+'.png';
 writeFileSync(join(out,name),atlas.canvas.toBuffer('image/png'));
 return atlas;
}
function title(g,words,x,y,size,col,align='center'){
 g.textAlign=align;g.font=size+'px MC';g.fillStyle=col;g.fillText(words,x,y);
}
function montage(atlases,scale){
 const w=640*scale,h=244*scale,base=ctx(w,h);
 base.drawImage(bg,0,0,w,h);base.fillStyle='#0d1027de';base.fillRect(0,0,w,h);
 const S=(x)=>x*scale;
 const stamp=(words,x,y,size,col,align)=>title(base,words,S(x),S(y),S(size),col,align);
 stamp('별빛 성채    /    표본 포획진',20,22,11,'#f4edd8','left');
 stamp('시계 부엉이     HP  3  →  2',620,22,9,'#cfdaed','right');
 const field=ctx(W,H);tile(field);
 for(let k=0;k<3;k++){
   const x=20+204*k;
   base.fillStyle='#11162de8';base.fillRect(S(x-1),S(32),S(194),S(172));
   base.fillStyle=tones[k];base.fillRect(S(x),S(32),S(192),S(1));
   stamp('ABC'[k]+'     '+names[k],x+96,50,11,tones[k]);
   base.drawImage(field.canvas,S(x),S(58),S(W),S(H));
 }
 const cuts=[0,30,74,94,114,144],steps=['접근','착지  ·  피해 1','재사용까지 2턴','1턴','재장전'];
 const view=ctx(w,h);
 return n=>{
   view.drawImage(base.canvas,0,0);
   for(let k=0;k<3;k++)
     view.drawImage(atlases[k].canvas,...atlasPos(n),W,H,S(20+204*k),S(58),S(W),S(H));
   for(let j=0;j<5;j++){
     const x=20+122*j,on=n>=cuts[j]&&n<cuts[j+1];
     view.fillStyle='#48516d';view.fillRect(S(x),S(214),S(112),S(1));
     view.fillStyle='#ffe0a2';view.fillRect(S(x),S(214),round(S(112)*u(n+1,cuts[j],cuts[j+1])),S(1));
     title(view,steps[j],S(x+56),S(232),S(9),on?'#ffd480':'#9caacc');
   }
   return view;
 }
}
async function encode(atlases,isGif){
 const scale=isGif?2:3,render=montage(atlases,scale);
 const params=isGif?['-filter_complex','split[v][p];[p]palettegen=max_colors=240[pal];[v][pal]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle','-loop','0']:
   ['-an','-c:v','libx264','-crf','14','-threads','4','-preset','veryfast','-pix_fmt','yuv420p','-g','15','-movflags','+faststart'];
 const file=join(out,'specimen-ABC.'+(isGif?'gif':'mp4'));
 const enc=spawn(process.env.FFMPEG||'ffmpeg',['-v','error','-y','-f','rawvideo','-pixel_format','rgba','-video_size',640*scale+'x'+244*scale,'-framerate',isGif?'15':'30','-i','-',...params,file],{stdio:['pipe','inherit','inherit']});
 const finished=once(enc,'close');
 for(let n=0;n<N;n+=isGif&&(n<28||n>57)?2:1){
   const v=render(n);
   if(!enc.stdin.write(Buffer.from(v.getImageData(0,0,v.canvas.width,v.canvas.height).data)))await once(enc.stdin,'drain');
 }
 enc.stdin.end();assert.equal((await finished)[0],0);
}
if(mode==='all'){
 const atlases=[0,1,2].map(pack);
 for(let n of [0,19,30,36,38,42,75,98,119]){
   const page=montage(atlases,2)(n);
   writeFileSync(join(out,'specimen-'+n+'.png'),page.canvas.toBuffer('image/png'));
 }
 await encode(atlases,true);await encode(atlases,false);
}
