// From the project root, node starlight-trio.mjs <pixelfx> <pixelcore> <output dir> [checks|study|A|B|C|board|summon|unity].
// The source is the same board art selected by EnemySpawnManager and UnitSpriteCache.
import {createRequire} from 'node:module';
import {createHash} from 'node:crypto';
import {writeFileSync,mkdirSync,readFileSync,existsSync} from 'node:fs';
import {join} from 'node:path';
import {pathToFileURL} from 'node:url';
import {spawn,spawnSync} from 'node:child_process';
import {once} from 'node:events';
import assert from 'node:assert/strict';
const {createCanvas,ImageData,loadImage,GlobalFonts}=createRequire(import.meta.url)('@napi-rs/canvas');
const [fx,pc,dir,mode='checks']=process.argv.slice(2);
mkdirSync(dir,{recursive:true});
const mod=(p,f)=>import(pathToFileURL(join(p,f)));
const {createFrame,painterFor,composite,hex,sparkle,createFx,clearFrame}=await mod(fx,'src/core/index.js');
const {rampFrom,litRamp,hexToLinear}=await mod(pc,'assets/engine/gfx/palette.js');
const {flapAt}=await mod(pc,'assets/engine/anim/flight.js');
const {sin,cos,abs,PI,round,min,max,floor,hypot}=Math,tau=PI*2;
const sat=t=>min(1,max(0,t)),u=(t,start,end)=>sat((t-start)/(end-start)),ease=t=>t*t*(3-2*t);
const wave=t=>sin(PI*sat(t)),frac=x=>x-floor(x),rand=(x,y)=>frac(sin(33.39*x+72.13*y+.123)*71221.56);
const canvas=(w,h)=>{const p=createCanvas(w,h).getContext('2d');p.imageSmoothingEnabled=false;return p};
const rgb=n=>'#'+n.toString(16).padStart(6,'0');
const inks=[[0x0c2546,0x115375,0x34d6ce,0x99ffe4,0xf9ffe3],[0x270e39,0x62228b,0xc84aed,0xff9cfe,0xffeeff],[0x132149,0x234b96,0x368eda,0x91e4ff,0xf0ffff],[0x53253c,0xb36537,0xffb655,0xffeba5,0xffffff]].map(stops=>{
 const base=rampFrom(stops,9),lit=litRamp(base,hexToLinear(stops[3]),{steps:9,fill:[.39,.37,.48],litClamp:1});
 const palette=base.map(rgb);
 return {palette,c:palette.map(v=>hex(v)),lit:lit.map(n=>hex(rgb(n)))};
});
const art=[];
for(const [idx,name] of ['StarMoth','Doppelganger','ChronoOwl','Player_Stage3_Board'].entries()){
 const src=await loadImage('Assets/Resources/Units/Stage3/'+name+'.png'),s=canvas(64,64);
 if(idx<3){assert.equal(src.width,64);assert.equal(src.height,64);s.drawImage(src,0,0)}
 else {s.imageSmoothingEnabled=true;s.drawImage(src,5,4,54,54)}
 art.push(new Uint32Array(s.getImageData(0,0,64,64).data.buffer));
}
const tex=(pixels,n=64)=>{const p=canvas(n,n);p.putImageData(new ImageData(new Uint8ClampedArray(pixels.buffer),n,n),0,0);return p.canvas};
function rip(src,out,part,ax,ay,angle,dx,dy,span=1,bend=0){
 const c=cos(angle),s=sin(angle);
 for(let y=0;y<80;y++)for(let x=0;x<80;x++){
   const h=x-8-ax-dx,v=y-8-ay-dy-bend*h*h/640;
   const a=round(ax+(h*c+v*s)/span),b=round(ay+v*c-h*s);
   if(a<0||a>63||b<0||b>63||!part(a,b))continue;
   const n=src[a+b*64];if(n>>>24)out[x+y*80]=n;
 }
}
const violet=(n)=>{const l=((n&255)*.42+(n>>8&255)*.38+(n>>16&255)*.2);
 return (n&0xff000000)|round(36+.81*l)|(round(7+l*.54)<<8)|(min(255,round(58+1.11*l))<<16)};
function figure(id,k,charge,attack,hurt,copy,rich){
 const out=new Uint32Array(6400),src=art[id];
 const delta=rich?1:.76;
 if(id!==1){
   const moth=id===0,fl={},phase=k/(moth?24:48);
   flapAt(fl,phase);const amount=(fl.elev*(moth?.31:.38)+charge*.34-attack*.71-hurt*.38)*delta;
   const wing=(x,y)=>moth?((x<21&&y<37)||(x>36&&y<38)||(x<24&&y<33&&y>20&&x<y-7)||(x>35&&x<39&&y<37&&y>25)):
        ((x<19&&y<41&&x<14+y*.15)||(x>35&&y<43&&x>38-y*.057));
   const skirt=(x,y)=>moth&&y>=37&&(x<24||x>31)&&y>35+abs(x-28)*.11;
   for(let side of [-1,1]){
     const same=(x)=>side<0?x<28:x>28,axis=moth?(side===-1?21:36):(side===-1?19:36);
     rip(src,out,(x,y)=>wing(x,y)&&same(x),axis,moth?35:37,-side*amount,0,0,1-.2*max(0,fl.elev),-fl.vel*.43);
     if(moth)rip(src,out,(x,y)=>skirt(x,y)&&same(x),side===-1?23:32,39,side*(.16*sin(tau*phase-.94)+.33*attack),0,0);
   }
   rip(src,out,(x,y)=>!wing(x,y)&&!skirt(x,y),28,35,.13*hurt-.12*attack,0,0);
 }else{
   const arm=(x,y)=>x<26&&y>28&&y<43;
   rip(src,out,arm,25,36,.17*sin(k*tau/60)+.53*charge-.56*attack,0,0);
   rip(src,out,(x,y)=>!arm(x,y),31,45,.064*sin(k*tau/60)+.12*hurt,0,0);
   if(copy>0){
     const shade=new Uint32Array(6400);rip(art[3],shade,()=>true,32,32,0,0,0);
     for(let i=0;i<6400;i++){
       const x=i%80,y=floor(i/80),limit=65-copy*62+1.8*sin(.49*x+k*.24);
       if(y<limit)continue;
       const n=shade[i];
       if(n>>>24)out[i]=violet(n);
       else if(shade[i-1]>>>24||shade[i+1]>>>24||shade[i-80]>>>24||shade[i+80]>>>24)out[i]=0xffec79d4;
       else if(out[i]>>>24&&y<52)out[i]=(out[i]&0xffffff)|0x72000000;
       if(y<limit+2&&out[i]>>>24)out[i]=0xffffbcff;
     }
   }
 }
 if(hurt>.70)for(let i=0;i<6400;i++)if(out[i]>>>24){const v=out[i];out[i]=(v&0xff000000)|(((v&0xfefefe)>>>1)+0x0066667f)}
 return out;
}
function stamp(s,x,y,C,alpha=1){
 s.forEach((r,j)=>[...r].forEach((n,i)=>{if(n!=='.')C(i+x,j+y,+n,alpha)}));
}
const star=['...4...','...6...','..585..','4688864','..585..','...6...','...4...'];
const shard=['..6.','.785','.76.','46..','4...'];
const plume=['....5','...76','..684','.684.','.57..','4....'];
const fxLibrary={};
for(const [id,path] of [[0,'holy/feather-burst'],[1,'arcane/portal'],[2,'arcane/time-stop']]){
 const lib=await mod(fx,'src/fx/'+path+'.js'),{size:[w,h],origin:[x,y],duration}=lib.meta;
 const f=createFrame(w,h),buffer=new Uint8ClampedArray(w*h*4);
 const sim=createFx(lib,{x,y,palette:inks[id].palette,seed:313+id,light:.29});
 const frames=[];
 for(let i=0;i<60;i++){
   sim.update(duration/60);clearFrame(f);sim.draw(f);composite(f,buffer);
   const c=canvas(w,h);c.putImageData(new ImageData(buffer,w,h),0,0);
   frames.push(c.canvas);
 }
 fxLibrary[id]={frames,x,y,w,h};
}
function particle(ctx,id,t,x,y,scale,alpha){
 const lib=fxLibrary[id];
 ctx.save();ctx.globalAlpha=sat(alpha);
 ctx.drawImage(lib.frames[min(59,floor(sat(t)*60))],round(x-lib.x*scale),round(y-lib.y*scale),round(lib.w*scale),round(lib.h*scale));
 ctx.restore();
}
function renderInk(g,fn){
 const f=createFrame(160,164),buf=new Uint8ClampedArray(160*164*4);
 fn(painterFor(f));composite(f,buf);const c=canvas(160,164);
 c.putImageData(new ImageData(buf,160,164),0,0);g.drawImage(c.canvas,0,0);
}

const raw=await loadImage('Assets/Resources/Stage/Shared/Arena3.png');
const bg=canvas(512,288);
bg.imageSmoothingEnabled=true;bg.drawImage(raw,0,0,512,288);
bg.fillStyle='#090d26aa';bg.fillRect(0,0,512,288);
const base=canvas(512,288);
base.drawImage(bg.canvas,0,0);
const glow=base.createLinearGradient(0,0,0,288);
glow.addColorStop(0,'#070d22dc');glow.addColorStop(.45,'#11112a10');glow.addColorStop(1,'#080e23f5');
base.fillStyle=glow;base.fillRect(0,0,512,288);
const centers=[90,256,422],colors=['#8cf6df','#e0a5ff','#91cdfb'];
for(const [idx,center] of centers.entries()){
 const x=center-80;
 base.fillStyle='#10132ec0';base.fillRect(x,51,160,182);
 base.fillStyle='#5b628760';base.fillRect(x+3,50,154,1);base.fillRect(x+3,233,154,1);
 for(let i=0;i<32;i++){
   const v=rand(idx,i);
   base.fillStyle=i%2?'#999dce35':'#c2b0ed4a';base.fillRect(x+7+floor(v*144),83+floor(rand(i,54)*107),1,1);
 }
 // Ground registration marks sample the observatory floor palette.
 for(let y=176;y<206;y++)for(let j=-62;j<=62;j++){
   const d=hypot(j,(y-189)*4.3);
   if(d<60){
     base.fillStyle=d>58?'#525b82':d>55?'#12172e':d>53?'#343b63':d>49?'#1c2446':d>48?'#515679':'#22294b';
     base.fillRect(center+j,y,1,1);
   }
 }
}
const orb=tex(art[3]);
function drawEnemy(g,id,frame,B){
 const k=frame-frame%2,C=inks[id].c,G=inks[3].c;
 const birth=u(k,0,23),prep=u(k,90,126),hit=u(k,126,149),counter=u(k,156,181),end=u(k,192,233);
 const hurt=wave(u(k,156,163))+.42*wave(u(k,162,178));
 const charge=ease(prep)*(1-u(k,126,132));
 const attack=ease(u(k,125,132))*(1-ease(u(k,136,152)));
 const move=ease(u(k,60,84)),jump=wave(move);
 const float=sin(k*tau/(id===0?24:id===2?48:60));
 const wait=u(k,78,95)*(1-u(k,146,154));
 const advance=id===0?34*move:id===1?23*(k>=74):15*move;
 const x=round(84+(id===0?34:id===1?-21:-5)+(id===0?-advance:id===1?advance:advance)
  +charge*6-attack*(id===0?12:7)+hurt*8+(id===0?0:3));
 const y=round(90+float*(id===1?1:3)-18*(1-ease(birth))-jump*(id===0?14:6)+charge*4+attack*3-5*hurt);
 const center=x-(id===1?0:4);
 const v=1-ease(u(k,219,234));
 const copy=id===1?ease(u(k,72,98))*(1-ease(u(k,158,177))):0;
 const alpha=ease(u(k,0,18))*(id===1?1-wave(u(k,62,86)):1);
 const extra=B?1:.55;
 // Aster marks the impact point only during the comparison. No changes to its pose.
 if(wait>0){
   g.globalAlpha=wait;g.drawImage(orb,3,72,34,34);g.globalAlpha=1;
 }
 if(id===1){
   if(k<34)particle(g,1,k/45,x,y+32,.69,extra*wave(u(k,0,33)));
   if(k>=58&&k<102){
     const p=wave(u(k,58,103));
     particle(g,1,(k-58)/45,63,118,.67,p*.73);
     particle(g,1,(k-58)/45,105,118,.81,p);
   }
 }
 if(id===2&&k>=87&&k<150){
   const j=u(k,87,149);particle(g,2,j*.82,center,y+round(42*(B?.99:.81)),B?.99:.81,sat(j*6)*(1-u(j,.7,1))*(B?.78:.48));
 }
 if(id===0&&B&&k<32)particle(g,0,.1+birth*.37,center,95,.8,wave(u(k,0,32))*.77);
 renderInk(g,p=>{
   const scale=extra*alpha*v,amount=charge*.7+attack*.87;
   p.glow(center,y,36,C[4],scale*(.12+amount*.39));
   p.glow(x,133,31,C[4],scale*(.22+amount*.23));
   if(B&&k<31)for(let n=0;n<10;n++){
     const t=u(k,0,32),a=n*2.4+t*2.6,r=41-17*t+6*sin(n*7.4);
     sparkle(p,center+r*cos(a),y+sin(a)*r,1+n%3,C[7],C[4],wave(t)*.79);
   }
   if(B&&id===0&&k>=58&&k<100)for(let j=0;j<20;j++){
     const t=u(k,58+j*.71,85+j*.71);
     p.dot(x+5+37*t,y+sin(j*9+t*5)*15+8*t,C[4+j%3],wave(t));
   }
   if(k>=90&&k<137){
     const flash=wave(u(k,89,138));
     for(let i=0;i<12;i++){
       const a=i*PI/6+(id===2?0:prep*1.51);
       const r=id===2?(B?38:30):41-17*prep;
       const sx=center+cos(a)*r,sy=y+sin(a)*r;
       if(id===2){
         for(let b=0;b<(i%3?3:6);b++)p.dot(center+(r-b)*cos(a),y+(r-b)*sin(a),G[6],flash);
       }else if(B||i%2===0)sparkle(p,sx,sy,1+i%3,C[7],C[4],flash);
     }
     if(id===2){
       const a=-PI/2+floor(prep*12)*PI/6;
       for(let j=0;j<(B?38:30);j++){p.dot(center+j*cos(a),y+j*sin(a),G[7],flash);p.dot(center+1+j*cos(a),y+j*sin(a),G[4],flash);}
     }
   }
 });
 let body=figure(id,k,charge,attack,hurt,copy,B);
 if(end>0){
   for(let i=0;i<body.length;i++){
     if(!(body[i]>>>24))continue;
     const a=i%80,b=floor(i/80),d=rand(floor(a/3),floor(b/3)),q=id===0?hypot(a-37,b-40)/42:id===1?(68-b)/55:b/70;
     const j=end-(.34*d+.49*q);
     if(j>0)body[i]=0;
     else if(j>-.07)body[i]=inks[id].lit[6]|0xff000000;
   }
 }
 g.globalAlpha=alpha*v;
 g.drawImage(tex(body,80),x-40,y-40+round(id===1?end*21:-end*10));
 g.globalAlpha=1;
 if(end>0&&B){
   if(id===0)particle(g,0,.06+.89*end,x,y,.75,.74*wave(end));
   if(id===1)particle(g,1,.08+.7*end,x,119,.58,.88*wave(end));
   if(id===2)particle(g,2,.61+.39*end,x,129,.84,.77*wave(end));
 }
 renderInk(g,p=>{
   if(charge>0){
     const cx=center-(id===1?11:0),cy=y+(id===2?5:0);
     sparkle(p,cx,cy,round(3+4*charge),C[8],C[4],charge);
     for(let n=0;n<9;n++){
       const l=frac(prep*1.65+n*.34),r=8+22*(1-l),a=n*2.4+l*.27;
       p.dot(cx+cos(a)*r,cy+sin(a)*r,C[7],charge*wave(l));
     }
   }
   if(hit>0&&hit<1){
     const power=(1-u(k,136,149)),b=u(k,126,132),tx=19,from=center-7;
     const emit=(dy,colour,phase,thick)=>{
       const reach=round((from-tx)*sat(b*1.33-phase));
       for(let j=0;j<=reach;j++){
         const f=j/(from-tx),px=from-j;
         const py=round(89+dy*wave(f)+sin(f*12+hit*17+dy)*wave(f)*(id===1?1.8:.56));
         p.dot(px,py+1,colour[4],power);
         p.dot(px,py,colour[7],power);
         if(B&&thick){p.dot(px,py-1,colour[5],power);p.dot(px,py+2,colour[3],power*.65)}
         if(B&&j%4===0)p.glow(px,py,5,colour[4],power*.34);
       }
     };
     if(id===0){
       emit(-7,C,0,true);emit(0,G,.12,false);emit(7,inks[1].c,.25,false);
       if(B)for(let j=0;j<7;j++){
         const a=2.4*j+hit*2,r=14+hit*13;
         stamp(shard,round(center+cos(a)*r),round(y+sin(a)*r), (x,y,n)=>p.dot(x,y,C[n],power));
       }
     }else if(id===1){emit(-6,C,0,true);emit(6,inks[0].c,.33,true);}
     else{
       emit(0,C,0,true);
       for(const m of [-1,1])for(let q=0;q<3;q++){
         const px=round(from-(from-tx)*sat((hit-q*.045)*3.9)),py=round(88+m*(q*4+2));
         stamp(plume,px,py,(x,y,n)=>p.dot(x,y,q===0?G[n]:C[n],power));
       }
     }
     if(k>=132){
       const pulse=1-u(k,132,146);
       sparkle(p,tx,89,2+(B?7:4)*pulse,C[8],C[4],pulse);
       for(let n=0;n<9;n++){
         const a=n*2.4,r=8+(1-pulse)*(n%3+1)*6;
         for(let l=0;l<4;l++)p.dot(tx+cos(a)*(r+l),89+sin(a)*(r+l),C[7-l],pulse);
       }
     }
   }
   if(k>=155&&counter<1){
     const b=1-counter;
     sparkle(p,center-9,y,10*b,G[8],G[5],b);
     for(let j=0;j<12;j++){
       const a=j*2.4,d=10+Math.sqrt(counter)*(16+j%5*4);
       for(let n=0;n<5;n++)p.dot(center-9+cos(a)*(d+n),y+sin(a)*(d+n),G[7-n],b);
     }
   }
   if(end>0&&end<1)for(let j=0;j<(B?29:15);j++){
     const t=sat((end-rand(j,4)*.23)*1.35),a=j*2.399+end*(id===1?3:.53),r=10+rand(j,8)*33*t;
     const cx=round(center+cos(a)*(id===1?31*(1-t):r)),cy=round(y+sin(a)*r*.74+(id===1?24*t:id===2?27*t*t:-17*t));
     const s=id===0?star:id===1?shard:plume;
     if(j%3===0)stamp(s,cx,cy,(x,y,n)=>p.dot(x,y,C[n],wave(t)));
     else sparkle(p,cx,cy,(1-t)*3,C[7],C[4],wave(t));
   }
 });
}

// C uses the same 64px originals and contact frame as A/B.
// Attack keys are stepped on twos, except for the launch, impact and hit hold.
function poseC(id,k,set,strike,flinch,veil){
 const src=art[id],out=new Uint32Array(6400),f={};
 flapAt(f,k/(id===0?24:48));
 if(id!==1){
   const moth=id===0;
   const wing=(x,y)=>moth ? (y<38&&((x<=21&&y>=9&&(x<18||y>=22))||(x>=37&&y>=9&&(x>40||y>=22)))) :
     (y<=40&&((x<19&&y>=16)||(x>=(y<24?44:y<28?41:37))));
   const tail=(x,y)=>moth&&y>=38&&(x<25||x>30);
   const ac=mode==='unity';
   const pulse=(1-max(set,strike,flinch))*(ac?(moth?.32:.3):(moth?.23:.20));
   const lift=pulse*f.elev+(moth?.36:-.46)*set+(ac?(moth?-.81:.63):(moth?-.68:.44))*strike-.54*flinch;
   const span=1-(moth?.24:.12)*set-.25*flinch+.05*strike;
   for(const sign of [-1,1]){
     const axis=sign<0?(moth?22:19):36,half=x=>sign<0?x<28:x>29;
     // Pin the roots 1px behind the thorax to keep the inner edge joined on the downstroke.
     rip(src,out,(x,y)=>wing(x,y)&&half(x),axis,moth?35:34,-sign*lift,-sign*(1+round(set)),0,span,-pulse*f.vel*1.6);
     if(moth)rip(src,out,(x,y)=>tail(x,y)&&half(x),sign<0?23:32,38,sign*(.12*f.elev-.24*set+.55*strike),0,0,.97);
   }
   rip(src,out,(x,y)=>!wing(x,y)&&!tail(x,y),28,34,.09*set-.19*strike+.16*flinch,0,round(2*set-strike));
 }else{
   const arm=(x,y)=>x<26&&y>28&&y<43;
   rip(src,out,arm,25,36,.19*sin(tau*k/60)+.52*set-.25*strike,0,0);
   rip(src,out,(x,y)=>!arm(x,y),32,43,.05*sin(tau*k/60),0,0);
   if(veil>0){
     // The reflection faces the actual player. The spellbook leads the cast.
     const clone=new Uint32Array(6400),src2=art[3];
     const book=(x,y)=>x>37&&y>28&&y<42;
     rip(src2,clone,(x,y)=>!book(x,y),32,46,-.08*set+.16*strike-.14*flinch,0,round(set*2));
     rip(src2,clone,book,37,36,.53*set-.64*strike,round(strike*(mode==='unity'?6:3)-set*2),round(-3*strike));
     for(let j=0;j<6400;j++){
       const y=floor(j/80),x=j%80,t=79-x+80*y,edge=68-66*veil+sin(x*.52+k*.3)*1.5;
       if(y<edge)continue;
       const n=clone[t];out[j]=0;
       if(n>>>24){
         const light=violet(n);out[j]=(light&0xff000000)+(((light&0xfcfcfc)>>>2)*3+((n&0xfcfcfc)>>>2));
       }else if((clone[t-1]|clone[t+1]|clone[t-80]|clone[t+80])>>>24)out[j]=0xfff294dc;
       if(y<edge+2&&out[j]>>>24)out[j]=0xffffceff;
     }
   }
 }
 if(flinch>.8)for(let j=0;j<6400;j++)if(out[j]>>>24)
   out[j]=(out[j]&0xff000000)|(((out[j]&0xfefefe)>>>1)+0x005c717a);
 return out;
}

function actC(g,id,frame,board=false,summon=false,entrance=false,pass='preview'){
 const bake=pass!=='preview',beam=pass==='strike';
 const k=beam?frame:(frame>=125&&frame<=140)||frame>=156&&frame<164?frame:frame-frame%2;
 const m=id===0,d=id===1,o=id===2,C=inks[id].c,G=inks[3].c;
 const appear=ease(u(k,0,18)),travel=ease(u(k,60,84)),rise=wave(travel);
 const charge=ease(u(k,92,119))*(1-ease(u(k,125,130)));
 const thrust=ease(u(k,125,132))*(1-ease(u(k,136,151)));
 const recoil=wave(u(k,136,150));
 const bruise=wave(u(k,156,164))+.32*wave(u(k,164,176)),end=u(k,192,233);
 const veil=d&&pass!=='shade'?(bake?1:ease(u(k,76,99))):0;
 const bob=round(sin(k*tau/(m?24:o?48:60))*(d?1:2)*(1-max(charge,thrust)));
 const tx=board?74:21, ty=90, slot=board?[124,276,276][id]:[87,99,100][id];
 const approach=entrance?0:board?[152,-50,50][id]:[33,-37,20][id];
 const x=bake?80+round(charge*2-thrust*(m?7:4)+bruise*3):round(slot+approach*(d?+(k<74):1-travel)+charge*(m?6:4)-thrust*(m?(board?11:17):d?5:3)+recoil*(m?2:5)+bruise*6);
 const y=bake?90+round(charge*(m?-2:2)+thrust*(m?2:-1)-bruise*2):round(90+bob-13*(1-appear)-(d?(board?36:9)*+(k<74):rise*(m?15:6))+charge*(m?-5:4)+thrust*(m?2:-2)-bruise*4);
 const alpha=appear*(d?1-wave(u(k,62,86)):1)*(1-ease(u(k,221,234)));
 const narrow=board?400:160;
 function ink(paint){
   const ff=createFrame(narrow,164),buf=new Uint8ClampedArray(narrow*164*4);
   paint(painterFor(ff));composite(ff,buf);const c=canvas(narrow,164);
   c.putImageData(new ImageData(buf,narrow,164),0,0);g.drawImage(c.canvas,0,0)
 }
 if(!bake&&!board&&k>=74&&k<155){
   g.globalAlpha=ease(u(k,74,90))*(1-ease(u(k,144,155)));
   g.drawImage(orb,tx-19,ty-18,38,38);g.globalAlpha=1;
 }
 if(d&&!bake){
   if(k<32)particle(g,1,k/49,x,y+27,.57,.65*wave(u(k,0,32)));
   if(k>=58&&k<104){
     particle(g,1,u(k,58,102)*.85,slot+approach,board?76:108,.61,wave(u(k,58,88)));
     particle(g,1,u(k,65,104)*.8,slot,114,.69,wave(u(k,65,104)));
   }
 }
 if(m&&summon&&k<33)particle(g,0,.07+.44*u(k,0,32),x,91,.92,wave(u(k,0,32))*.86);
 if(end>0&&end<1){
   if(m)particle(g,0,.11+.84*end,x,y,.55,.58*wave(end));
   if(d)particle(g,1,.08+.7*end,x,115,.54,.78*wave(end));
 }
 if(!beam)ink(p=>{
   if(!bake)p.glow(x,y+2,30,C[4],alpha*(.15+.23*charge));
   if(!board&&!bake)p.glow(x,133,34,C[4],alpha*(.15+.11*charge));
   if(m&&summon&&k<32)for(let j=0;j<9;j++){
     const a=j*2.4+appear,r=34+sin(j*6.1)*6;
     sparkle(p,x+cos(a)*r,y+sin(a)*r,2+j%3,C[8],C[4],wave(k/32));
   }
   if(!bake&&m&&k>=60&&k<92)for(let j=0;j<9;j++){
     const h=u(k,60+j*1.7,74+j*1.7);
     if(h>0&&h<1)sparkle(p,x+15+h*17,y+sin(j*9+h)*10,1+j%2,C[6],C[4],wave(h));
   }
   if(!bake&&d&&k>=76&&k<105)for(let j=0;j<9;j++){
     const h=u(k,76+j,95+j);
     sparkle(p,x+(j%2?1:-1)*(11+rand(j,2)*13),y+21-h*45,1+j%3,C[7],C[4],wave(h));
   }
 });
 if(pass==='summon')return;
 if(!beam){
 let body=poseC(id,k,charge,thrust,bruise,veil);
 if(end>0){
   for(let j=0;j<body.length;j++){
     if(!(body[j]>>>24))continue;
     const a=j%80,b=floor(j/80),noise=rand(floor(a/3),floor(b/3));
     const q=m?hypot(a-37,b-40)/42:d?(68-b)/55:b/70;
     const t=end-.3*noise-.55*q;
     if(t>0)body[j]=0;
     else if(t>-.055)body[j]=inks[id].lit[6]|0xff000000;
   }
 }
 const sx=x-40+(d?0:4),sy=y-40+round(d?15*end:o?end*6:-end*11);
 g.globalAlpha=alpha;
 g.drawImage(tex(body,80),sx,sy);g.globalAlpha=1;
 }
 ink(p=>{
   const from=beam?104:x-(d?14:m?7:18),fy=beam?90:y+(o?1:d?3:0);
   if(charge>0){
     const t=u(k,90,121);
     if(o){
       // Twelve brass ticks sit behind a single hand. No time-stop field on a normal shot.
       const a=-PI/2-floor(t*15)*PI/6,clockX=x-24,clockY=fy;
       for(let j=0;j<12;j++){
         const b=j*PI/6;
         for(let r=10;r<=10+2*(j%3===0);r++)p.dot(clockX+cos(b)*r,clockY+sin(b)*r,j%3?C[6]:G[7],charge);
       }
       for(let r=1;r<9;r++){p.dot(clockX+r*cos(a),clockY+r*sin(a)+1,C[2],charge);p.dot(clockX+r*cos(a),clockY+r*sin(a),G[7],charge)}
       sparkle(p,clockX,clockY,2,C[8],G[5],charge);p.glow(clockX,clockY,15,C[4],(bake?.16:.44)*charge);
     }else{
       const n=d?2:1;
       for(let b=0;b<n;b++){
         const v=fy+(d?(b?6:-6):0),pal=b?inks[0].c:C;
         sparkle(p,from,v,round(1+2*charge),pal[8],pal[4],charge);
         for(let j=0;j<5;j++){
           const h=frac(t*1.27+j/5),a=j*2.4+h*.6,r=6+13*(1-h);
           p.dot(from+r*cos(a),v+r*sin(a),pal[6],charge*wave(h));
         }
       }
     }
   }
   if((!bake||beam)&&k>=126&&k<145){
     const tx=beam?56:21;
     const reach=u(k,126,132),power=1-ease(u(k,135,144));
     if(m){
       // Split the edge of one wingbeat into three short prismatic cuts.
       for(let j=0;j<3;j++){
         const pal=[C,G,inks[1].c][j],t=u(k,126+j,132+j),tail=ease(u(k,132+j,141+j));
         for(let i=0;i<=46;i++){
           const h=i/46;if(h>t||h<tail)continue;
           const px=from+4-(from-tx+6)*h+6*h*h+(j-1)*3;
           const py=ty-17+35*h-9*wave(h)+(j-1)*3;
           const w=round(2.3*wave(h));
           for(let r=-1;r<w;r++)p.dot(px+r,py,pal[r===0?8:r<0?4:6],power);
         }
       }
     }else if(d){
       for(let i=0;i<2;i++){
         const pal=i?inks[0].c:C,L=from-tx,t=sat((k-126-i)/(6-i));
         for(let j=round(L*ease(u(k,135,142)));j<=round(t*L);j++){
           const f=j/L,r=(i?1:-1)*cos(f*PI*1.6+.08*(k-132))*(5+2*wave(f))*(1-f*f);
           const v=round(fy+(ty-fy)*f+r);
           p.dot(from-j,v+1,pal[4],power);p.dot(from-j,v,pal[7],power);
           if(j%6===0)p.glow(from-j,v,4,pal[5],power*.26);
         }
       }
     }else{
       const head=round(from-(from-tx)*reach),iy=round(fy+(ty-fy)*reach);
       for(let j=0;j<from-head;j++){
         const h=j/(from-tx),v=round(ty+(fy-ty)*h);
         p.dot(head+j,v,C[h>.8?5:7],power);p.dot(head+j,v+1,C[4],power);
       }
       if(k<=135){
         for(const sign of [-1,1])for(let i=0;i<3;i++){
           const px=head+6+6*i,py=iy+sign*(3+2*i);
           if(beam)continue;
           for(let j=0;j<5;j++)p.dot(px+j,py+sign*(j>>1),C[7-j],power*(1-.15*i));
         }
         for(let j=0;j<14;j++){
           const px=head+j;
           for(let r=-1;r<=1;r++)p.dot(px,iy+r,r===0?G[8]:C[6],1-j/20);
         }
         for(const dir of [-1,1])for(let j=0;j<8;j++){
           const px=head+(beam?j:j*2);
           p.dot(px,iy+dir*j,C[7-j%3],1);p.dot(px+1,iy+dir*j,C[4],1);
         }
         p.glow(head,iy,9,C[6],.48);
       }
     }
     if(!beam&&k>=132){
       const h=u(k,132,144),s=1-h;
       sparkle(p,tx,ty,round(5*s),C[8],C[4],s);
       for(let j=0;j<8;j++){
         const a=j*2.4,r=4+Math.sqrt(h)*(8+j%3*4);
         for(let b=0;b<3;b++)p.dot(tx+cos(a)*(r+b),ty+sin(a)*(r+b),C[7-b],s);
       }
     }
   }
   if(!bake&&k>=156&&k<177){
     const t=u(k,156,177),v=1-t;
     sparkle(p,x-9,y,round(v*8),G[8],G[5],v);
     for(let j=0;j<9;j++){
       const a=j*2.399,r=7+Math.sqrt(t)*(11+j%4*3);
       for(let b=0;b<3;b++)p.dot(x-9+cos(a)*(r+b),y+sin(a)*(r+b),G[7-b],v);
       if(d&&j%2===0)stamp(shard,x+round(25*t),y-15+6*j-9*t,(x,y,n)=>p.dot(x,y,C[n],wave(t)));
     }
   }
   if(end>0&&end<1)for(let j=0;j<(o?16:13);j++){
     const t=sat((end-rand(j,4)*.21)*1.34),a=j*2.399+end*(d?3:.53),r=7+rand(j,8)*27*t;
     const cx=round(x+cos(a)*(d?24*(1-t):r)),cy=round(y+sin(a)*r*.74+(d?20*t:o?24*t*t:-17*t));
     if(j%2===0)stamp(m?star:d?shard:plume,cx,cy,(x,y,n)=>p.dot(x,y,C[n],wave(t)));
     else sparkle(p,cx,cy,(1-t)*3,C[7],C[4],wave(t));
   }
 });
}
GlobalFonts.registerFromPath(process.env.MAGICCATS_FONT||'C:/Windows/Fonts/malgunbd.ttf','MC');
const stages=['등장','대기','접근','공격 예고','공격','피격','소멸'],ticks=[0,30,60,90,126,156,192,240];
const moves=B=>[[B?'소환 등장':'일반 등장','날갯짓','근접 추격','날개 모으기','프리즘 타격','날개 접힘','별가루'],
 ['그림자 출현','망토의 일렁임','순간이동','아스터 복제','이중 광선','복제 해제','그림자 조각'],
 ['착지','날갯짓','사거리 진입','시곗바늘','시계 맥동','반동','깃털 파편']];
function present(frame,B){
 const k=frame%240,index=ticks.findLastIndex(v=>v<=k);
 const b=canvas(512,288);b.drawImage(base.canvas,0,0);
 for(let id=0;id<3;id++){
   const g=canvas(160,164);if(B==='C')actC(g,id,k);else drawEnemy(g,id,k,B);b.drawImage(g.canvas,centers[id]-80,55);
 }
 const p=canvas(1536,864);p.drawImage(b.canvas,0,0,1536,864);
 function text(s,x,y,size,color,align='center'){
   p.font=size+'px MC';p.textAlign=align;p.fillStyle=color;p.fillText(s,x,y);
 }
 text('MAGIC CATS     /     03     별빛 성채',42,48,23,'#ebc780','left');
 text('몬스터 전투 모션',42,109,42,'#faf4eb','left');
 text(B==='C'?'C    전투 자세':B?'B    잔광 강조':'A    동작 강조',1494,61,32,'#ffdc93','right');
 text('0'+(index+1)+'   /   07      '+stages[index],1494,106,25,'#ecedff','right');
 for(let i=0;i<3;i++){
   const x=centers[i]*3;
   text(['별나방','도플갱어','시계 부엉이'][i],x,217,37,'#fff6ec');
   text(['STAR MOTH','DOPPELGANGER','CHRONO OWL'][i],x,251,17,colors[i]);
   text((B==='C'?[['일반 등장','날갯짓','근접 추격','날개 모으기','프리즘 급습','날개 접힘','별가루'],['그림자 출현','망토의 일렁임','순간이동','아스터 복제','교차 광선','복제 유지','그림자 조각'],['착지','날갯짓','사거리 진입','시곗바늘','깃털 맥동','반동','깃털 파편']]:moves(B))[i][index],x,663,28,colors[i]);
 }
 for(let j=0;j<7;j++){
   const x=36+j*211;
   p.fillStyle=j===index?'#625337':'#30334b';p.fillRect(x,750,199,5);
   p.fillStyle='#fcd78d';p.fillRect(x,750,round(199*u(k,ticks[j],ticks[j+1])),5);
   text(stages[j],x+99,813,26,j===index?'#ffda91':'#a2acc4');
 }
 return p.canvas;
}
// This board is a mock-up. The left column is the previously recorded Unity footage.
// The right samples its floor, danger tiles, HP and player art at 1:1 and adds C at 2x.
const clips=[],ids=[9,10,14];
if(mode==='board'||mode==='study'){
 for(const id of ids){
   const clip=spawnSync(process.env.FFMPEG||'ffmpeg',['-v','error','-i',
     'Docs/VisualReview-2026-12/monster-motion/unit-'+id+'.mp4','-f','rawvideo','-pix_fmt','rgba','-'],
     {maxBuffer:220*1024*1024});
   if(clip.status!==0)throw Error(clip.stderr.toString());
   assert.equal(clip.stdout.byteLength,180*800*360*4);
   clips.push(clip.stdout);
 }
}
function sceneAt(id,k){
 const sz=800*360*4,raw=clips[id],n=max(0,min(179,round(k)));
 const pixels=new Uint8ClampedArray(raw.buffer,raw.byteOffset+sz*n,sz);
 const b=canvas(800,360);b.putImageData(new ImageData(pixels,800,360),0,0);
 return b.canvas;
}
function timeAt(id,k){
 const marks=[0,30,60,84,90,126,132,156,192,234,240];
 const source=[0,15,22,42,45,71,id===1?78:77,103,127,173,179];
 const n=marks.findLastIndex(v=>v<=k);
 return round(source[n]+(source[n+1]-source[n])*u(k,marks[n],marks[n+1]));
}
const boards=[];
for(let id=0;id<clips.length;id++){
 const idle=sceneAt(2,42),alert=sceneAt(id,68),x=id===0?248:551;
 const base=canvas(800,360);base.drawImage(idle,0,0);
 base.drawImage(idle,299,129,101,109,501,129,101,109);
 if(id===0)base.drawImage(idle,299,129,101,102,198,129,101,102);
 const warn=canvas(800,360);warn.drawImage(alert,0,0);
 warn.drawImage(base.canvas,x-50,130,100,107,x-50,130,100,107);
 if(id===1){
   // Replace the prior teleport plume and the edge of the damage badge.
   warn.drawImage(sceneAt(2,68),500,0,102,129,500,0,102,129);
   warn.drawImage(sceneAt(2,68),601,132,101,96,601,132,101,96);
   warn.drawImage(sceneAt(2,68),300,132,96,96,402,132,96,96);
   warn.drawImage(sceneAt(2,68),0,0,198,360,0,0,198,360);
   warn.drawImage(alert,0,130,97,101,0,130,97,101);
 }
 const badge=canvas(48,48),bx=[216,516,518][id],by=[158,156,154][id],radius=[21,23,18][id];
 const cut=badge.getImageData(0,0,48,48),data=alert.getContext('2d').getImageData(bx-24,by-24,48,48);
 for(let y=0;y<48;y++)for(let i=0;i<48;i++)if(hypot(i-24,y-24)<radius){
   const offset=(y*48+i)*4;
   cut.data.set(data.data.subarray(offset,offset+4),offset);
 }
 badge.putImageData(cut,0,0);
 boards.push({base:base.canvas,warn:warn.canvas,badge:badge.canvas,alert});
}
function boardC(id,k){
 const b=canvas(800,360),{base,warn,badge,alert}=boards[id],danger=k>=90&&k<126;
 b.drawImage(danger?warn:base,0,0);
 // Use the sampled player reaction only, no changes to the portrait.
 if(k>=132&&k<154){
   const original=sceneAt(id,timeAt(id,k));
   b.drawImage(original,98,42,100,196,98,42,100,196);
 }
 const actor=canvas(400,164);
 actC(actor,id,k,true,false);b.drawImage(actor.canvas,0,0,800,328);
 const x=id===0?248:551;
 if(danger)b.drawImage(badge,x-58,117);
 if(k>=86&&k<192){
   const barX=[207,506,509][id],barY=[213,217,214][id],w=[83,91,85][id];
   b.drawImage(alert,barX,barY,w,18,barX,231,w,18);
   if(k>=156){
     const t=[41,18,28][id];b.fillStyle='#382632';b.fillRect(barX+w-t,232,t-1,16);
   }
 }
 return b.canvas;
}
function together(k){
 const p=canvas(1536,864);
 const label=(s,x,y,n,c,align='left')=>{p.fillStyle=c;p.font=n+'px MC';p.textAlign=align;p.fillText(s,x,y)};
 p.fillStyle='#0b1022';p.fillRect(0,0,1536,864);
 label('03    별빛 성채     /     현재 Unity',22,46,28,'#dfe6ff');
 label('C    전투판 합성',780,46,28,'#ffdc93');
 label(stages[ticks.findLastIndex(v=>v<=k)],1510,46,23,'#ffdc93','right');
 for(let id=0;id<3;id++){
   const y=108+id*251;
   label(['별나방','도플갱어','시계 부엉이'][id],22,y-10,22,colors[id]);
   label(['날개를 접고 가까이 급습','복제한 모습으로 교차 광선 발사','시곗바늘이 멈춘 방향으로 발사'][id],780,y-10,21,colors[id]);
   p.drawImage(sceneAt(id,timeAt(id,k)),0,69,736,204,22,y,736,204);
   p.drawImage(boardC(id,k),0,69,736,204,780,y,736,204);
 }
 p.fillStyle='#293250';p.fillRect(22,837,1494,5);p.fillStyle='#ffdc93';p.fillRect(22,837,round(1494*k/239),5);
 return p.canvas;
}

function arrivals(k){
 const p=canvas(896,448);p.fillStyle='#0d1227';p.fillRect(0,0,896,448);
 for(let i=0;i<2;i++){
   const x=224+448*i;
   p.drawImage(base.canvas,25,94,130,130,x-195,24,390,390);
   const a=canvas(160,164);actC(a,0,min(58,k),false,!!i,true);
   p.drawImage(a.canvas,22,39,130,130,x-195,24,390,390);
   p.textAlign='center';p.font='bold 26px MC';p.fillStyle=i?'#f6d489':colors[0];p.fillText(i?'대마법사가 소환한 별나방':'일반 등장',x,396);
 }
 return p.canvas;
}
const write=(name,c)=>writeFileSync(join(dir,name+'.png'),c.toBuffer('image/png'));
// Bake the approved A+C pass. One world cell is 64 body pixels or 48 effect pixels.
// Keep transparent margins for the outreaching wings and outer dissolve fragments.
function bakeUnity(){
 const folder='Assets/Resources/Effects/';
 const meta=readFileSync(folder+'EclipseMartenCast.png.meta','utf8');
 function strip(name,size,frames,paint){
   const sheet=canvas(size*frames.length,size);
   frames.forEach((time,i)=>{
     const c=canvas(160,164);paint(c,time);
     sheet.drawImage(c.canvas,80-size/2,90-size/2,size,size,size*i,0,size,size);
   });
   const file=folder+name+'.png';
   writeFileSync(file,sheet.canvas.toBuffer('image/png'));
   if(!existsSync(file+'.meta'))writeFileSync(file+'.meta',meta.replace(/^guid: .+$/m,'guid: '+createHash('md5').update('MagicCats/'+file).digest('hex')));
 }
 const seq=(count,start,step)=>Array.from({length:count},(_,i)=>start+step*i);
 for(const [id,key] of ['Moth','Mirror','Owl'].entries()){
   const name='Starlight'+key;
   const paint=(g,k)=>actC(g,id,k,false,false,false,'unit');
   strip(name+'Idle',80,seq(12,24,id===0?2:4),paint);
   strip(name+'Ready',80,[92,96,100,104,108,112,114,116,118,120,122,124],paint);
   strip(name+'Cast',80,[124,132,142],paint);
   strip(name+'Hurt',80,[160],paint);
   strip(name+'Vanish',112,seq(16,192,2.5),paint);
   strip(name+'Strike',96,seq(16,132,.75),(g,k)=>actC(g,id,k,false,false,false,'strike'));
 }
 for(const [key,times]of [['Hurt',[160]],['Vanish',seq(16,192,2.5)]])
   strip('StarlightShade'+key,key==='Hurt'?80:112,times,(g,k)=>actC(g,1,k,false,false,false,'shade'));
 strip('StarlightGate',96,seq(16,0,1),(g,i)=>{
   const t=i/15;
   particle(g,1,.05+.68*t,80,109,.68,.88*wave(u(t,-.05,1)));
 });
 strip('StarlightSummon',96,seq(16,1,2),(g,k)=>actC(g,0,k,false,true,true,'summon'));
}
if(mode==='unity')bakeUnity();
else if(mode==='study'){
 assert.deepEqual(present(0,'C').toBuffer('image/png'),present(240,'C').toBuffer('image/png'));
 for(const id of [0,1,2])for(const f of [0,239]){
   const c=canvas(160,164);actC(c,id,f);
   assert.ok(!c.getImageData(0,0,160,164).data.some(n=>n!==0),'Unfinished effect '+id+' / '+f);
 }
 const sheet=canvas(960,164*7);
 sheet.fillStyle='#181d3b';sheet.fillRect(0,0,960,164*7);
 for(const [j,k]of [20,42,72,86,98,120,128,130,132,138,160,178,202,214].entries()){
   for(let id=0;id<3;id++){
     const c=canvas(160,164);actC(c,id,k);sheet.drawImage(c.canvas,id*160+(j%2)*480,floor(j/2)*164);
   }
 }
 write('arrivals',arrivals(16));write('studyC',sheet.canvas);for(const f of [84,120,132,164])write('board'+f,together(f));write('strikeC',present(132,'C'));
}else if(mode==='checks'){
 const g=canvas(960,164*7);
 for(const [i,k] of [14,40,77,116,132,160,207].entries()){
   for(const b of [0,1])for(let id=0;id<3;id++){
     const c=canvas(160,164);c.fillStyle='#191d37';c.fillRect(0,0,160,164);
     drawEnemy(c,id,k,b);g.drawImage(c.canvas,480*b+160*id,i*164);
   }
 }
 write('study',g.canvas);write('poster',present(113,true));write('contact',present(132,true));
 assert.deepEqual(present(0,true).toBuffer('image/png'),present(240,true).toBuffer('image/png'));
}else{
 const a=spawn(process.env.FFMPEG||'ffmpeg',['-y','-loglevel','error','-f','rawvideo','-pixel_format','rgba','-video_size',mode==='summon'?'896x448':'1536x864','-framerate','30','-i','-','-an','-c:v','libx264','-crf','14','-preset','veryfast','-threads','4','-pix_fmt','yuv420p','-movflags','+faststart',join(dir,'starlight-trio-'+mode+'.mp4')],{stdio:['pipe','inherit','inherit']});
 const done=once(a,'close');
 for(let i=0;i<(mode==='summon'?60:240);i++)if(!a.stdin.write((mode==='summon'?arrivals(i):mode==='board'?together(i):present(i,mode==='C'?'C':mode==='B')).data()))await once(a.stdin,'drain');
 a.stdin.end();assert.equal((await done)[0],0);
}
