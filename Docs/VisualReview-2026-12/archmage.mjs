// From the project root: node Docs/VisualReview-2026-12/archmage.mjs <pixelfx> <pixelcore> <out> <study|all|A|B|gif|unity>
// Review only. No writes to Unity assets. Each route is 270 ticks at 30 fps.
import {createRequire} from 'node:module';
import {mkdirSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {pathToFileURL} from 'node:url';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import assert from 'node:assert/strict';
const {createCanvas,loadImage,ImageData,GlobalFonts}=createRequire(import.meta.url)('@napi-rs/canvas');
const [fx,pc,out,mode='study']=process.argv.slice(2);
mkdirSync(out,{recursive:true});
const moduleAt=(root,file)=>import(pathToFileURL(join(root,file)));
const {createFrame,painterFor,hex,composite,createFx,clearFrame,sparkle:glint}=await moduleAt(fx,'src/core/index.js');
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
const sun=swatch([0x421c32,0x974337,0xf99b42,0xffde86,0xfffae3]);
const arc=swatch([0x191241,0x33358c,0x7563e6,0x80deff,0xf9ffff]);
const silk=swatch([0x281046,0x6b218e,0xd848a2,0xff9dc4,0xfff5ea]);
const mint=swatch([0x062339,0x185779,0x30c4c1,0x91ffe5,0xf8ffff]);
const G=sun.c,M=mint.c,gold='#ffdb92',snow='#fff6e6',teal='#82f5da',dim='#acbad8';
function sparkle(p,x,y,r,c,tip,power){
 if(power>.035)glint(p,x,y,r*min(1,power*2.5),c,tip,power*.39)
}
function pixels(g,w,h,fn){
 const f=createFrame(w,h),dest=new Uint8ClampedArray(w*h*4);
 fn(painterFor(f));composite(f,dest);const c=ctx(w,h);c.putImageData(new ImageData(dest,w,h),0,0);g.drawImage(c.canvas,0,0)
}
function blit(g,s,x,y,w,h=w,a=1){
 if(a<=0||w===0||h===0)return;
 g.globalAlpha=sat(a);g.drawImage(s,round(x-w/2),round(y-h/2),w,h);g.globalAlpha=1;
}
const src=p=>loadImage('Assets/Resources/'+p+'.png'),unit=p=>src('Units/Stage3/'+p);
const boss=await unit('Archmage'),hero=await unit('Player_Stage3_Board'),doll=await unit('Player_Stage3_Doll');
const boardRef=await loadImage('Docs/VisualReview-2026-12/archmage-summon-unity.png');
const art={};for(const n of ['StarlightMothIdle','StarlightSummon','AstralFold','AstralUnfold','AstralComet','AstralSpark','AstralCometHit','AstralSparkHit'])art[n]=await src('Effects/'+n);
const trap=await src('FloorObjects/Stage3/Trap_Stage3'),heart=await src('FloorObjects/Shared/HeartPickup');
function tile(g,name,f,x,y,w,alpha=1,rot=0){
 const s=art[name],n=s.height;g.save();g.translate(round(x),round(y));g.rotate(rot);g.globalAlpha=sat(alpha);
 g.drawImage(s,n*(floor(f)%(s.width/n)),0,n,n,-floor(w/2),-floor(w/2),w,w);g.restore()
}
function small(s,w){let g=ctx(w,w);g.imageSmoothingEnabled=true;g.drawImage(s,0,0,w,w);return g.canvas}
const player=small(hero,29),puppet=small(doll,26),clock=small(trap,21),life=small(heart,18);
const scene=ctx(512,288);scene.imageSmoothingEnabled=true;scene.drawImage(await src('Stage/Shared/Arena3'),0,0,512,288);
const veil=scene.createLinearGradient(0,0,0,288);
for(const [h,c]of [[0,'#080c21f5'],[.27,'#090b25a1'],[.55,'#0d0d29a1'],[.83,'#090e23e6'],[1,'#080b20ff']])veil.addColorStop(h,c);
scene.fillStyle=veil;scene.fillRect(0,0,512,288);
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
for(const [B,pal]of [[0,arc],[1,silk]]){
 await prepare('rune'+B,'arcane/rune-circle',pal,48);
 await prepare('spark'+B,'arcane/spell-charge',pal,32,-22);
 await prepare('burst'+B,'arcane/mana-burst',pal,48,-28);
}
await prepare('break','arcane/mana-burst',sun,40,-28);
await prepare('stun','status/stunned',null,36,-40);
function effect(g,name,t,x,y,r=1,a=1){
 if(a<=0)return;
 const s=library[name],i=min(s.frames.length-1,floor(sat(t)*s.frames.length));
 g.globalAlpha=sat(a);g.drawImage(s.frames[i],round(x-s.x*r),round(y-s.y*r),round(s.w*r),round(s.h*r));g.globalAlpha=1;
}
const original=ctx(64,64);original.drawImage(boss,0,0);
const srcPx=new Uint32Array(original.getImageData(0,0,64,64).data.buffer);
assert.equal(boss.width,64);
const staff=(x,y)=>y<21?x<25:x<=(y<30?20:y<38?20:y<46?20:21);
const hood=(x,y)=>!staff(x,y)&&y<=32&&x<=(y<26?48:42)&&x>=25;
const cape=(x,y)=>!staff(x,y)&&!hood(x,y)&&x>=39&&y>=34;
function pose(state){
 const {k,lift,slam,stun,hurt,B,energy,burst}=state,pal=B?silk:arc;
 const out=new Uint32Array(96*96),sway=sin(k*tau/60);
 // Fixed feet and grip. The staff leads, then the hood and robe settle.
 function part(mask,ox,oy,a,dx,dy,drag=0){
  const c=cos(a),s=sin(a);
  for(let y=0;y<96;y++)for(let x=0;x<96;x++){
    const u=x-16-ox-dx-drag*sat((y-51)/18),v=y-16-oy-dy;
    const i=round(ox+c*u+s*v),j=round(oy+c*v-s*u);
    if(i<0||j<0||i>=64||j>=64||!mask(i,j))continue;
    const px=srcPx[i+j*64];if(!(px>>>24))continue;
    out[x+y*96]=px;
  }
 }
 const ang=-.04+.045*sway+.22*lift-.85*slam-.52*stun+.21*hurt;
 const dy=round(-4*lift+2*slam+3*stun),dx=round(1+lift-slam+2*hurt);
 // Collar and sleeve overlap the articulated pieces under the hood and staff.
 part((x,y)=>x>=24&&x<=42&&y>=29&&y<=36,32,32,0,0,0);
 part((x,y)=>x>=19&&x<=25&&y>=30&&y<=40,22,35,0,-1,0);
 part(cape,39,36,-.12*lift+.13*stun,0,0,round(2*sway+4*slam));
 part((x,y)=>!staff(x,y)&&!hood(x,y)&&!cape(x,y),32,49,-.025*slam+.04*hurt,0,0);
 part(hood,32,31,.04*lift-.13*slam-.21*stun+.16*hurt,round(hurt*2-2*stun),round(.63*sway-1*lift+3*stun));
 part(staff,18,33,ang,dx,dy);
 const gem=[round(34+dx+17*sin(ang)),round(49+dy-17*cos(ang))];
 for(let i=0;i<out.length;i++){
   const px=out[i];if(!(px>>>24))continue;
   const x=i%96,y=floor(i/96),d=hypot(x-gem[0],y-gem[1]);
   const bright=sat((1-d/30)*energy*.55+burst*.28);
   const lum=((px&255)*.3+(px>>8&255)*.5+(px>>16&255)*.2)/255;
   let value=px&0xff000000;
   for(let q=0;q<24;q+=8){
     const c=(px>>>q)&255,lit=(pal.lit[round(2+lum*6)]>>>q)&255;
     const n=min(255,round((c+(lit-c)*bright)*(1-.21*stun)+hurt*(q===16?64:132)));
     value|=n<<q;
   }out[i]=value;
 }
 const g=ctx(96,96);g.putImageData(new ImageData(new Uint8ClampedArray(out.buffer),96,96),0,0);
 return {img:g.canvas,gem}
}
function stateAt(f,B,path){
 const k=f-f%2,cancel=path==='break',safe=path==='hide';
 const cut=cancel?148:162;
 const hurt=cancel?max(wave(u(k,82,92)),wave(u(k,146,158))):0;
 const stun=cancel?ease(u(k,149,163))*(1-ease(u(k,225,246))):0;
 const energy=ease(u(k,30,100))*.58+.42*ease(u(k,100,146));
 const lift=(.54*ease(u(k,24,46))+.46*ease(u(k,94,116)))*(1-ease(u(k,cut-4,cut+3)));
 const slam=cancel?0:ease(u(k,156,162))*(1-ease(u(k,169,190)));
 const burst=wave(u(k,cut-3,cut+15));
 const power=energy*(1-ease(u(k,cut-2,cut+10)));
 return {k,f,B,path,cancel,safe,lift,slam,stun,hurt,cut,energy:power,burst,pal:B?silk:arc};
}
function embroidery(p,x,y,r,n,C,a,phase,drop=0){
 // A broken chain of five-point stitch clusters, one pixel per knot.
 for(let j=0;j<n;j++){
   const th=tau*j/n+phase,px=x+cos(th)*r,py=y+sin(th)*r+drop*(j%4);
   if(j%4===0)sparkle(p,px,py,1+j%3,C[7],C[4],a);
   else for(let h=-1;h<=1;h++)p.dot(px+h*cos(th),py+h*sin(th),C[h===0?7:4],a);
 }
}
function stitch(p,x0,y0,x1,y1,pal,alpha,sag=0,phase=0){
 const n=max(1,round(hypot(x1-x0,y1-y0)));
 for(let i=0;i<=n;i++){
   const t=i/n,x=x0+(x1-x0)*t,y=y0+(y1-y0)*t+sag*wave(t);
   p.dot(x,y,pal[frac(t*2-phase)<.13?7:4],alpha);
 }
}
function portrait(s,body){
 const {k,B,pal,cut,cancel,energy:E,stun,burst}=s,C=pal.c;
 const g=ctx(132,135),x=65,y=68,ox=x-48,oy=y-48;
 const gx=ox+body.gem[0],gy=oy+body.gem[1],fall=u(k,cut,cut+28);
 const lit=sat(E*2),base=.38+.62*E;
 effect(g,'rune'+B,frac(k/144),x,92,.91,base*(1-.82*stun));
 pixels(g,132,135,p=>{
   p.glow(x,y,54,C[4],.14+E*.4);
   p.glow(x,93,35,C[5],.17+E*.22);
   const fade=1-ease(u(k,cut,cut+27));
   if(B){
     // The controller bar is fixed above the hood. Threads retract upward on interruption.
     const top=round(40-10*E),a=lit*.98;
     for(let j=0;j<5;j++){
       const tx=65+(j-2)*13,ty=top+abs(j-2)*2;
       const x2=x+(j-2)*(17+2*sin(k*.11+j)),y2=81+6*sin(k*.08+j);
       const line=1-ease(u(k,cut,cut+15));
       stitch(p,tx,ty,x2,ty+(y2-ty)*line,C,(a+.36*(1-fall)*+(k>=cut)),3*sin(j+k*.16),k/28);
       if(j<4)stitch(p,tx,ty,tx+13,top+abs(j-1)*2,G,a,0,k/48);
       sparkle(p,tx,ty,3,G[7],C[5],a);
       if(k<cut)sparkle(p,x2,y2,2,C[8],C[3],a);
       if(cancel&&fall>0&&fall<.8){
         const q=sat(fall/.8),h=wave(q),a2=tx+(j-2)*q*5;
         stitch(p,a2,ty+31*q,a2+sin(j*2)*4,ty+31*q+14*(1-q),C,h,1,q);
         sparkle(p,a2,ty+31*q,2,G[7],C[4],h);
       }
     }
   }else{
     const r=30+4*E+9*fall;
     embroidery(p,x,y-3,r,36,C,(.23+.71*lit)*fade,k/130);
     embroidery(p,x,y-3,r-4,12,G,lit*.9,k/130);
     for(let j=0;j<6;j++){
       const th=k/130+tau*j/6,next=th+tau/3;
       stitch(p,x+r*cos(th),y-3+r*sin(th),x+r*cos(next),y-3+r*sin(next),C,.7*E,0,j*.4+k/90)
     }
   }
   for(let j=0;j<24;j++){
     const t=frac(rand(j,1)+k/(80+round(rand(j,5)*30))),a=j*2.4+.53*t;
     const r=31+rand(j,2)*21;
     p.dot(x+r*cos(a),y+22-45*t+r*.24*sin(a),C[6],wave(t)*(.48+.52*E));
   }
 });
 if(k>=cut-6&&k<cut+46)
   effect(g,cancel?'break':'burst'+B,u(k,cut-6,cut+46),x,67,.76,.91);
 g.drawImage(body.img,ox,oy);
 if(E>.02)effect(g,'spark'+B,frac(k/42),gx-9,gy,.58,.65*E);
 pixels(g,132,135,p=>{
   p.glow(gx,gy,13,C[5],.24+.7*E);
   sparkle(p,gx,gy,round(2+3*E),C[8],C[4],.48+.5*E);
   for(let j=0;j<10;j++){
     const t=frac(k/35+j*.31),a=2.4*j+t*.5,r=6+20*(1-t);
     p.dot(gx+cos(a)*r,gy+sin(a)*r,C[7],wave(t)*E);
   }
   if(fall>0&&fall<1)for(let j=0;j<20;j++){
     const a=j*2.4,r=16+fall*(16+rand(j,8)*18),cx=x+cos(a)*r,cy=y+sin(a)*r+(cancel?fall*fall*25:-fall*5);
     const c=cancel?G:C;
     if(j%4===0)sparkle(p,cx,cy,3,c[7],c[4],wave(fall));
     else for(let h=0;h<4;h++)p.dot(cx+h*cos(a),cy+h*sin(a),c[7-h],wave(fall));
   }
   if(burst>0)p.glow(x,y,46,cancel?G[5]:C[5],.51*burst);
 });
 if(stun>0)effect(g,'stun',frac((k-cut)/50),x,41,1,stun);
 return g.canvas
}
// Rows are numbered from the top in the review. Unity's y origin is the bottom.
// Mathf.RoundToInt rounds exact halves to even.
const walls=[9,14,49,54],bossCell=19,heroCell=51,safeCell=57;
const even=n=>abs(n%1-.5)<1e-6?2*round(n/2):round(n);
function blocked(i){
 const dx=i%8-3,dy=floor(i/8)-2,n=max(abs(dx),abs(dy));
 for(let j=1;j<n;j++)if(walls.includes(even(3+dx*j/n)+8*(7-even(5-dy*j/n))))return true;
 return false;
}
assert.deepEqual(Array.from({length:64},(_,i)=>i).filter(blocked),[0,7,8,15,56,57,63]);
const X=i=>13+26*(i%8),Y=i=>13+26*floor(i/8);
const wall=ctx(24,24);wall.imageSmoothingEnabled=true;wall.drawImage(boardRef,661,785,92,86,0,0,24,24);
const shield=ctx(9,10);shield.imageSmoothingEnabled=true;shield.drawImage(boardRef,724,180,26,32,0,0,9,10);
const plain=ctx(26,26);plain.imageSmoothingEnabled=true;plain.drawImage(boardRef,961,175,101,101,0,0,26,26);
function field(s,body){
 const {k,B,pal,cut,cancel,safe,energy:E,stun,burst}=s,C=pal.c;
 const g=ctx(208,208);
 const active=ease(u(k,30,42))*(1-ease(u(k,cut+(cancel?0:24),cut+(cancel?12:49))));
 const warn=ease(u(k,96,108)),issued=!cancel&&k>=162;
 const bx=X(bossCell),by=Y(bossCell);
 g.fillStyle='#090e22';g.fillRect(0,0,208,208);
 for(let i=0;i<64;i++){
   const x=X(i),y=Y(i),shelter=blocked(i);
   g.drawImage(plain.canvas,x-13,y-13);
   g.fillStyle='#0f1631b9';g.fillRect(x-12,y-12,25,25);
   if(walls.includes(i)){g.drawImage(wall.canvas,x-12,y-12);continue}
   if(i===bossCell)continue;
   if(active>0){
     g.globalAlpha=active*(shelter?.76:.4+warn*(.09+.14*sin(k*.27)));
     g.fillStyle=shelter?'#236861':warn>.5?'#a23259':B?'#753d76':'#444898';
     g.fillRect(x-12,y-12,24,24);
     g.globalAlpha=1;
     if(shelter)blit(g,shield.canvas,x+6,y-6,8,9,active);
   }
 }
 pixels(g,208,208,p=>{
  for(let i=0;i<64;i++){
   if(i===bossCell||walls.includes(i))continue;
   const x=X(i),y=Y(i),shelter=blocked(i),r=hypot(x-bx,y-by);
   if(active>0)for(let a of [-1,1])for(let b of [-1,1]){
     for(let j=0;j<4;j++){
       const c=shelter?M[6]:warn>.5?silk.c[6]:C[5];
       p.dot(x+a*(10-j),y+b*10,c,active*.90);p.dot(x+a*10,y+b*(10-j),c,active*.90);
     }
   }
   if(issued&&!shelter){
     const l=wave(u(k,162+r/8,174+r/8));
     if(l<.04)continue;
     p.glow(x,y,18,C[4],.48*l);
     if(!B){
       embroidery(p,x,y,round(3+7*l),12,C,l,.28);
       sparkle(p,x,y,round(4*l),C[8],C[5],l);
     }else{
       for(const side of [-1,1]){
         const h=round(l*10);
         stitch(p,x+side*6,y-h,x+side*3,y+h,C,l,0,k*.07);
         sparkle(p,x+side*3,y+h,2,G[7],C[4],l);
       }
     }
   }
  }
 });
 for(const i of [22,44])blit(g,clock,X(i),Y(i),21);
 blit(g,life,X(40),Y(40),18);
 for(const [j,i] of [29,34].entries()){
   const t=k-34-6*j;
   if(t<0)continue;
   const x=X(i),y=Y(i);
   if(t<32)tile(g,'StarlightSummon',t/2,x,y,50);
   tile(g,'StarlightMothIdle',k/3+j*5,x,y-round(6*(1-ease(u(t,0,16)))),33,ease(u(t,0,11)));
 }
 const cast=frac(k/96);
 effect(g,'rune'+B,cast,bx,by+14,.38,.39+E*.6);
 if(k>=cut-6&&k<cut+36)effect(g,cancel?'break':'burst'+B,u(k,cut-6,cut+36),bx,by,.41,.94);
 blit(g,body.img,bx,by,56);
 if(stun>0)effect(g,'stun',frac((k-cut)/50),bx,by-17,.62,stun);
 pixels(g,208,208,p=>{
   const x=bx+round((body.gem[0]-48)*56/96),y=by+round((body.gem[1]-48)*56/96);
   sparkle(p,x,y,round(1+3*E),C[8],C[4],E);
   p.glow(x,y,9,C[4],E*.62);
   if(B&&E){
     for(const shift of [-1,1])stitch(p,bx+shift*17,by-18,bx+shift*19,by+11,C,E*.9,1,k*.04);
     stitch(p,bx-17,by-18,bx+17,by-18,G,E*.9,0,k*.04);
   }else if(!B&&E)embroidery(p,bx,by,19,16,C,E,k/35);
 });
 const jump=safe&&k>=136,px=X(jump?safeCell:heroCell),py=Y(jump?safeCell:heroCell);
 const change=issued&&!safe?ease(u(k,175,190)):0;
 if(safe&&k>=130&&k<164){
   tile(g,'AstralFold',min(15,(k-130)*.55),X(heroCell),Y(heroCell),44);
   if(jump)tile(g,'AstralUnfold',min(15,(k-136)*.55),px,py,44);
   if(jump)blit(g,player,X(heroCell),Y(heroCell),28,28,.30*(1-u(k,145,162)));
 }
 if(cancel)for(const [j,hit]of [82,148].entries()){
   const t=u(k,hit-13,hit);
   if(t>0&&t<1)tile(g,j?'AstralComet':'AstralSpark',t*8,px,py+(by-py)*t,j?37:29,1,-PI/2);
   if(k>=hit&&k<hit+12)tile(g,j?'AstralCometHit':'AstralSparkHit',(k-hit)*1.3,bx,by,43);
 }
 if(issued&&!safe&&k>166){
   const rise=ease(u(k,166,181)),hold=1-ease(u(k,225,254));
   pixels(g,208,208,p=>{
     if(B){
       const bar=py-24;
       stitch(p,px-12,bar,px+12,bar,G,hold*rise,0,k/50);
       for(const side of [-1,1]){
         const x=px+side*10;
         stitch(p,x,bar,x-side*3,bar+round(24*rise),C,hold,1,k/70);
         sparkle(p,x,bar,2,G[7],C[4],hold*rise);
       }
     }else embroidery(p,px,py,14,12,C,hold*rise,k*.06);
   });
 }
 if(change<1)blit(g,player,px,py,29,29,1-change);
 if(change>0)blit(g,puppet,px,py-round(2*sin((k-177)/10)*change),26,26,change);
 if(issued){
   if(!safe)effect(g,'burst'+B,u(k,171,204),px,py,.35,1-u(k,192,204));
   if(safe)blit(g,shield.canvas,px+7,py-6,11,12);
 }
 return g.canvas
}
const branches=['wave','hide','break'];
function words(s){
 const {k,B,cancel,safe}=s;
 if(k<34)return ['대마법사','인형화 파동을 준비합니다','시전 준비',gold];
 if(cancel&&k>=148){
   if(k<166)return ['주문 취소','누적 피해 3으로 충전이 끊깁니다','피해  3 / 3',gold];
   if(k<232)return ['무력화','대마법사가 한 턴 동안 행동을 쉽니다','행동 불가  1턴',gold];
   return ['자세 회복','다음 충전 주기를 준비합니다','무력화 종료',teal];
 }
 if(k<96)return ['별나방 소환','별나방 두 마리가 전장에 나타납니다','파동까지  2턴',s.pal.pal[6]];
 if(k<162)return ['발동 임박',safe?'아스터가 기둥 뒤 B8로 순간이동합니다':cancel?'피해를 2 더 주면 충전이 끊깁니다':'붉은 칸에서 파동에 맞으면 인형이 됩니다','파동까지  1턴','#ff96ad'];
 if(k<190)return ['인형화 파동','파동이 기둥 뒤의 방패 칸을 비껴갑니다','파동 발동','#ffb0cc'];
 return safe?['파동 회피','아스터가 방패 칸에서 살아남습니다','B8   안전',teal]:['인형화','남은 체력과 관계없이 패배합니다','D7   피격','#ff96ad'];
}
function present(f,B,path){
 const s=stateAt(f,B,path),body=pose(s),k=s.k;
 const layer=ctx(512,288);layer.drawImage(scene.canvas,0,0);
 layer.save();layer.beginPath();layer.rect(0,39,268,175);layer.clip();
 layer.drawImage(portrait(s,body),2,1,264,270);layer.restore();
 const gx=281,gy=36;
 layer.fillStyle='#060a1c';layer.fillRect(gx-2,gy-2,212,212);
 layer.drawImage(field(s,body),gx,gy);
 const g=ctx(1536,864);g.drawImage(layer.canvas,0,0,1536,864);
 const label=(text,x,y,size,color=snow,align='left')=>{
   g.font=size+'px MC';g.fillStyle=color;g.textAlign=align;g.fillText(text,x,y)
 };
 const rect=(x,y,w,h,c)=>{g.fillStyle=c;g.fillRect(x,y,w,h)};
 const [title,desc,warning,color]=words(s);
 label('3 - 3     별빛 성채     /     대마법사',46,55,24,gold);
 label(B?'B    인형술사의 실':'A    별자리 마법진',46,112,36,snow);

 const dmg=s.cancel?(k>=148?3:k>=82?1:0):0;
 const hp=12-dmg;
 label('HP    '+hp+' / 12',616,55,21,gold,'center');
 for(let n=0;n<12;n++)rect(480+n*23,72,20,7,n<hp?'#e8bf7b':'#514256');
 label(title,406,688,39,color,'center');label(desc,406,735,23,'#e0e4f6','center');
 label(warning,846,52,28,color);
 label(s.cancel&&k>=148?(k<232?'주문 차단 성공':'다음 주기 대기'):'충전 중 누적 피해    '+dmg+' / 3',1469,52,22,gold,'right');
 for(let n=0;n<8;n++){
   label('ABCDEFGH'[n],(gx+13+n*26)*3,94,16,dim,'center');
   label(n+1,(gx-8)*3,(gy+13+n*26)*3+6,16,dim,'center');
 }
 if(s.cancel)for(const [j,hit]of [82,148].entries())if(k>=hit&&k<hit+19){
   const t=(k-hit)/19;g.globalAlpha=sat((1-t)*3);
   label('−'+(j+1),(gx+X(bossCell)+18)*3,(gy+Y(bossCell)-7)*3-round(t*40),29,gold);g.globalAlpha=1;
 }
 const cuts=s.cancel?[0,34,96,148,166,232,270]:[0,34,96,162,190,270];
 const labels=s.cancel?['준비','소환 · 충전','발동 임박','주문 취소','무력화','회복']:['준비','소환 · 충전','발동 임박','파동 발동',safeLabel(path)];
 const step=1456/labels.length;
 for(let i=0;i<labels.length;i++){
   const x=round(46+step*i),w=round(step)-11,on=f>=cuts[i]&&f<cuts[i+1];
   rect(x,782,w,4,'#333a59');rect(x,782,round(w*u(f,cuts[i],cuts[i+1])),4,gold);
   label(labels[i],x+w/2,830,22,on?gold:dim,'center');
 }
 return g.canvas
}
function safeLabel(path){return path==='hide'?'회피':'인형화'}
function write(name,img){writeFileSync(join(out,name+'.png'),img.toBuffer('image/png'))}
async function movie(B,path){
 const p=spawn(process.env.FFMPEG||'ffmpeg',['-loglevel','error','-y','-f','rawvideo','-pixel_format','rgba','-video_size','1536x864','-framerate','30','-i','-','-an','-c:v','libx264','-crf','15','-preset','veryfast','-threads','5','-pix_fmt','yuv420p','-g','15','-movflags','+faststart',join(out,'archmage-'+(B?'B':'A')+'-'+path+'.mp4')],{stdio:['pipe','inherit','inherit']});
 const done=once(p,'close');
 for(let i=0;i<270;i++)if(!p.stdin.write(present(i,B,path).data()))await once(p.stdin,'drain');
 p.stdin.end();assert.equal((await done)[0],0)
}
async function montage(){
 const ff=spawn(process.env.FFMPEG||'ffmpeg',['-y','-v','error','-f','rawvideo','-pixel_format','rgba','-video_size','816x444','-framerate','15','-i','-','-filter_complex','split[v][p];[p]palettegen=max_colors=224[pal];[v][pal]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle','-loop','0',join(out,'archmage-comparison.gif')],{stdio:['pipe','inherit','inherit']});
 const done=once(ff,'close');
 for(const [route,start,end]of [['wave',34,202],['break',96,238]])for(let f=start;f<end;f+=2){
   const p=ctx(816,444);
   p.fillStyle='#080d20';p.fillRect(0,0,816,444);p.textAlign='center';
   for(const B of [0,1]){
     const s=stateAt(f,B,route),c=ctx(132,96),x=8+404*B;
     c.drawImage(scene.canvas,67,38,132,96,0,0,132,96);
     c.drawImage(portrait(s,pose(s)),0,12,132,96,0,0,132,96);
     p.drawImage(c.canvas,x+2,56,396,288);
     p.fillStyle=B?'#ffabd2':'#98daff';p.font='24px MC';p.fillText(B?'B    인형술사의 실':'A    별자리 마법진',x+200,37);
   }
   const [title,desc,warning,color]=words(stateAt(f,1,route));
   p.fillStyle=color;p.font='22px MC';p.fillText(title+'    /    '+warning,408,382);
   p.fillStyle=snow;p.font='17px MC';p.fillText(desc,408,416);
   if(!ff.stdin.write(p.canvas.data()))await once(ff.stdin,'drain')
 }
 ff.stdin.end();assert.equal((await done)[0],0)
}
if(mode==='unity'){
 const {bake}=await import('./archmage-unity.mjs');
 await bake({dir:out,ctx,ImageData,srcPx,pose,arc,silk,sun,mint,stitch,embroidery,pixels,sparkle,effect,wave,ease,u,frac,tau,rand});
}else if(mode==='gif')await montage();
else if(mode==='study'){
 const g=ctx(1200,960);
 for(const B of [0,1])for(const [j,[k,path]]of [[12,'wave'],[54,'wave'],[132,'wave'],[165,'wave'],[198,'wave'],[194,'hide'],[150,'break'],[188,'break']].entries()){
   const state=stateAt(k,B,path),body=pose(state),x=600*B+(j%4)*150,y=floor(j/4)*480;
   g.fillStyle='#15142d';g.fillRect(x,y,150,480);
   g.drawImage(portrait(state,body),x+9,y);
   g.drawImage(field(state,body),x,y+146,148,148);
   g.drawImage(body.img,x+3,y+302,144,144);
 }
 write('study',g.canvas);
 for(const [f,B,path]of [[118,0,'wave'],[132,1,'wave'],[182,1,'wave'],[192,1,'break'],[210,1,'wave'],[164,0,'wave'],[192,0,'hide']])write('frame'+f+path,present(f,B,path));
}else for(const B of [0,1])if(mode==='all'||mode===(B?'B':'A'))for(const path of branches)await movie(B,path)
