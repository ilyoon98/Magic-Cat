// From project root: node Docs/VisualReview-2026-12/nox.mjs <pixelfx> <pixelcore> <out-dir> [checks|idle|A|B]
// Uses the project's art, the first frame of eclipse-hall-unity.mp4 for the wall,
// pixelcore 0.2 and pixelfx 5294518. Requires @napi-rs/canvas, ffmpeg and sharp (idle GIF only).
import './nox-cuts.js';
import {createRequire} from 'node:module';
import {pathToFileURL} from 'node:url';
import {join} from 'node:path';
import {writeFileSync,readFileSync} from 'node:fs';
import {spawn,execFileSync} from 'node:child_process';
import {once} from 'node:events';
import assert from 'node:assert/strict';
const {createCanvas,loadImage,ImageData,GlobalFonts}=createRequire(import.meta.url)('@napi-rs/canvas');
const [fxRoot,pcRoot,out,job]=process.argv.slice(2);
const ff=process.env.FFMPEG||'ffmpeg';
const at=(root,file)=>import(pathToFileURL(join(root,file)));
const {createFrame,createFx,clearFrame,composite,painterFor,sparkle,hex}=await at(fxRoot,'src/core/index.js');
const {rampFrom}=await at(pcRoot,'assets/engine/gfx/palette.js');
const R='Assets/Resources/';
GlobalFonts.registerFromPath(R+'Fonts/NanumGothic-Bold.ttf','Nanum');
const img=path=>loadImage(R+path+'.png');
const [hall,hero,idle,slime,hurt,split,small,lunge,holy,marten,eye]=await Promise.all(
 ['Stage/Shared/Arena2','Units/Stage2/Player_Stage2_Board','Portraits/Stage2/Stage2_HP_Idle_Atlas',
 'Units/Stage2/Slime_Stage2','Units/Stage2/Slime_Stage2_Hurt','Units/Stage2/Slime_Stage2_Split',
 'Units/Stage2/SmallSlime_Stage2','Units/Stage2/Slime_Stage2_Lunge','FloorObjects/Shared/HolyGround',
 'Units/Stage2/EclipseMarten','Units/Stage2/Eyeball_Stage2'].map(img));
const seals=await img('Effects/PortraitSeals');
const wall=await loadImage(execFileSync(ff,['-loglevel','error','-i','Docs/VisualReview-2026-12/eclipse-hall-unity.mp4','-vf','crop=66:66:708:318','-frames:v','1','-f','image2pipe','-vcodec','png','pipe:1']));
const icons={};
for(const icon of ['Q','Q_Empowered','E','E_Empowered'])icons[icon]=await img('SkillIcons/Stage2/Stage2_'+icon);
const {sin,cos,PI,abs,round,floor,min,max}=Math, TAU=PI*2;
const sat=x=>max(0,min(1,x)), part=(t,a,b)=>sat((t-a)/(b-a)), ease=u=>u*u*(3-2*u);
const pulse=(f,a,b,c,d)=>ease(part(f,a,b))*ease(part(f,d,c));
const ctx=(w,h)=>{const c=createCanvas(w,h).getContext('2d');c.imageSmoothingEnabled=false;return c};
const c=ctx(1280,720);
const A='#ddedff',D='#ce93ff',L='#ffe291',M='#95edcf',red='#ff9298',ink='#091023',dim='#a1b4d1';
const ramps=[
 [0x182745,0x56688d,0x92b0de,0xb6ebff,0xf3fdff,0xffffff],
 [0x160727,0x3b106a,0x7212c6,0xb348ff,0xe88cff,0xffeaff,0xffffff],
 [0x46233b,0xa04e2b,0xf8a43b,0xffdc6d,0xfff7b2,0xffffec,0xffffff],
 [0x103455,0x127675,0x36d9b2,0x8afed3,0xffffb9,0xffffff],
 [0x55183b,0xb73643,0xf36168,0xffbc90,0xffefa2,0xffffff]
].map(a=>rampFrom(a,9).map(q=>'#'+q.toString(16).padStart(6,'0')));
const colors=ramps.map(a=>a.map(v=>hex(v)));
function rect(x,y,w,h,color,g=c){g.fillStyle=color;g.fillRect(round(x),round(y),round(w),round(h))}
function text(s,x,y,size,col=A,align='center',bold=false){
 c.font=(bold?'bold ':'')+size+'px Nanum';c.textAlign=align;c.textBaseline='middle';c.fillStyle=col;c.fillText(s,round(x),round(y));
}
function put(image,x,y,w,h=w,alpha=1){if(alpha<=0||w<1||h<1)return;c.save();c.globalAlpha=sat(alpha);c.drawImage(image,round(x-w/2),round(y-h/2),round(w),round(h));c.restore()}
const fxCache=new Map(),modules={};
for(const [name,path] of Object.entries({hit:'impacts/hit-spark',mana:'arcane/mana-burst',rune:'arcane/rune-circle',pill:'holy/holy-pillar',smite:'holy/smite',heal:'holy/heal',feather:'holy/feather-burst',dark:'shadow/dark-explosion'}))
 modules[name]=await at(fxRoot,'src/fx/'+path+'.js');
// Replay at a fixed tick rate. Each layer is anchored to a tile or joint, never the camera.
function fx(id,k,x,y,time,s=1,alpha=1,pass){
 const mod=modules[id],{size:[w,h],origin:[ox,oy],duration}=mod.meta;
 if(time<0||time>=duration||alpha<=0)return;
 const key=[id,k,pass].join('/'),frame=round(time*30);
 if(!fxCache.has(key))fxCache.set(key,{fx:createFx(mod,{x:ox,y:oy,palette:ramps[k],light:.6,seed:17}),fr:createFrame(w,h),images:[],n:0});
 const obj=fxCache.get(key);
 if(!obj.images[frame]){
  if(frame<obj.n){obj.n=0;obj.fx=createFx(mod,{x:ox,y:oy,palette:ramps[k],light:.6,seed:17})}
  while(obj.n<frame){obj.fx.update(1/30);obj.n++}
  clearFrame(obj.fr);obj.fx.draw(obj.fr,pass);
  const tmp=ctx(w,h),buf=new Uint8ClampedArray(w*h*4);
  composite(obj.fr,buf);tmp.putImageData(new ImageData(buf,w,h),0,0);
  obj.images[frame]=tmp.canvas;
 }
 put(obj.images[frame],x+(w/2-ox)*s,y+(h/2-oy)*s,w*s,h*s,alpha);
}
const field=createFrame(640,360), scratch=ctx(640,360), buf=new Uint8ClampedArray(640*360*4);
let p,B,f,i;
function flush(){
 composite(field,buf);scratch.putImageData(new ImageData(buf,640,360),0,0);
 c.drawImage(scratch.canvas,0,0,1280,720);clearFrame(field);p=painterFor(field);
}
function star(x,y,a,k,strength=1){
 if(a<=0)return;
 const C=colors[k];p.glow(x/2,y/2,a*2.3,C[4],.35*strength);sparkle(p,x/2,y/2,a,C[8],C[5],strength*.5);
}
function motes(x,y,k,q,r,n,rise=0){
 if(q<=0||q>=1)return;
 const C=colors[k];
 for(let j=0;j<n;j++){
  const a=j*2.399+q*.64,l=r*(.25+.75*((j*31)%17)/17)*(1-(1-q)**3);
  const u=x+cos(a)*l,v=y+sin(a)*l*.83-rise*q;
  if(j%5===0&&q<.74)star(u,v,(j%3+1)*sin(q*PI),k);
  else p.dot(u/2,v/2,C[3+j%6],1-q*q);
 }
}
// A compact silver bolt, a hooked umbral lance, and a sun-white comet.
const points=[
 ['...3......','...65.....','..36775...','1567888753','..36775...','...65.....','...3......'],
 ['3.................','.53...............','..6443............','...721443.........','..46112224453.....','.5732111133577543.','456777777788888885','.5732111133577543.','..46112224453.....','...721443.........','..6443............','.53...............','3.................'],
 ['....3.......','....5.......','...363......','...575......','..568653....','357888887653','..568653....','...575......','...363......','....5.......','....3.......']];
function bolt(x0,y0,x1,y1,q,k,big=false,bow=0){
 if(q<0||q>1)return;
 const dx=x1-x0,dy=y1-y0,len=Math.hypot(dx,dy),C=colors[k],size=(big?1.32:.9)*(B?1.2:.9);
 const r=(big?(B?232:115):(B?127:66)),t=q*len;
 const pt=(l,h)=>[(x0+dx*l/len-dy*h/len)/2,(y0+dy*l/len+dx*h/len-bow*sin(PI*l/len))/2];
 for(let j=0;j<min(r,t);j+=1){
  const a=1-j/r;
  const wave=sin(j*.095+f*.55)*(1-a*.64)*(big?17:10);
  for(let z=-floor(size*a*2);z<=floor(size*a*2);z++){
   const [x,y]=pt(t-j,z*2);p.dot(x,y,C[z===0?7:abs(z)===1?4:2],a);
  }
  if(B||big)for(const sign of [-1,1]){
   const [x,y]=pt(t-j,wave*sign);
   p.dot(x,y,C[sign===1?5:3],a);if(j%13===0)p.glow(x,y,8,C[3],.25*a);
  }
  if((j+f)%7===0){const [x,y]=pt(t-j,sin(j*7+f)*16);p.dot(x,y,C[5],a)}
 }
 const glyph=points[k], [ex,ey]=pt(t,0);p.glow(ex,ey,size*17,C[4],.75);
 for(let b=0;b<glyph.length;b++)for(let a=0;a<glyph[b].length;a++){
  const v=glyph[b][a];if(v==='.')continue;
  for(let u=0;u<size;u++)for(let j=0;j<size;j++){
   const [x,y]=pt(t+2*((a-glyph[b].length*.7)*size+u),2*((b-floor(glyph.length/2))*size+j));
   p.dot(x,y,C[+v]);
  }
 }
}
const X=a=>346+a*84,Y=b=>150+b*84,y=Y(3),hx=X(1),target=X(5);
// Keep the original, full atlas cell at a fixed integer scale and origin.
// Only a health change restarts idle, with durations from BattlePortraitAnimation's manifest.
const manifest=JSON.parse(readFileSync(R+'Portraits/Stage2/Stage2_HP_Idle_Atlas_Timing.json','utf8'));
assert.equal(idle.width,manifest.atlasWidth);
assert.equal(idle.height,manifest.atlasHeight);
const cycles=new Map();
for(const {hp,frames} of manifest.animations){
 if(!hp)continue;
 const duration=frames.reduce((sum,frame)=>sum+frame.durationMs,0);
 assert.equal(duration,2400);
 for(const frame of frames){
  assert(frame.durationMs>0&&frame.x+frame.width<=idle.width&&frame.y+frame.height<=idle.height);
  assert.equal(frame.width,manifest.frameWidth);
  assert.equal(frame.height,manifest.frameHeight);
 }
 cycles.set(hp,{frames,duration});
}
// A real hit uses the one-shot first, then starts the destination HP idle at frame zero.
const hitDuration=manifest.hit.reduce((total,cell)=>total+cell.durationMs,0);
function portrait(g,hp,ms,cx,top,damaged=false){
 const {frames:rest,duration}=cycles.get(hp);
 const hitting=damaged&&ms<hitDuration;
 const frames=hitting?manifest.hit:rest;
 let t=hitting?ms:(ms-(damaged?hitDuration:0))%duration;
 for(const {x,y,width,height,durationMs} of frames){
  if(t<durationMs){
   g.drawImage(idle,x,y,width,height,cx-width,top,width*2,height*2);
   return;
  }
  t-=durationMs;
 }
}
function boardNox(x,z,size){
 c.save();c.imageSmoothingEnabled=true;c.imageSmoothingQuality='high';
 put(hero,x,z,size);c.restore();
}
async function idlePreview(){
 const g=ctx(672,360);
 // Avoid 10 ms GIF frames, which browsers may hold for 100 ms.
 const sharp=createRequire(import.meta.url)('sharp');
 const ticks=new Set([0]);
 for(const {frames} of cycles.values()){
  let t=0;
  for(const frame of frames){t+=frame.durationMs;ticks.add(t)}
 }
 const starts=[...ticks].sort((a,b)=>a-b);
 const images=[],delay=[];
 for(let j=0;j<starts.length-1;j++){
  const t=starts[j],end=starts[j+1];
  const interval=20*(round(end/20)-round(t/20));
  if(!interval)continue;
  delay.push(interval);
  for(const hp of [3,2,1]){
   const cx=112+(3-hp)*224;
   rect(cx-112,0,224,360,ink,g);
   rect(cx-110,2,220,356,'#131e35',g);
   portrait(g,hp,t,cx,8);
   g.font='18px Nanum';g.fillStyle=A;g.textAlign='center';g.fillText('HP  '+hp+' / 3',cx,338);
  }
  images.push(Buffer.from(g.canvas.data()));
 }
 await sharp(Buffer.concat(images),{raw:{width:672,height:360*images.length,pageHeight:360,channels:4}})
   .gif({delay,loop:0,dither:0,effort:6}).toFile(join(out,'nox-idle.gif'));
}
function bar(x,y,hp,capacity,w=60){
 rect(x-w/2-2,y-2,w+4,11,'#151120');
 for(let j=0;j<capacity;j++){
  rect(x-w/2+j*w/capacity,y,w/capacity-1,7,j<hp?'#d89e60':'#513643');
  if(j<hp)rect(x-w/2+j*w/capacity,y,w/capacity-1,2,'#ffe4a0');
 }
}
const numbers=[];
function damage(x,yy,n,age,k){
 if(age<0||age>21)return;
 numbers.push(()=>{c.save();c.globalAlpha=part(age,22,15);
 const z=yy-34-21*(1-(1-age/21)**3),size=age<4?29:24;
 const txt=(n<0?'-':'+')+abs(n);
 c.lineWidth=5;c.strokeStyle='#120e21';c.font='bold '+size+'px Nanum';c.textAlign='center';c.textBaseline='middle';
 c.strokeText(txt,x,z);c.fillStyle=[A,'#f4caff','#fff3b9',M,red][k];c.fillText(txt,x,z);c.restore()});
}
function enemy(x,yy,hit=999,k=0,amount=1,sprite=slime,health=sprite===eye?2:3){
 const age=f-hit,hp=health-(age>=0?amount:0),cap=sprite===eye?2:3;
 const recoil=pulse(age,-1,1,2,8);
 if(hp>0||age<4){
  put(recoil&&sprite===slime?hurt:sprite,x+6*recoil,yy-6*recoil-6,80,80);
  if(hp>0)bar(x,yy+30,hp,cap);
  if(age>=0&&age<3)p.glow(x/2,yy/2,17,colors[k][5],.9);
 }
 damage(x+12,yy,-amount,age,k);
 if(age>=0&&age<=17){
  fx('hit',k,x,yy+20,age/32,B?1.07:.82);
  motes(x,yy,k,part(age,0,17),B?56:33,B?17:7);
 }
}
function mark(x,z,k,a){
 if(a<=0)return;
 const C=ramps[k];c.save();c.globalAlpha=a;
 rect(x-41,z-41,82,82,C[4]+'29');
 for(const dx of [-1,1])for(const dy of [-1,1]){
  const u=x+dx*38,v=z+dy*38;
  rect(u,v,-dx*11,-dy*3,C[6]);rect(u,v,-dx*3,-dy*11,C[6]);
 }
 c.restore();
}
const backdrop=ctx(1280,720);
backdrop.imageSmoothingEnabled=true;backdrop.drawImage(hall,0,0,1280,720);backdrop.imageSmoothingEnabled=false;
rect(0,0,1280,720,'#060a23a8',backdrop);
rect(0,0,1280,76,'#090f21f5',backdrop);rect(0,75,1280,1,'#405074',backdrop);
rect(0,644,1280,76,'#090f21f5',backdrop);rect(0,644,1280,1,'#405074',backdrop);
for(const [x,w] of [[20,260],[998,262]]){
 rect(x,105,w,510,'#495475',backdrop);rect(x+1,106,w-2,508,'#0c1429f0',backdrop);
}
rect(298,102,684,516,'#546582',backdrop);rect(300,104,680,512,'#121e30',backdrop);
for(let b=0;b<6;b++)for(let a=0;a<8;a++){
 const x=X(a)-41,z=Y(b)-41;
 rect(x,z,82,82,(a+b)%2?'#364356':'#394759',backdrop);
 rect(x,z,82,1,'#4a5769',backdrop);
}
function hud(title,desc,steps,times,start,g0,g1,icon,mode,hp,k){
 const accent=[A,D,L,M,red][k],progress=part(f,16,28);
 text('MAGIC CATS',38,38,22,L,'left',true);text('02    월식 회랑',235,38,20,A,'left');
 text('녹스   /   '+title,640,38,27,'#ffffff','center',true);
 text(B?'B    쌍월의 잔광':'A    한 줄기 빛',1237,38,21,B?D:A,'right');
 text('SCENE   '+String(i+1).padStart(2,'0')+'   /   '+noxCuts.length,150,149,16,dim);
 if(icon)put(icons[icon],150,232,106);
 else if(i>=8&&i<=10)put(holy,150,229,86);
 else if(i===12)put(slime,150,226,112);
 else boardNox(150,227,112);
 text(title,150,316,28,'#ffffff','center',true);
 text(desc,150,359,17,accent);
 rect(46,400,208,1,'#3a4b6c');
 const beat=f<times[1]?0:f<times[2]?1:2;
 for(let j=0;j<3;j++){
  const top=445+j*55;
  if(j===beat){rect(36,top-22,228,44,accent+'18');rect(36,top-22,3,44,accent)}
  text('0'+(j+1),54,top,15,j===beat?accent:dim,'left');
  text(steps[j],90,top,17,j===beat?'#ffffff':dim,'left');
 }
 const shade=mode==='흑'?D:mode==='백'?L:A;
 text('흑백마법사   녹스',1129,133,20,A);
 const since=i===8&&f>=24?24:i===12&&f>=23?23:0;
 const age=(f-since)*1000/30,hurt=i===12&&f>=23;
 if(hp<3&&(!hurt||age>=hitDuration)){
  c.save();c.globalAlpha=.60;
  c.drawImage(seals,(4-hp)*192,0,192,192,1004,203,250,250);
  c.restore();
 }
 portrait(c,hp,age,1129,169,hurt);
 text('HP',1023,505,17,dim,'left');
 for(let n=0;n<3;n++){
  const rows=['.##.##.','#######','#######','.#####.','..###..','...#...'];
  rows.forEach((row,a)=>[...row].forEach((v,b)=>{if(v==='#')rect(1064+35*n+3*b,496+3*a,3,3,n<hp?'#ff9797':'#48526a')}));
 }
 text(hp+' / 3',1231,505,17,A,'right');
 const gauge=round(g0+(g1-g0)*ease(progress));
 const label=i===11?'소모 없음':i===4||i===6?f<17?'강화 준비':'Q · E  초기화':icon&&f>=17?icon+'  대기 2턴':gauge===0||gauge===100?'강화 준비':'마력 균형';
 text(mode+'  '+gauge,1023,553,18,shade,'left');text(label,1232,553,16,dim,'right');
 rect(1025,575,104,9,'#913ece');rect(1129,575,104,9,'#ffe189');
 for(let a=1;a<=3;a++)rect(1025+52*a,575,2,9,ink);
 const pos=1025+208*gauge/100;
 for(let n=-5;n<=5;n++)rect(pos-(5-abs(n))*1.5,579+n*2,(6-abs(n))*3,2,'#ffffff');
 text('시안  ·  전투 장면 확대',38,681,17,dim,'left');
 text(g0===g1?'게이지 유지  '+g1:'마력 균형   '+g0+'   →   '+g1,1242,681,17,shade,'right');
 for(let j=0;j<noxCuts.length;j++)rect(327+j*45,678,39,5,j<i?'#7082a0':j===i?accent:'#303d58');
 rect(327+i*45,676,39*(f+1)/72,9,accent);
}
function draw(cut,frame,b){
 i=cut;f=frame;B=b;numbers.length=0;
 c.drawImage(backdrop.canvas,0,0);clearFrame(field);p=painterFor(field);
 const [title,desc,steps,times,initial,g0,g1,icon]=noxCuts[i];
 const mode=f<17||!icon||i===11?initial:icon[0]==='Q'?'흑':'백';
 const k=[0,1,2,1,1,2,2,2,3,2,2,4,4,0][i],power=i===4||i===6;
 const hp=i===8&&f<24?2:i===12&&f>=23?1:3;
 hud(...noxCuts[i],mode,hp,k);
 const step=ease(part(f,10,24)),walk=i===8||i===9;
 const x=walk?X(3+step):i===13?640:hx,z=i===13?360:y;
 if(i<=7||i===13){
  const aura=i===13?pulse(f,1,16,48,68):pulse(f,0,11,20,36);
  fx('rune',k,x,z+33,f/30,B?1.13:.8,aura*(B?.98:.55));
  if(B&&i>=3&&i<=7)fx('mana',k,x,z+20,(f-13)*.06,.72,.76);
 }
 if(i<3){
  if(i===2)c.drawImage(wall,X(3)-41,y-41,82,82);
  mark(target,y,k,pulse(f,0,6,28,32));
  if(i===2){
   const q=pulse(f,1,9,27,32);
   star(target,y-49-15*(1-q),7*q,2);
   if(B)fx('pill',2,target,y+18,f*.072,.81,q*.6);
  }
  if(i===1){
   enemy(target,y-84,39,1,1,eye);enemy(target,y+84,39,1,1,marten);
   for(const sign of [-1,1]){
    bolt(target,y,target,y+84*sign,(f-32)/7,1,false,0);
    if(B&&f>=32&&f<=42)motes(target,y+sign*52,1,part(f,32,42),33,14);
   }
   if(f>=46){
    const q=part(f,46,64);
    if(q<1)c.drawImage(split,floor(q*13)*96,0,96,96,target-72,y-72,144,144);
    if(f>=50)for(const sign of [-1,1]){
     const u=part(f,50,64),xx=target+84*sign*u;
     put(small,xx,y-41*sin(u*PI),40+u*22,40+u*22,u*3);
     if(u===1)bar(xx,y+30,1,1,38);
    }
   }
  }
  enemy(target,y,31,k,1,slime,i===1?1:3);
  if(i===0)enemy(X(7),y);
  bolt(hx+16,y,target,y,(f-17)/14,k);
  if(B&&i===1)fx('dark',1,target,y+27,(f-28)*.175,.53,part(f,45,39));
  if(i===2&&B)fx('smite',2,target,y+22,(f-27)*.135,.98,part(f,47,42));
 }
 if(i===3||i===4){
  for(const lane of (power?[-1,0,1]:[0])){
   const yy=y+84*lane;
   for(let a=2;a<8;a++){
    const start=17+4*(a-1);
    mark(X(a),yy,1,pulse(f,0,10,start-2,start+3)*.55);
   }
   if(lane!==0){
    bolt(hx,y,hx,yy,(f-4)/10,1);
    star(hx,yy,pulse(f,7,14,17,21)*6,1);
   }
   if(lane===0){enemy(X(3),yy,25,1,power?2:1);enemy(X(6),yy,37,1,power?2:1)}
   else enemy(X(lane<0?4:5),yy,lane<0?29:33,1,2,lane<0?marten:slime);
   const q=(f-17)/24;
   if(B&&q>=0&&q<1.43)for(let j=0;j<=min(251,q*252);j++){
    const a=part(q*252-j,217,0);
    const u=hx/2+j,v=yy/2+sin(j*.17+f*.55)*3;
    p.dot(u,v,colors[1][3],a*.62);
    if(j%9===0)p.glow(u,v,11,colors[1][4],.24*a);
   }
   bolt(hx,yy,X(7),yy,q,1,true);
   if(B)fx('mana',1,X(7),yy+14,(f-38)*.095,.48,.72);
  }
 }
 if([5,6,7,11].includes(i)){
  const stop=i===11;
  for(const [a,b] of [[0,0],[1,0],[0,-1],[-1,0],[0,1],[2,0],[0,-2],[-2,0],[0,2]]){
   const d=abs(a)+abs(b);if(!power&&d>1)continue;
   const xx=X(4+a),yy=y+84*b,birth=26+d*5;
   mark(xx,yy,k,pulse(f,0,9,stop?28:birth,stop?40:birth+5)*.8);
   if(stop){put(holy,xx,yy,64);continue}
   if(B)fx('pill',2,xx,yy+8,(f-birth+4)*.165,d===0?.86:.49,.65);
   if(d)bolt(X(4+a*(d-1)/d),y+84*b*(d-1)/d,xx,yy,(f-birth+5)/5,2);
   const r=part(f,birth-1,birth+5),s=64*r+11*sin(PI*r);
   if(i!==7||d)put(holy,xx,yy,s);
   motes(xx,yy,2,part(f,birth-2,birth+18),B?48:32,B?18:7,14);
   star(xx,yy,pulse(f,birth-4,birth,birth+2,birth+10)*6,2);
  }
  if(!stop)bolt(hx+16,y,X(4),y,(f-17)/9,2,false,B?62:26);
  else if(f>=15&&f<=41){
   rect(542,298,280,54,'#1b1227f2');text('설치할 공간이 없습니다',682,325,19,red);
  }
  if(i===7){
   enemy(X(4),y,26,2);fx('smite',2,X(4),y+28,(f-22)*.135,B?1.02:.71);
  }
 }
 if(i>=8&&i<=10){
  const u=X(4),q=part(f,24,35);
  put(holy,u,y,66*(1-q));
  if(i===8){
   fx('heal',3,u,y+40,(f-23)*.043,1.55,1,'back');
   if(B)fx('feather',2,u,y,(f-24)*.077,1.22,.75);
   damage(u+24,y,1,f-24,3);
  }
  if(i===9)motes(u,y,2,part(f,24,40),33,9);
  if(i===10){
   enemy(X(5-step),y-18*sin(PI*step),24,2);
   fx('smite',2,u,y+32,(f-20)*.135,B?1.23:.78);
   if(B)fx('pill',2,u,y+26,(f-20)*.113,.77,.7);
  }
 }
 if(i===12){
  const q=pulse(f,11,23,24,39);
  const xx=X(2)-48*q,yy=y-27*sin(q*PI);
  c.drawImage(lunge,64*(f<16?0:f<23?1:2),0,64,64,xx-40,yy-44,80,80);
  bar(xx,yy+30,3,3);damage(hx,y,-2,f-23,4);
 }
 if(i===13){
  for(const side of [-1,1]){
   const q=(f-10)/21;
   if(q>=0&&q<=1)bolt(x+side*54,z+16,x,z-63,q,side<0?1:2,false,36);
  }
  star(x,z-63,7*pulse(f,29,32,36,49),2);
  if(B)fx('feather',2,x,z,(f-27)*.075,1.92,.93);
  fx('pill',2,x,z+35,(f-23)*.091,1.16,B?.74:.36);
 }
 flush();
 boardNox(x,z,96);
 if(i===8)fx('heal',3,X(4),y+40,(f-23)*.043,1.55,1,'front');
 if(i===12)fx('hit',4,hx,y+19,(f-23)*.029,1.25);
 if(i<=7&&B)star(hx+22,y,6*pulse(f,13,17,18,24),k);
 flush();for(const n of numbers)n();
}
if(job==='idle')await idlePreview();
else if(job==='checks'){
 for(const [i,f] of [[0,23],[1,35],[1,58],[2,31],[3,31],[4,33],[5,34],[6,38],[7,28],[8,37],[9,12],[10,25],[11,26],[12,26],[13,31]]){
  draw(i,f,true);writeFileSync(join(out,'nox'+i+'-'+f+'.png'),c.canvas.toBuffer('image/png'));
 }
}else for(const version of (job?[job]:['B','A'])){
 const proc=spawn(ff,['-loglevel','error','-y','-f','rawvideo','-pixel_format','rgba','-video_size','1280x720','-framerate','30','-i','-','-an','-c:v','libx264','-threads','4','-crf','15','-pix_fmt','yuv420p','-preset','veryfast','-g','24','-movflags','+faststart',join(out,'nox-'+version+'.mp4')],{stdio:['pipe','inherit','inherit']});
 const done=once(proc,'close');
 for(let scene=0;scene<noxCuts.length;scene++)for(let frame=0;frame<72;frame++){
  draw(scene,frame,version==='B');
  if(!proc.stdin.write(Buffer.from(c.canvas.data())))await once(proc.stdin,'drain');
 }
 proc.stdin.end();assert.equal((await done)[0],0);console.log(version,'rendered');
}
