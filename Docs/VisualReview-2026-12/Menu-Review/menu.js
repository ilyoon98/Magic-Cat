// Prototype only. The example progress lives in this tab and never touches Unity.
'use strict';
const $=s=>document.querySelector(s), game=$('#game'), screenCanvas=document.createElement('canvas');
const q=new URLSearchParams(location.search),root='../../../Assets/Resources/',W=1280,H=720;
if(q.has('clean')) document.body.className='clean';
screenCanvas.width=W; screenCanvas.height=H;game.append(screenCanvas);
const g=screenCanvas.getContext('2d'), gold='#ffdc92',cream='#fff5df',pale='#b9ccdf',ink='#101c32',sky='#87ecdd';
const names=['루미','녹스','아스터'],places=['룬의 숲','월식 회랑','별빛 성채'],roles=['원소마법사','흑백마법사','비전마법사'];
const scenes=['Forest','Eclipse','Citadel'],tints=[sky,'#e6b6ff','#a6dcff'];
const skills=[['원소 설치','원소 선택'],['흑마법','백마법'],['순간이동','마나탄']];
const tactics=['원소로 적의 길을 막아요','흑과 백을 오가며 마법을 강화해요','잔상과 함께 마나탄을 쏴요'];
const monsters=[['Goblin','Orc','BriarHound','Centaur','Trap'],['Slime','ShadowHand','EclipseMarten','Eyeball','Golem','Trap'],['StarMoth','ChronoOwl','Doppelganger','Archmage','Trap']];
const enemyNames=[['고블린','오크','가시 사냥개','켄타우로스','가시꽃의 올가미'],['슬라임','그림자 손','월식 담비','아이볼','골렘','달빛의 덫'],['별나방','시계 부엉이','도플갱어','대마법사','별무늬의 봉인']];
const cats=['캐릭터','전장','패배'], hpTitle=['온전한 초상','상처 입은 초상','위태로운 초상','패배의 초상'];
const imgs=new Map(),letters=new Map(metrics.map(([code,...v])=>[String.fromCharCode(code),v])),words=new Map();
function load(path){
 if(!imgs.has(path)){let im=new Image();im.src=root+path;imgs.set(path,im)}
 return imgs.get(path)
}
const stageArt=n=>load('Stage/Shared/'+n+'.png'), home=stageArt('Home'), glyph=load('BattlePixel/GlyphAtlas.bytes');
const heroes=names.map((n,i)=>load('Portraits/Stage'+(i+1)+'/Stage'+(i+1)+'_HP_Idle_Atlas.png'));
const effects=['HomeTide','HomeTwins','HomeAtlas','HomeAurora','HomeComet'].map(n=>load('Effects/'+n+'.png'));
const area=scenes.map(stageArt);
function text(t,x,y,size=20,c=cream,align='left',limit=1280,spacing=0){
 t=String(t);let key=[t,c,spacing].join('|'),a=words.get(key);
 if(!a){
  if(![...t].every(ch=>ch===' '||letters.has(ch))){
   g.font=size+'px Magic,sans-serif';g.fillStyle=c;g.textAlign=align;g.textBaseline='middle';g.fillText(t,x,y,limit);return
  }
  a=document.createElement('canvas');a.width=[...t].reduce((n,ch)=>n+(ch===' '?6:letters.get(ch)[4])+spacing,0)-spacing;a.height=20;
  let ctx=a.getContext('2d'),p=0;
  for(let ch of t){
   if(ch===' '){p+=6+spacing;continue}
   const [sx,sy,w,h,d]=letters.get(ch);
   ctx.drawImage(glyph,sx,sy,w,h,p+Math.floor((d-w)/2),18-h,w,h);p+=d+spacing
  }
  ctx.globalCompositeOperation='source-in';ctx.fillStyle=c;ctx.fillRect(0,0,a.width,20);words.set(key,a)
 }
 const w=Math.min(limit,a.width*size/16);
 g.imageSmoothingEnabled=false;
 g.drawImage(a,Math.round(x-(align==='center'?w/2:align==='right'?w:0)),Math.round(y-size*.625),Math.round(w),Math.round(size*1.25))
}
function rect(x,y,w,h,c){g.fillStyle=c;g.fillRect(x,y,w,h)}
function fill(x,y,w,h,a,b,vert=false){
 let f=g.createLinearGradient(x,y,x+(vert?0:w),y+(vert?h:0));f.addColorStop(0,a);f.addColorStop(1,b);rect(x,y,w,h,f)
}
function panel(x,y,w,h,bg='#101f36',edge='#465e79',r=9){
 for(let i=0;i<2;i++){
  const a=x+2*i,b=y+2*i,m=w-4*i,n=h-4*i,d=r-i;
  g.fillStyle=i?bg:edge;g.beginPath();
  for(let [u,v] of [[d,0],[m-d,0],[m,d],[m,n-d],[m-d,n],[d,n],[0,n-d],[0,d]])g.lineTo(a+u,b+v);
  g.closePath();g.fill()
 }
}
function star(x,y,s,c=gold){g.fillStyle=c;g.beginPath();for(const [u,v] of [[0,-1],[.23,-.25],[.82,0],[.23,.25],[0,1],[-.23,.25],[-.82,0],[-.23,-.25]])g.lineTo(x+s*u,y+s*v);g.fill()}
function corners(x,y,w,h,c=gold){
 for(const [a,b] of [[0,0],[1,0],[0,1],[1,1]]){
  rect(x+a*w-2,y+b*h-2,a?-15:15,4,c);rect(x+a*w-2,y+b*h-2,4,b?-15:15,c)
 }
}
function photo(im,x,y,w,h,contain=false){
 if(!im?.naturalWidth)return;
 const zoom=(contain?Math.min:Math.max)(w/im.naturalWidth,h/im.naturalHeight),dw=im.naturalWidth*zoom,dh=im.naturalHeight*zoom;
 g.save();g.beginPath();g.rect(x,y,w,h);g.clip();g.imageSmoothingEnabled=im.width>400;g.imageSmoothingQuality='medium';
 g.drawImage(im,x+(w-dw)/2,y+(h-dh)/2,dw,dh);g.restore()
}
function fx(i,t,x,y,w,h,alpha=1){
 if(t<0||t>=1||!motion)return;
 const sheet=effects[i],fw=sheet.height;
 g.save();g.globalAlpha*=alpha;g.imageSmoothingEnabled=false;
 g.drawImage(sheet,fw*Math.floor(t*(i===4?18:16)),0,fw,fw,x-w/2,y-h/2,w,h);g.restore()
}
function hero(i,x,base,scale,lit=true){
 const list=frames[i];let n=((time+i*.38)*1000)%list.reduce((a,b)=>a+b[2],0),frame=list[0];
 for(let f of list){frame=f;if((n-=f[2])<0)break}
 const y=base-149*scale;
 g.save();g.translate(x,base);g.scale(1,.18);let shade=g.createRadialGradient(0,0,0,0,0,50*scale);shade.addColorStop(0,'#060920db');shade.addColorStop(1,'#05071b00');rect(-50*scale,-50*scale,100*scale,100*scale,shade);g.restore();
 g.imageSmoothingEnabled=false;
 g.drawImage(heroes[i],frame[0],frame[1],112,160,x-scale*56,y,112*scale,160*scale);
 if(lit)fx(i,((time%5.6)-[.25,2.15,3.94][i])/1.5,x+[-28,-19,9][i]*scale,y+[31,55,54][i]*scale,48*scale,48*scale)
}
let mode=q.get('mode')==='B'?'B':'A',page=Number(q.get('page'))||0,done=1,stage=1,cat=1,item=0,focus='',dialog='',time=0,motion=true,start=0;
let links=[],signature='',returnKey='',previous=null,selectedBeforeDialog='',started=true;
function opened(s){return s<=done}
const total=s=>7+monsters[s].length, amount=s=>s<done?total(s):s>done?0:started?4:2;
const collected=()=>amount(0)+amount(1)+amount(2);
const status=s=>s<done?'완료':opened(s)?'진행 가능':'잠김';
function hit(id,label,x,y,w,h,click){
 links.push({id,label,x,y,w,h,click});
 return id===focus
}
function button(id,label,x,y,w,h,click,primary=false,extra=''){
 const active=hit(id,label,x,y,w,h,click),color=primary?'#292039':cream;
 panel(x,y,w,h,primary?'#f2c476':active?'#29405a':'#101d33ed',primary?'#fff0bb':active?gold:'#405475');
 if(primary){fill(x+8,y+3,w-16,h-8,'#ffe6aa','#efb757',true);rect(x+9,y+h-5,w-18,3,'#bc743c')}
 if(active)corners(x-4,y-4,w+8,h+8);
 if(extra){text(label,x+23,y+h/2,21,color);text(extra,x+w-21,y+h/2,17,primary?'#714524':gold,'right')}
 else text(label,x+w/2,y+h/2,primary?24:20,color,'center',w-28);
 if(primary&&!extra)star(x+25,y+h/2,9,'#805128')
}
function drawLogo(x,y,size){
 for(let [i,t] of ['MAGIC','CATS'].entries()){
  let s=size*(i?1.14:1),yy=y+i*size*1.07;
  text(t,x+4,yy+8,s,'#321832','center',515,1);text(t,x,yy+5,s,'#aa583a','center',515,1);text(t,x,yy,s,i?gold:'#fff1c4','center',515,1);
 }
 star(x-size*2.04,y+size*.99,14);star(x+size*2,y+size*.58,19);star(x+size*2.24,y+size*.4,7)
}
function title(){
 photo(home,0,0,W,H);fx(3,time%4.8/4.8,746,161,422,230,.76);fx(4,(time%5.6-1.6)/1.08,740,126,320,320);
 const A=mode==='A';
 if(A){
  fill(0,0,600,H,'#040c20dc','#06122600');
  text('고양이 마법 전술',284,66,18,sky,'center',310,3);
  drawLogo(283,151,84);
  hero(1,665,582,2.13);hero(2,1094,579,2.15);hero(0,879,636,2.93);
  button('start','게임 시작',99,350,370,69,()=>go(1),true);
  button('gallery','그림 모음',99,434,370,58,()=>go(2),false,collected()+' / 37');
  button('guide','전술 교본',99,507,179,54,()=>modal('guide'));
  button('settings','설정',290,507,179,54,()=>modal('settings'));
  button('quit','게임 종료',99,576,370,50,()=>modal('quit'));
 }else{
  fill(0,0,690,H,'#050b1caa','#06122600');
  text('고양이 마법 전술',305,161,19,sky,'center',350,3);drawLogo(305,260,100);
  hero(1,664,537,1.88);hero(2,1101,543,1.93);hero(0,880,590,2.64);
  fill(0,514,W,206,'#060c1c00','#050b1afc',true);
  rect(53,595,1174,2,'#ffdb9066');
  button('start','게임 시작',54,616,271,66,()=>go(1),true);
  button('gallery','그림 모음',343,616,301,66,()=>go(2),false,collected()+' / 37');
  button('guide','전술 교본',662,616,195,66,()=>modal('guide'));
  button('settings','설정',875,616,145,66,()=>modal('settings'));
  button('quit','게임 종료',1038,616,185,66,()=>modal('quit'))
 }
}

function heading(){
 rect(0,0,W,94,'#091328ec');rect(0,92,W,2,'#52607b');
 button('back','<  뒤로',40,21,128,50,back);
 const title=page===1?'전장 선택':'그림 모음';
 star(489,47,9);star(791,47,9);text(title,640,48,34,cream,'center');
 button('swap',page===1?'그림 모음':'전장 선택',1024,21,216,50,swap,false,page===1?collected()+'/37':'0'+(stage+1))
}
function bg(){
 photo(mode==='A'?home:area[stage],0,0,W,H);rect(0,0,W,H,mode==='A'?'#050e22bf':'#040b1e54');
 fill(0,440,W,280,'#040a1800','#070e20f0',true)
}
function record(s){
 return !opened(s)?places[s-1]+' 클리어 시 열림':s<done?'클리어  ·  그림 모두 해금':amount(s)===2?'일반 전투 2회  ·  보스전 1회':'최단 기록   8  /  9  /  -  턴'
}
function skillRow(i,cx,y){
 const a=i+1;
 for(let j=0;j<2;j++){
  let x=cx-146+153*j;
  photo(load('SkillIcons/Stage'+a+'/Stage'+a+'_'+(j?'E':'Q')+'.png'),x,y-19,38,38,true);
  text(skills[i][j],x+46,y,18,cream,'left',101)
 }
}
function choose(i){
 stage=i;focus='st'+i;
 if(mode==='A'||!opened(i))modal('stage');
 else focus='enter'
}
function stages(){
 bg();
 if(mode==='A'){
  for(let i=0;i<3;i++){
   let x=49+401*i,w=380,c=x+w/2,t=tints[i],on=focus==='st'+i||(!focus.startsWith('st')&&i===stage),open=opened(i);
   panel(x,126,w,544,'#0d1a31',on?gold:'#46627c',12);
   photo(area[i],x+5,137,w-10,248);
   fill(x+5,137,w-10,248,'#0d1a3100','#0d1a31',true);
   rect(x+5,137,w-10,43,'#060d21d9');
   text('STAGE  0'+(i+1),x+24,159,16,t);text(status(i),x+w-23,159,17,open?t:pale,'right');
   g.save();if(!open){rect(x+5,180,w-10,205,'#09112466');g.globalAlpha=.55}
   hero(i,c,373,1.36,on&&open);g.restore();
   text(names[i]+'  ·  '+roles[i],c,405,18,t,'center');
   text(places[i],c,449,33,cream,'center');skillRow(i,c,509);
   text(record(i),c,557,16,pale,'center',336);
   const id='st'+i;hit(id,places[i],x,126,w,544,()=>choose(i));
   const active=on&&open;
   panel(x+21,590,w-42,56,active?gold:open?'#253c57':'#152239',active?'#ffefc7':open?'#507088':'#293951');
   text(!open?'잠김':i<done?'다시 도전':'전투 시작',c,618,22,active?ink:open?cream:pale,'center');
   if(on)corners(x-3,123,w+6,550)
  }
 }else{
  fill(0,94,850,626,'#060f23fb','#07122300');
  const i=stage,open=opened(i);
  for(let j=0;j<3;j++){
   const y=148+151*j,on=j===i;
   hit('st'+j,places[j],48,y,409,131,()=>choose(j));
   panel(48,y,409,131,on?'#132941f5':'#0b162ae8',on?gold:'#354660');
   photo(area[j],58,y+10,119,111);
   if(!opened(j))rect(58,y+10,119,111,'#08122699');
   text('0'+(j+1)+'   '+status(j),199,y+29,16,on?gold:tints[j]);text(places[j],199,y+67,27,on?gold:cream);
   text('그림   '+amount(j)+' / '+total(j),199,y+102,16,pale);
   if(focus==='st'+j)corners(45,y-3,415,137)
  }
  text(record(i),250,631,18,gold,'center');
  hero(i,871,470,2.46,open);
  panel(505,489,719,175,'#0d192ff5','#7890a5');
  text(names[i],536,530,30,cream);
  text(roles[i],663,531,19,tints[i]);
  text(tactics[i],536,575,19,pale,'left',405);
  skillRow(i,682,625);
  button('enter',!open?'해금 조건':i<done?'다시 도전':'전투 시작',970,545,221,66,()=>modal('stage'),open)
 }
 heading()
}
function list(s,k){
 let n=s+1;
 return (k===0?hpTitle:k===1?['스테이지 입장','전장의 풍경','승리의 기록']:enemyNames[s]).map((label,i)=>{
  const open=s<done||s===done&&k<2&&(i===0||i===1&&started);
  const id=monsters[s][i],path=k===0?'Portraits/Stage'+n+'/Stage'+n+(s===2?'A':'_Status')+'_HP'+(3-i)+'.png':
   k===1?'Stage/Shared/'+[scenes[s],'Arena'+n,'Victory'+n][i]+'.png':
   'Defeat/Stage'+n+'/GameOver_Stage'+n+'A_'+id+'.png';
  let icon=k===2?(id==='Trap'?'FloorObjects/Stage'+n+'/Trap_Stage'+n+'.png':'Units/Stage'+n+'/'+(id==='Centaur'?'Centaurus':id)+'.png'):null;
  return {label,open,path,icon,info:open?'수집 완료':!opened(s)?record(s):
    k===0?'체력 '+(3-i)+' 도달 또는 스테이지 클리어':
    k===1?(i===1?'전장에 처음 입장하면 열립니다':'스테이지를 클리어하면 열립니다'):
    '스테이지 클리어 또는 '+(id==='Trap'?'함정 피해로':label+'에게')+' 패배'}
 })
}
function viewArt(a,x,y,w,h,small=false){
 rect(x,y,w,h,'#08142a');
 if(a.open)photo(load(a.path),x,y,w,h,cat===0||!small);
 else{
  fill(x,y,w,h,'#182942','#091328',true);
  let cx=x+w/2,cy=y+h/2;
  if(a.icon){
   let d=Math.min(w,h)*.66;
   photo(load(a.icon),cx-d/2,cy-d*.65,d,d,true);
   text('잠김',cx,y+h*.83,small?14:20,pale,'center')
  }else{
   let u=small?3:6;
   for(let [j,row] of ['00111100','01100110','01000010','11111111','11100111','11100111','11111111'].entries())
    for(let k=0;k<8;k++)if(row[k]==='1')rect(cx+(k-4)*u,cy+(j-4)*u-10,u,u,'#93a6bf');
   text('잠김',cx,cy+(small?17:32),small?14:21,pale,'center')
  }
 }
}
function selectStage(s){stage=s;item=0;focus='area'+s}
function selectCat(k){cat=k;item=0;focus='cat'+k}
function selectArt(i){item=i;focus='art'+i;if(list(stage,cat)[i].open)modal('full')}
function gallery(){
 bg();rect(0,94,W,626,'#0912258c');heading();
 const a=mode==='A',s=stage,L=list(s,cat),current=L[item];
 if(a){
  panel(45,121,295,552,'#0b192feb','#405471');
  for(let i=0;i<3;i++){
   let y=139+60*i,selected=i===s;
   hit('area'+i,places[i],60,y,265,52,()=>selectStage(i));
   if(selected)rect(60,y,265,52,'#233951');
   if(selected)rect(60,y,4,52,tints[i]);
   text('0'+(i+1),79,y+26,16,selected?tints[i]:pale);
   text(places[i],121,y+26,18,selected?cream:pale);
   text(amount(i)+'/'+total(i),305,y+26,15,selected?tints[i]:pale,'right');
   if(focus==='area'+i)corners(60,y,265,52)
  }
  hero(s,194,573,1.74);
  text(names[s],193,605,26,cream,'center');text(roles[s],193,642,17,tints[s],'center');
 }else{
  for(let i=0;i<3;i++){
   const x=44+197*i;
   hit('area'+i,places[i],x,109,185,56,()=>selectStage(i));
   text('0'+(i+1)+'  '+places[i],x+92,137,19,i===s?gold:pale,'center');
   if(i===s)rect(x+7,163,171,3,gold);
   if(focus==='area'+i)corners(x,109,185,56)
  }
 }
 const tabsX=a?369:671,tw=a?285:180;
 for(let k=0;k<3;k++){
  const group=list(s,k),count=group.filter(e=>e.open).length;
  const x=tabsX+k*(tw+8),y=a?124:111,on=k===cat;
  hit('cat'+k,cats[k]+' 그림',x,y,tw,50,()=>selectCat(k));
  panel(x,y,tw,50,on?gold:'#14243c',on?'#fff1bc':'#415876');
  text(cats[k]+(a?' 그림':'')+'  '+count+'/'+group.length,x+tw/2,y+25,18,on?ink:cream,'center');
  if(focus==='cat'+k)corners(x,y,tw,50)
 }
 if(a){
  let cols=cat===2?3:L.length,rows=Math.ceil(L.length/cols),w=Math.floor(869/cols)-10,h=rows===2?149:311;
  for(let j=0;j<L.length;j++){
   let x=369+j%cols*(w+15),y=202+Math.floor(j/cols)*162;
   hit('art'+j,L[j].label,x,y,w,h,()=>selectArt(j));
   panel(x,y,w,h,'#101e36',item===j?gold:'#4b6581');
   viewArt(L[j],x+5,y+5,w-10,h-52,true);
   text(L[j].label,x+w/2,y+h-24,18,item===j?gold:cream,'center',w-12);
   if(focus==='art'+j)corners(x-2,y-2,w+4,h+4)
  }
  rect(369,543,870,2,'#546880');text(current.label,370,584,26,gold);
  text(current.info,370,631,19,pale,'left',590);
  if(current.open)button('expand','크게 보기',1024,574,208,62,()=>modal('full'),true)
 }else{
  panel(46,194,750,426,'#051122','#bdaf89');
  viewArt(current,51,199,740,416);
  if(current.open)hit('expand','크게 보기',51,199,740,416,()=>modal('full'));
  if(focus==='expand')corners(43,191,756,432);
  text(current.label,48,663,23,gold);text(current.open?'크게 보기  [Enter]':current.info,791,663,17,pale,'right',498);
  panel(829,194,407,491,'#0c192ef5','#48617e');
  text(names[s]+'의 그림',851,232,24,tints[s]);text(amount(s)+' / '+total(s),1213,232,18,gold,'right');
  if(L.length<=4){
   rect(853,552,358,2,'#384e67');
   text(places[s],853,590,21,tints[s]);
   text(!opened(s)?record(s):s<done?'이 전장의 그림을 모두 모았어요':'클리어하면 이 전장 그림이 모두 열려요',853,635,17,cream,'left',353)
  }
  let w=171,h=112;
  for(let j=0;j<L.length;j++){
   let x=852+j%2*189,y=273+Math.floor(j/2)*128;
   hit('art'+j,L[j].label,x,y,w,h,()=>selectArt(j));
   viewArt(L[j],x,y,w,h,true);
   if(item===j||focus==='art'+j)corners(x-3,y-3,w+6,h+6);
   if(item===j)rect(x,y+h-4,w,4,gold)
  }
 }
}

function overlay(){
 links=[];rect(0,0,W,H,'#030817de');
 if(dialog==='full'){
  const all=list(stage,cat),a=all[item];
  viewArt(a,0,0,W,H);fill(0,610,W,110,'#03081900','#030819ec',true);
  text(a.label,640,666,25,cream,'center');button('close','닫기',1112,35,125,52,back);
  if(all.filter(e=>e.open).length>1){
   button('prev','<',35,327,60,66,()=>step(-1));button('next','>',1185,327,60,66,()=>step(1))
  }
  return
 }
 const s=stage;
 panel(319,164,642,392,'#0c1a30','#b79560');
 const titles={stage:places[s],settings:'설정',quit:'게임 종료',guide:'전술 교본'};
 text(titles[dialog],640,232,34,gold,'center');
 rect(365,282,550,2,'#3c5368');
 let lines={stage:!opened(s)?[record(s),'이전 전장부터 도전할 수 있어요']:[names[s]+'  ·  '+roles[s],'클리어하면 이 전장 그림 '+total(s)+'장이 모두 열려요'],
  settings:['시안의 대기 동작과 마법 효과를 조정합니다','게임 설정에는 영향을 주지 않아요'],
  quit:['시안에서는 게임을 종료하지 않아요','Esc로 돌아갈 수 있어요'],
  guide:['한 턴에 이동 · 공격 · 스킬 중 서로 다른 두 행동','스킬  Q / E     조준 취소  우클릭     턴 종료  Space']}[dialog];
 lines.forEach((v,i)=>text(v,640,338+i*48,i?19:23,i?pale:cream,'center',555));
 if(dialog==='stage'||dialog==='settings'){
  button('close','뒤로',374,456,159,59,back);
  if(dialog==='settings')button('anim',motion?'움직임 끄기':'움직임 켜기',548,456,352,59,toggle,true);
  else button('simulate',!opened(s)?'이전 전장 보기':s<done?'그림 모음 보기':'클리어 예시 보기',548,456,352,59,()=>{
   dialog='';if(!opened(s)){stage=done;focus='st'+stage;return}
   if(done===s){done++;started=false;$('select').value=done}
   cat=1;item=2;swap()
  },true);
 }else button('close','닫기',506,456,268,60,back,true)
}
function step(dir){
 const L=list(stage,cat);
 do item=(item+dir+L.length)%L.length;while(!L[item].open)
}
function modal(name){selectedBeforeDialog=focus;dialog=name;focus='close'}
function go(p){
 previous=null;
 if(p)returnKey=p===1?'start':'gallery';
 item=Math.min(item,list(stage,cat).length-1);
 page=p;dialog='';focus=p===0?(returnKey||'start'):p===1?'st'+stage:'art'+item;start=performance.now()
}
function swap(){
 const prev=previous?null:{page,stage,cat,item};
 const homeKey=returnKey;
 go(page===1?2:1);
 previous=prev;returnKey=homeKey
}
function back(){
 if(dialog){focus=dialog==='full'?'art'+item:selectedBeforeDialog;dialog=''}
 else if(previous){
  const prev=previous,homeKey=returnKey;
  stage=prev.stage;cat=prev.cat;item=prev.item;
  go(prev.page);returnKey=homeKey
 }
 else if(page)go(0)
}
function toggle(){motion=!motion;$('#motion').textContent=motion?'움직임 끄기':'움직임 켜기'}
function change(m){
 mode=m;dialog='';focus=page===0?'start':page===1?'st'+stage:'art'+item
}
function select(id){
 if(/^st\d$/.test(id))stage=+id.slice(2);
 if(id.startsWith('art'))item=+id.slice(3);
 focus=id
}
function move(dir){
 if(dialog==='full'&&(dir==='ArrowRight'||dir==='ArrowLeft')){step(dir==='ArrowRight'?1:-1);return}
 const current=links.find(b=>b.id===focus)||links[0];if(!current)return;
 const vertical=dir==='ArrowDown'||dir==='ArrowUp',sign=dir==='ArrowDown'||dir==='ArrowRight'?1:-1;
 let best=Infinity,target;
 for(const n of links){
  let dx=n.x+n.w/2-current.x-current.w/2,dy=n.y+n.h/2-current.y-current.h/2;
  const along=(vertical?dy:dx)*sign,across=Math.abs(vertical?dx:dy);
  if(along<15||across>along*2.2)continue;
  const score=along+across*2;
  if(score<best){best=score;target=n}
 }
 if(target)select(target.id)
}
function render(t){
 time=motion?t:0;links=[];g.globalAlpha=1;
 [title,stages,gallery][page]();if(dialog)overlay();
 if(motion&&performance.now()-start<160&&!q.has('clean'))rect(0,0,W,H,'rgba(5,9,23,'+(.6*(1-(performance.now()-start)/160))+')');
 const sig=[page,mode,dialog,...links.map(b=>b.id+b.label)].join('/');
 if(sig!==signature){
  signature=sig;
  for(const node of game.querySelectorAll('button'))node.remove();
  for(const b of links){
   const e=document.createElement('button');e.dataset.id=b.id;e.setAttribute('aria-label',b.label);
   Object.assign(e.style,{left:b.x+'px',top:b.y+'px',width:b.w+'px',height:b.h+'px'});
   e.onfocus=()=>select(b.id); e.onpointermove=()=>select(b.id);
   e.onclick=()=>{select(b.id);links.find(n=>n.id===b.id)?.click();render(time)};
   game.append(e)
  }
 }
}
function onFrame(now){
 if(!q.has('freeze')){
  if(now-last>50){render(now/1000);last=now}
  requestAnimationFrame(onFrame)
 }
}
function resize(){
 const box=$('main'),scale=Math.min(box.clientWidth/W,box.clientHeight/H);
 game.style.transform='scale('+scale+')';
 $('#frame').style.width=W*scale+'px';$('#frame').style.height=H*scale+'px'
}
function update(){
 for(const b of document.querySelectorAll('header nav button'))b.setAttribute('aria-pressed',b.dataset.mode===mode||b.dataset.go===String(page));
 $('#comment').textContent=mode==='A'?'A　세 전장과 그림을 나란히 비교해 보세요.':'B　전장과 그림을 선택하면 큰 미리보기가 바뀝니다.'
}
let last=0;
new ResizeObserver(resize).observe($('main'));
for(const b of document.querySelectorAll('header nav button'))b.onclick=()=>{
 b.dataset.mode?change(b.dataset.mode):go(+b.dataset.go);b.blur();update()
};
$('select').onchange=e=>{done=+e.target.value;started=done>0;stage=Math.min(done,2);item=0;cat=1;go(page);e.target.blur()};
$('#motion').onclick=e=>{toggle();e.target.blur()};
addEventListener('keydown',e=>{
 if(e.target.tagName==='SELECT'||e.altKey||e.ctrlKey||e.metaKey)return;
 const k=e.key;
 if(k==='Escape')back();
 else if(k.startsWith('Arrow'))move(k);
 else if(k==='Enter'||k===' '){if(e.target.closest('header'))return;links.find(n=>n.id===focus)?.click()}
 else if(/^[123]$/.test(k))go(+k-1);
 else if(/^[abAB]$/.test(k))change(k.toUpperCase());
 else return;
 e.preventDefault();update();render(time)
});
game.addEventListener('click',update);
game.addEventListener('contextmenu',e=>{e.preventDefault();back();update()});
window.preview=(m,p,s=1,c=1,j=0)=>{mode=m;stage=s;cat=c;item=j;go(p);render(1);update()};
window.paint=render;
window.ready=Promise.all([...imgs.values()].map(a=>a.decode())).then(()=>{
 resize();go(page);update();render(1);onFrame(performance.now())
});
