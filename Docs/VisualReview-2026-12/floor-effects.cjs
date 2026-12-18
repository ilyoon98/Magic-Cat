// Magic Cats • Stage 1 floor effect study. Node renderer, independent of Unity gameplay.
// Run from the repository root with @napi-rs/canvas available and ffmpeg on PATH.
const fs=require('fs'), path=require('path'), {spawn}=require('child_process');
const {createCanvas,loadImage,GlobalFonts}=require('@napi-rs/canvas');
const res='Assets/Resources/',out=process.env.PREVIEW_DIR||__dirname;
GlobalFonts.registerFromPath(res+'Fonts/NanumGothic-Bold.ttf','Nanum');
const C=createCanvas(1280,720),c=C.getContext('2d'),art={};
const {sin,cos,PI,round,pow,abs,min,max}=Math, tau=2*PI;
const sat=x=>min(1,max(0,x)), ease=t=>1-pow(1-sat(t),3), smooth=t=>sat(t)**2*(3-2*sat(t));
const colors=['#ff9045','#a1f663','#5ecfff','#ffc562'];
const titles=['불  ·  화상','나무 + 불  ·  전도','물  ·  밀치기','물 + 땅  ·  땅벽 충돌'];
const descriptions=['밟으면 화상이 붙고 다음 적 턴에 피해를 입습니다.','나무를 밟은 뒤 불을 밟으면 전도가 소모되고 화상 피해가 두 배가 됩니다.','루미에게서 멀어지는 방향으로 밀려나 맵 끝에 부딪힙니다.','땅은 밟을 수 없는 벽입니다. 물에 밀려 땅벽에 부딪히면 충돌 피해가 두 배가 됩니다.'];
const events=['화상 발동','전도 → 화상 2배','맵 끝 충돌','땅벽 충돌'];
const damage=[1,2,2,4],touch=.80,ignite=1.79,hit=[2.04,2.62,1.17,1.02],duration=3.6,fps=30;
function box(x,y,w,h,col){c.fillStyle=col;c.fillRect(round(x),round(y),round(w),round(h))}
function label(s,x,y,z,color='#f8f4df',align='center',stroke=false){
 c.font='bold '+z+'px Nanum';c.textBaseline='middle';c.textAlign=align;
 if(stroke){c.lineJoin='round';c.lineWidth=5;c.strokeStyle='#101423';c.strokeText(s,round(x),round(y))}
 c.fillStyle=color;c.fillText(s,round(x),round(y))
}
function fade(a,fn){c.save();c.globalAlpha*=sat(a);fn();c.restore()}
function star(x,y,r,color){
 for(let j=-r;j<=r;j++){let w=round(r*.56*pow(1-Math.sqrt(abs(j)/r),2));box(x-w,y+j,1+w*2,1,color)}
}
function glow(x,y,r,color){
 const g=c.createRadialGradient(x,y,1,x,y,r);g.addColorStop(0,color);g.addColorStop(1,color.slice(0,7)+'00');box(x-r,y-r,2*r,2*r,g)
}
function oval(x,y,rx,ry,color,thick=2,from=0,to=tau){
 for(let i=from;i<to;i+=1/max(1,rx))box(x+rx*cos(i),y+ry*sin(i),thick,thick,color)
}
function drawImage(img,x,y,w,h=w,aa=true){
 c.imageSmoothingEnabled=aa;c.drawImage(img,round(x-w/2),round(y-h/2),round(w),round(h));c.imageSmoothingEnabled=false
}
function tile(x,id,t,alpha=1){
 fade(alpha,()=>{
  let col=colors[id];box(x-50,127,100,100,col+'32');
  for(let a of [-1,1])for(let b of [-1,1]){
   box(x+a*48,177+b*48,-a*15,-b*3,col);box(x+a*48,177+b*48,-a*3,-b*15,col)
  }
  glow(x,178,54,col+'55');
  drawImage(art[id],x,177+(id===3?0:sin(t*6)*2),id===3?95:76);
 })
}
function scene(k,t){
 drawImage(art.forest,302,173,640,360);box(-15,-15,640,390,'#051b317a');
 for(let j=-1;j<=1;j++)for(let i=-2;i<=2;i++){
  let x=302+i*104,y=177+j*104;
  fade(j===0?.87:.36,()=>{
   box(x-52,y-52,104,104,'#102638');box(x-50,y-50,101,101,(i+j)%2?'#295351':'#2e605c');
   box(x-50,y-50,101,2,'#94cdb779');box(x-1,y-1,3,3,'#91ceab88')
  })
 }
 for(let j=0;j<18;j++)fade(.42+.34*cos(j*8+t*2),()=>star((j*173)%592,52+(j*131)%268+sin(t*2+j)*5,2,'#ffe096'));
 if(k===2){
  for(let i=0;i<7;i++)box(562,127+i*15,4,9,'#f1d99b');
 }
 box(65,211,58,8,'#062331bb');
 c.save();c.translate(94,169+sin(t*4)*1.5);c.scale(-1,1);drawImage(art.lumi,0,0,100);c.restore();
}
function scatter(x,y,count,r,p,pal,up=0){
 if(p<0||p>=1)return;
 for(let i=0;i<count;i++){
  const a=i*2.4+.21,q=sat(p*(1+(i%4)*.115)),d=(.48+.52*((i*17)%19)/18)*r*ease(q);
  let u=x+d*cos(a),v=y+sin(a)*d*.68-up*q+12*q*q;
  const s=round((i%3+3)*(1-q*q));
  if(s<1)continue;
  if(i%4===0)star(u,v,s+1,pal[i%pal.length]);
  else box(u,v,s,s,pal[i%pal.length]);
 }
}
function flare(x,y,a,b){
 const p=a/(b?.72:.40);if(p<0||p>1)return;
 const scale=(b?1:.59)*Math.sin(pow(p,.64)*PI);
 glow(x,y-21,82*scale+2,'#ff6011dd');
 for(let i=-3;i<=3;i++){
 const h=scale*(i===0?39:56+28*cos(i*5+a*13)),w=12*scale;
  for(let j=0;j<h;j+=3){
   let f=j/h,xx=x+i*12*scale+sin(j*.11-i+a*12)*5*f+i*f*3,ww=w*(1-f)**.66;
   box(xx-ww,y-j,2*ww+1,4,'#f44a25');
   if(f<.76)box(xx-ww*.65,y-j,ww*1.3,4,'#ff9c16');
   if(f<.45)box(xx-ww*.4,y-j,ww*.8,4,'#fff399');
   if(f<.2)box(xx-ww*.27,y-j,ww*.54,4,'#fffdd9');
  }
 }
 scatter(x,y-30,b?26:11,b?82:53,p,['#ff8a22','#ffed8c','#ff5f27'],75)
}
function leaves(x,y,a,b){
 const p=a/(b?.78:.47);if(p<0||p>=1)return;
 const go=ease(p*1.8),opacity=1-smooth((p-.5)*2);
 fade(opacity,()=>{
  glow(x,y-24,68,'#7af33380');
  for(let side of [-1,1]){
   const n=b?36:17;
   for(let j=0;j<n*go;j++){
    let u=j/n,xx=x+side*(16+33*sin(u*PI*.92)),yy=y-u*(b?98:49);
    box(xx-2,yy,6,5,'#28804a');box(xx-2,yy,3,3,'#c5ff66');
    if(j%7===4){
     c.save();c.translate(xx,yy);c.rotate(side*.69);
     for(let i=0;i<22;i+=2){let w=round(6*sin(i*PI/22));box(-w,-i,w,2,'#56cc2c');box(0,-i,w,2,'#b8ff57')}
     c.restore()
    }
   }
  }
 });
 scatter(x,y-24,b?23:9,70,p,['#75dc47','#cff885','#faf899'],65);
 if(b&&p<.66)fade(1-p/.66,()=>oval(x,y-93,19+28*ease(p*2),16+23*ease(p*2),'#baff64',3))
}
function water(x,y,a,b,travel,atWall){
 let p=a/(b?.69:.48);if(p<0||p>=1)return;
 let h=(b?88:43)*Math.sin(PI*pow(p,.65)),cx=x+travel*(b?.88:.6);
 const strength=1-smooth((p-.68)/.32);
 fade(strength,()=>{
  for(let i=0;i<=40;i++){
   const u=i/40,v=(.32+.64*sin(PI*u)**.74)*h,xx=cx-54+u*91;
   const rise=v*(.68+.26*sin(u*8+p*4));
   box(xx,y-rise,4,rise+4,'#115dde');
   box(xx,y-rise,4,8+rise*.45,'#10aeff');box(xx,y-rise,4,7,'#58e4ff');box(xx,y-rise,4,3,'#ecffff')
  }
  if(b){
   for(let i=0;i<=44;i++){
    let v=i/44,ang=PI+v*3.98,r=1-.55*v;
    let xx=cx+4+cos(ang)*63*r,yy=y-h*.54+sin(ang)*h*.56*r;
    let w=16-11*v;
    box(xx-w,yy-w,w*2,w*2,'#18a4ff');box(xx-w,yy-w,w*2,5,'#85efff');box(xx-w,yy-w,w,2,'#ebffff');
   }
   for(let j=0;j<3;j++)for(let i=0;i<40;i++){
    let ang=PI+.076*i,u=1-i*.012;
    const px=cx+5+(62-j*10)*cos(ang)*u,py=y-h*(.52-(.55-.085*j)*sin(ang)*u);
    box(px,py,3,3,['#edfaff','#7eefff','#246ee7'][j]);
    if(!j&&i%5===1)box(px-3,py-sin(i)*6,6,5,'#edffff')
   }
   for(let i=0;i<7;i++)box(cx-53-i*9,y-4-i*4,29+i*5,3,i%2?'#44d9ff':'#a9f5ff')
  }
  scatter(cx,y-27,b?28:12,b?95:62,p,['#ecffff','#16abff','#81ecff'],52);
  if(atWall)glow(x+travel+32,y-28,44,'#fff39a99')
 })
}
function hitMark(k,x,y,a,b){
 let p=a/.43;if(p<0||p>=1)return;
 let col=colors[k===1?0:k],r=(k===0?47:73)*ease(p*1.9);
 if(k===3){
  fade(1-p,()=>{glow(459,173,72,'#ffb128ec');oval(459,174,14+r*.36,25+r*.58,'#ffd56a',4)});
  scatter(458,171,b?27:12,97,p,['#ffcb59','#ef8833','#ffffac'],14)
 }
 fade(1-p,()=>{if(k>0)oval(x,y,r,r,col,3);glow(x,y,51,col+'b3')});
 if(p<.54){
  c.save();c.translate(x,y);c.rotate(-.63);
  for(let q=0;q<(k>0?2:1);q++){
   const len=(k===0?38:65)*(1-p);
   box(-len,-4,len*2,8,col);box(-len-4,-1,len*2+8,3,'#fffad7');c.rotate(1.39)
  }
  c.restore()
 }
 scatter(x,y,k===0?7:14,k===0?54:84,p,[col,'#fffdeb',k>=2?'#93edff':'#ffbe61'])
}
function drawPanel(k,t,b){
 const left=b?652:24,top=156,accent=b?'#ffc679':'#7bf0d3';
 box(left,104,604,52,'#172638');box(left,104,52,52,accent);
 label(b?'B':'A',left+26,130,27,'#0b1522');
 label(b?'원소 폭발':'발밑 반응',left+71,130,23,'#fffbf2','left');
 label(b?'몬스터를 감싸는 큰 움직임':'짧고 선명한 작은 움직임',left+583,130,16,'#bccddd','right');
 c.save();c.beginPath();c.rect(left,top,604,350);c.clip();c.translate(left,top);
 const age=t-touch,dt=t-hit[k],waterStage=k>=2,wall=k===3;
 const move=smooth((age+.36)/.36),step=k===1?smooth((t-ignite+.36)/.36):0;
 const progress=waterStage?sat(age/(hit[k]-touch)):0;
 const travel=(wall?104:208)*progress;
 const attack=dt>=0&&dt<.43;
 const recoil=attack?pow(1-sat((dt-(k===0?.025:.08))/.30),2):0;
 if(attack){let d=recoil*(k===0?1:4);c.translate(round(d*cos(dt*82)),round(d*.38*sin(dt*64)))}
 scene(k,t);
 if(!wall&&k===2&&dt>=0)fade(1-dt/.39,()=>box(559,125,7,104,'#a0ebff'));
 if(wall)tile(510,3,t);
 if(age<.10)tile(302,min(k,2),t,1-sat(age/.1));
 if(k===1&&t<ignite+.10)tile(198,0,t,1-sat((t-ignite)/.1));
 const x=406-104*(move+step)+travel,walk=sin(move*PI)+sin(step*PI),jump=sin(progress*PI);
 const xx=x+recoil*(waterStage?-13:k===1?15:7), yy=217-10*walk-jump*(b?18:9)-5*recoil;
 const burn=k===0?age:k===1?t-ignite:-1,conduct=k===1&&age>=0&&t<ignite;
 if(age>=0&&age<.48)fade(1-age/.48,()=>{
  let r=22+(b?50:26)*ease(age/.48);oval(302,208,r,r*.32,colors[min(2,k)],3);
  if(b)oval(302,208,r*.76,r*.24,'#ffffee',2);
 });
 if(b&&waterStage)water(302,212,age,b,travel,dt>=0&&wall);
 box(x-32,212,64,7,'#051428af');box(x-26,209,52,12,'#0514286e');
 if(conduct)glow(xx,yy-42,67,'#94ff5d8f');
 if(burn>=0&&dt<0)glow(xx,yy-35,58,'#ff622eaa');
 c.save();c.translate(round(xx),round(yy));c.rotate(walk*-.098+jump*.24+recoil*(waterStage?-.14:.12));
 const squash=age>=0?.10*(1-sat(age/.14)):0;
 c.scale(1+squash,1-squash);
 if(attack&&dt<.24||jump>.1)c.drawImage(art.reaction,0,0,64,64,-56,-99,112,112);
 else c.drawImage(art.orc,-56,-99+round(sin(t*4)),112,112);
 c.restore();
 if(k===1)leaves(302,211,age,b);
 if(burn>=0){
  flare(x,211,burn,b);
  if(dt<0)for(let j=0;j<7;j++){
   let p=(burn*1.45+j*.43)%1;
   fade(1-p,()=>box(xx+(j%2?1:-1)*(27+sin(9*p+j)*6),yy-79*p,4,6,j%3?'#ff951f':'#ffea87'))
  }
  if(k===1)scatter(x,169,15,80,burn/.38,['#baff59','#ffc929','#eeffc0'],20)
 }
 if(waterStage&&!b)water(302,212,age,b,travel,wall&&dt>=0);
 if(waterStage&&b&&age>=0&&dt<.22)scatter(x,210,20,80,age/.66,['#4cb9ff','#eaffff','#47e7ff'],41);
 if(attack)hitMark(k,x,173,dt,b);
 const hp=dt>=0?5-damage[k]:5;
 box(x-44,224,88,15,'#13202d');
 for(let i=0;i<5;i++){
  box(x-41+i*17,227,14,9,i<hp?'#ffb465':'#483944');
  if(i>=hp)fade(1-dt/.38,()=>box(x-41+i*17,227,14,9,'#fff8bc'))
 }
 if(conduct||burn>=0&&dt<0){
  const col=conduct?colors[1]:colors[0],text=conduct?'전도 ×2':k===1?'화상 ×2':'화상';
  box(x-43,244,86,28,'#0a1829');box(x-43,244,3,28,col);label(text,x+1,257,17,col);
 }
 if(dt>=0&&dt<.86){
  fade(1-smooth((dt-.54)/.32),()=>label('-'+damage[k],x,124-36*ease(dt/.6),32+round(7*sin(sat(dt/.25)*PI)),waterStage?'#c6f6ff':'#ffe4a5','center',true))
 }
 if((k<2&&dt>=-.23||waterStage&&dt>=0)&&dt<.95){
  const msg=waterStage?(wall?'땅벽 충돌':'맵 끝 충돌'):'다음 적 턴';
  box(238,20,128,34,'#071625e8');label(msg,302,37,18,colors[k])
 }
 c.restore();
 let phase=age<0?'오크 접근':dt>=0?events[k]+'   ·   피해 '+damage[k]:conduct?'전도 획득   ·   다음 원소 ×2':waterStage?'밀치기':k===1?'전도 소모   ·   화상 강화':'화상 부여   ·   피해 대기';
 box(left,506,604,56,'#152233');box(left,560,604,2,'#294057');
 label(phase,left+302,533,21,age<0?'#c4d2dc':colors[k]);
}
function render(clock){
 let k=min(3,Math.floor(clock/duration)),t=clock-k*duration;
 box(0,0,1280,720,'#091421');box(0,0,1280,5,colors[k]);
 label('MAGIC CATS    /    STAGE  01',26,33,16,'#a6bfd2','left');
 label(titles[k],25,71,32,colors[k],'left');
 for(let i=0;i<4;i++){
  let x=732+132*i;box(x,32,124,48,k===i?'#213449':'#112133');
  if(i===k)box(x,78,124,3,colors[i]);
  label(['불','나무 + 불','물','물 + 땅'][i],x+62,55,19,k===i?colors[i]:'#8ca1b6')
 }
 drawPanel(k,t,0);drawPanel(k,t,1);
 label(descriptions[k],640,608,23,'#f3f0df');
 const times=k===1?[touch,ignite,hit[k]]:[touch,hit[k]];
 const names=[['화상','피해 1'],['전도','화상 강화','피해 2'],['물 발동','피해 2'],['물 발동','피해 4']][k];
 const pos=m=>90+1100*m/duration;
 box(90,662,1100,3,'#324a5d');box(90,662,pos(t)-90,3,colors[k]);
 for(let i=0;i<times.length;i++){
  let x=pos(times[i]),col=t>=times[i]?colors[k]:'#9aafbf';
  box(x-6,657,13,13,'#091421');box(x-4,659,9,9,col);label(names[i],x,689,16,col)
 }
 box(pos(t)-2,654,4,19,'#ffffff');
}
function soundtrack(){
 const rate=44100,pcm=new Float32Array(round(duration*4*rate));let seed=17;
 const rand=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/2147483648-1);
 function fx(at,len,f,gain,noise=0,bend=0,falloff=5){
  let lp=0;
  for(let j=0;j<len*rate;j++){
   let t=j/rate,p=t/len;lp+=.26*(rand()-lp);
   const v=sin(tau*(f*t+bend*(1-Math.exp(-24*t))));
   pcm[round(at*rate)+j]+=gain*min(1,t/.004)*Math.exp(-falloff*p)*min(1,(len-t)/.016)*(v*(1-noise)+lp*noise*2.4)
  }
 }
 for(let k=0;k<4;k++){
  let base=k*duration,tr=base+touch,impact=base+hit[k];
  fx(tr-.23,.11,92,.14,.64,1.2);
  if(k===1){
   for(let i=0;i<3;i++)fx(tr+i*.063,.36,[392,588,784][i],.105,.10,.17);
   fx(tr,.38,180,.18,.87,1.1);fx(base+ignite-.22,.10,93,.14,.64,1.2)
  }
  if(k<=1){
   let fire=k===1?base+ignite:tr;
   fx(fire,.45,127,.28,.72,3);fx(fire,.3,71,.14,.15,5);
   for(let i=0;i<8;i++)fx(fire+.03+i*.036,.027,990+i*41,.075,.95,1)
  }else{
   fx(tr,.42,143,.20,.93,3);for(let i=0;i<6;i++)fx(tr+i*.031,.124,440+i*105,.067,.14,-1.9)
  }
  fx(impact,.44,k?58:99,k?.39:.29,.16,6);fx(impact,.16,275,.26,.87,1);
  fx(impact,.26,k===3?330:990,.074,.02,.34);
  if(k===3)for(let j=0;j<6;j++)fx(impact+.06+j*.027,.12,155+j*38,.13,.51,2);
 }
 return pcm
}
async function main(){
 for(let [key,file] of Object.entries({forest:'Stage/Shared/Arena1',lumi:'Units/Stage1/Player_Stage1',orc:'Units/Stage1/Orc_Stage1',reaction:'Units/Stage1/Orc_Stage1_Reactions',...['Fire','Wood','Water','Earth'].map(s=>'FloorObjects/Shared/Element_'+s)}))
  art[key]=await loadImage(res+file+'.png');
 if(process.env.STILLS){
  for(let i of process.env.STILLS.split(',').map(Number)){
   render(i/fps);fs.writeFileSync(path.join(out,'floor'+i+'.png'),C.toBuffer('image/png'))
  }
  return
 }
 const audio=path.join(out,'floor-demo.f32');
 fs.writeFileSync(audio,Buffer.from(soundtrack().buffer));
 const ff=spawn(process.env.FFMPEG||'ffmpeg',['-loglevel','error','-y','-f','rawvideo','-pixel_format','rgba','-video_size','1280x720','-framerate','30','-i','-','-f','f32le','-ar','44100','-ac','1','-i',audio,'-c:v','libx264','-crf','16','-preset','fast','-pix_fmt','yuv420p','-movflags','+faststart','-c:a','aac','-b:a','128k',path.join(out,'floor-effects.mp4')],{stdio:['pipe','inherit','inherit']});
 const done=new Promise((ok,no)=>ff.on('close',n=>n?no(Error('ffmpeg '+n)):ok()));
 for(let i=0;i<round(4*duration*fps);i++){
  render(i/fps);
  if(!ff.stdin.write(Buffer.from(C.data())))await new Promise(ok=>ff.stdin.once('drain',ok))
 }
 ff.stdin.end();await done;fs.unlinkSync(audio)
}
main().catch(e=>{console.error(e);process.exitCode=1});
