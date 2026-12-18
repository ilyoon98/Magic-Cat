// Standalone motion study. All distances use the 640 x 360 preview grid.
const artwork = {
  forest:'Stage/Shared/Arena1.png', lumi:'Units/Stage1/Player_Stage1.png',
  orc:'Units/Stage1/Orc_Stage1.png', reaction:'Units/Stage1/Orc_Stage1_Reactions.png',
  spark:'Effects/Orc_PixelHit.png'
};
const styles = [
  {name:'경쾌한 타격', color:'#87ffe2', light:'#e4ffef', mid:'#32dec4', dark:'#17788d',
   stop:[25,50,75], push:[8,14,19], shake:[1,2,3], wind:[.10,.16,.18], flight:.14},
  {name:'묵직한 타격', color:'#ffcf74', light:'#fff7cf', mid:'#ff9b36', dark:'#d94527',
   stop:[40,80,110], push:[12,20,26], shake:[2,4,5], wind:[.14,.23,.26], flight:.17}
];
const kinds=['일반 타격','강타','처치'];
const clamp=x=>Math.min(1,Math.max(0,x));
const pi=Math.PI;
function sequence(mode) {
  if(mode==='combo') return [{at:.65,k:0,hp:5,dmg:1},{at:.84,k:0,hp:4,dmg:1},{at:1.03,k:1,hp:3,dmg:2}];
  const list=[{at:.65,k:0,hp:5,dmg:1},{at:1.98,k:1,hp:4,dmg:2},{at:3.42,k:2,hp:2,dmg:2}];
  return mode==='all'?list:[{...list[+mode],at:.65}];
}
function lengthOf(mode){return mode==='all'?4.9:mode==='combo'?2.25:2.05;}
// Deterministic sound bed shared by the browser and the comparison reel.
function soundtrack(b,mode,rate=44100) {
  const track=new Float32Array(Math.round(lengthOf(mode)*rate));
  let seed=2764;
  function noise(){ seed=(Math.imul(1664525,seed)+1013904223)>>>0;return seed/2147483648-1; }
  function layer(start,duration,sample){
    const base=Math.round(start*rate);
    for(let i=0;i<duration*rate;i++){
      const t=i/rate;
      track[base+i]+=sample(t,t/duration)*clamp(t/.002)*clamp((duration-t)/.012);
    }
  }
  const rapid=mode==='combo';
  for(const {at,k} of sequence(mode)){
    const travel=styles[b].flight;
    let air=0,lp=0;
    layer(at-travel,travel,(t,u)=>{
      air+=.13*(noise()-air);
      const pitch=b?325:572;
      return (air*.14+.036*Math.sin(2*pi*pitch*t*(1+.27*u)))*Math.sin(pi*u)*(rapid?.58:1);
    });
    layer(at,b?.43:.33,(t,u)=>{
      const f=(b?68:99)-k*10;
      const body=Math.sin(2*pi*(f*t+5.4*(1-Math.exp(-40*t))))*Math.exp(-(b?12:19)*t);
      const n=noise();lp+=.23*(n-lp);
      const snap=(n*.15+lp*.55)*Math.exp(-49*t);
      const crack=Math.sin(2*pi*(b?324:512)*t)*Math.exp(-41*t)*.12;
      const glint=.05*Math.cos(2*pi*(b?644:1175)*t)*Math.exp(-13*t);
      return ((b?.56:.4)*body+snap+crack+glint)*(.78+k*.13)*(rapid?.73:1);
    });
    if(k===2) [0,1,2].forEach(i=>{
      const hz=[658,988,1318][i];
      layer(at+.13+i*.052,.49,t=>.055*Math.sin(2*pi*hz*t)*Math.exp(-8*t));
    });
  }
  for(let i=0;i<track.length;i++) track[i]*=.84;
  return track;
}
function makeScene(canvas,art){
  const c=canvas.getContext('2d');
  const box=(x,y,w,h,col)=>{c.fillStyle=col;c.fillRect(Math.round(x),Math.round(y),Math.round(w),Math.round(h))};
  function text(str,x,y,size,col,align='left',mono=false){
    c.fillStyle=col;c.textAlign=align;c.textBaseline='middle';
    c.font='bold '+size+'px '+(mono?'Consolas, monospace':'Nanum, "Malgun Gothic", sans-serif');
    c.fillText(str,x,y);
  }
  function glow(x,y,r,col){
    const g=c.createRadialGradient(x,y,0,x,y,r);
    g.addColorStop(0,col);g.addColorStop(1,col.slice(0,7)+'00');
    box(x-r,y-r,r*2,r*2,g);
  }
  function star(x,y,r,col){
    for(let i=1-r;i<r;i++){
      const q=Math.round(r*.54*(1-Math.sqrt(Math.abs(i)/r))**2);
      box(x-q,y+i,2*q+1,1,col);
    }
  }
  function ring(x,y,r,col,w=1){
    if(r<1)return;
    for(let i=0;i<r*6;i++){
      const angle=i*pi/(3*r);box(x+r*Math.cos(angle),y+r*Math.sin(angle),w,w,col);
    }
  }
  function focus(x,y,col){
    box(x-46,y-46,92,92,col+'1e');
    for(const a of [-1,1])for(const b of [-1,1]){
      const xx=x+a*44,yy=y+b*44;
      box(xx,yy,-a*14,-b*2,col);box(xx,yy,-a*2,-b*14,col);
      box(xx-4*a,yy-4*b,-a*2,-b*2,col);
    }
  }
  function shadow(x,y,w){
    box(x-w,y-3,2*w,6,'#030f21a6');box(x-w+5,y-5,2*w-10,2,'#030f2175');box(x-w+5,y+3,2*w-10,2,'#030f2175');
  }
  function board(t,reduced) {
    c.imageSmoothingEnabled=true;c.drawImage(art.forest,-10,-6,660,372);
    c.imageSmoothingEnabled=false;
    box(-12,-12,664,384,'#03182935');
    const sky=c.createLinearGradient(0,28,0,338);
    sky.addColorStop(0,'#03152660');sky.addColorStop(.23,'#04142215');sky.addColorStop(.69,'#04142208');sky.addColorStop(1,'#03132c99');
    box(-10,25,660,315,sky);
    for(let row=-1;row<=1;row++) for(let col=-2;col<=2;col++){
      const x=320+col*96,y=180+row*96;
      const a=row===0?.69:.27;
      c.globalAlpha=a;box(x-48,y-48,96,96,'#0b2536');
      box(x-47,y-47,94,94,(row+col)%2?'#28494a':'#2b5153');
      box(x-47,y-47,94,1,'#9adbbd70');c.globalAlpha=1;
      box(x-1,y-1,2,2,'#baf3cd44');
    }
    for(let i=0;i<19;i++){
      const x=10+((i*107)%621),y=56+(i*49)%240;
      const p=i*1.73+t*1.7;
      c.globalAlpha=.48+.28*Math.sin(p);star(x+3*Math.cos(p),y+5*Math.sin(p),i%4===0?3:1,'#ffffa0');c.globalAlpha=1;
    }
    focus(224,180,'#96ffe1');
  }
  function drawHero(t,charge,release,still,style){
    const x=224+(still?0:-charge*5+release*8),y=222;
    shadow(224,y,28);
    c.save();c.translate(x,y);c.scale(-1,1);c.rotate(still?0:charge*.09-release*.115);
    c.imageSmoothingEnabled=true;
    c.drawImage(art.lumi,-47,-89+(still?0:Math.round(Math.sin(t*4))),94,94);
    c.restore();
    if(charge>0 || release>0){
      const q=Math.max(charge,release),xx=x+26-6*charge,yy=155;
      glow(xx,yy,10+q*15,style.mid+'bc');
      star(xx,yy,2+Math.round(q*7),style.light);
      if(!still)for(let i=0;i<6;i++){
        const r=6+20*(1-q),angle=i*pi/3+t*4;
        box(xx+r*Math.cos(angle),yy+r*Math.sin(angle),2,2,style.color);
      }
    }
  }
  function bolt(u,style,k,b){
    const x=252+145*u,y=155+28*u-11*Math.sin(pi*u);
    glow(x,y,18+k*3,style.mid+'ab');
    for(let j=14;j>=0;j--){
      const v=Math.max(0,u-j*.022);
      const dx=252+145*v,dy=155+28*v-11*Math.sin(pi*v);
      const w=(1-j/16)*(4+k*2);
      box(dx,dy-w,5,2*w,j<6?style.light:style.mid);
      if(j%3===0)box(dx,dy+Math.sin(j*5)*10,2,2,style.color);
    }
    star(x,y,b?9:7,style.light);
  }
  function drawEnemy(t,e,age,freeze,style,still){
    const {k}=e,ko=k===2 && age>=0;
    const dt=Math.max(0,age-freeze);
    const push=style.push[k];
    const decay=clamp(1-dt/(k===0?.18:.31));
    const recoil=age<0||still?0:push*(ko?1-.25*decay:Math.cos(dt*22)*decay*decay);
    const x=Math.round(416+recoil),y=222-Math.round(!still && age>=0?Math.sin(clamp(dt/.19)*pi)*(k+1)*3:0);
    const fall=ko && age>=freeze+.055;
    const hit=age>=0 && (dt<.135||ko);
    c.save();
    if(ko)c.globalAlpha=clamp(1-(dt-.245)/.28);
    shadow(x,222,30);
    c.translate(x,y);
    if(hit && !still && !fall)c.rotate(.055*(k+1)*decay);
    if(hit)c.drawImage(art.reaction,fall?64:0,0,64,64,-55,-98,110,110);
    else c.drawImage(art.orc,-55,-98+(still?0:Math.round(Math.sin(t*3.1))),110,110);
    c.restore();
    if(ko && dt>.21 && dt<.78 && !still){
      const p=(dt-.21)/.57;
      c.save();c.globalAlpha=Math.sin(p*pi);
      for(let i=0;i<29;i++){
        const px=x+(i*37%67-33)*(1+p*.75),py=218-(i*17%25)-p*(25+i*23%51);
        const w=i%3+1;box(px,py,w,w,i%3===0?'#fff5b4':style.mid);
      }
      c.restore();
    }
  }
  function impact(e,age,style,b,still,combo){
    const {k}=e,x=402,y=181;
    if(age<0||age>.58)return;
    const s=still?0:style.stop[k]/1000;
    const dt=Math.max(0,age-s),p=clamp(dt/(.29+k*.06));
    const size=(b?30:23)+k*7;
    c.save();
    if(!still && p<1){
      c.globalAlpha=1-p;
      glow(x,y,size*2,style.mid+'ad');
      if(b || k===2) {
        const r=Math.round(size*(.44+1.18*Math.sqrt(p)));
        ring(x,y,r,style.mid,2);
        if(p<.62)ring(x,y,r-4,style.light);
      }
      const n=(combo?6:10)+k*4;
      for(let i=0;i<n;i++){
        const ang=2*pi*i/n+.6*k+.08*(i%3);
        const dist=size*(.44+Math.sqrt(p)*(.97+(i*17%9)/9));
        const px=x+dist*Math.cos(ang),py=y+dist*Math.sin(ang)*.82+25*p*p;
        const w=(i%3)+1;
        for(let j=0;j<3;j++)box(px-Math.cos(ang)*j*3,py-Math.sin(ang)*j*3,w,w,j===0?style.light:style.mid);
      }
      if(age<s+.105){
        c.globalAlpha=clamp(1-dt/.105);
        const r=Math.round(size*(1-dt*3));
        for(let i=-r;i<r;i++){
          const w=Math.round((1-Math.abs(i)/r)**3*(k+4));
          box(x+i-w,y-i-w,w*2+2,w*2+2,style.color);
          if(b || k===2)box(x+i,y+i,w+1,w+1,style.mid);
        }
        star(x,y,Math.round(r*.85),style.light);
      }
      c.globalAlpha=1-p;
      const f=Math.min(2,Math.floor(dt/.055));
      if(b && dt<.165)c.drawImage(art.spark,f*32,0,32,32,x-29,y-29,58,58);
    }
    c.restore();
  }
  const glyphs={1:['010','110','010','010','111'],2:['111','001','111','100','111']};
  function damage(e,age,style,b,still,idx){
    if(age<0||age>.73)return;
    const t=clamp(age/.73),k=e.k;
    const scale=(k===0?4:5)+(!still&&t<.2?1:0);
    const x=481+idx*34,y=Math.round(146-(still?0:28*(1-(1-t)**3)+6*Math.sin(t*pi)))+idx*7;
    c.save();c.globalAlpha=clamp((.73-age)/.19);
    for(const pad of [2,0]){
      const color=pad?'#151021':k===2?'#ffb06e':b?style.color:style.light;
      box(x-2*scale-pad,y+2*scale-pad,2*scale+2*pad,scale+2*pad,color);
      glyphs[e.dmg].forEach((row,j)=>[...row].forEach((v,i)=>{
        if(v==='1')box(x+(i+1)*scale-pad,y+j*scale-pad,scale+2*pad,scale+2*pad,color);
      }));
    }
    c.restore();
  }
  function hpbar(hp,hits,t){
    const x=382,y=118;
    box(x-3,y-3,75,13,'#0b1424');
    for(let i=0;i<5;i++){
      const hit=hits.find(e=>i>=e.hp-e.dmg&&i<e.hp&&t>=e.at);
      const a=hit?t-hit.at:1;
      box(x+i*14,y,12,7,i<hp?'#ff846a':'#4c3646');
      if(i<hp)box(x+i*14,y,12,2,'#ffcc9c');
      if(hit && a<.29){c.globalAlpha=1-a/.29;box(x+i*14,y,12,7,'#fff7d2');c.globalAlpha=1;}
    }
  }
  function hud(b,style,k,mode,t,duration,still){
    const ink='#081525f5',paper='#fff3d9',muted='#aec7ce';
    box(0,0,640,39,ink);box(0,39,640,1,'#8cadad');
    box(16,8,24,23,style.color);text(b?'B':'A',28,20,16,'#112031','center',true);
    text(style.name,51,20,15,paper);
    const labels=mode==='combo'?['연속 타격']:kinds;
    labels.forEach((label,i)=>{
      const on=mode==='combo'||i===k,x=640-18-(labels.length-i)*72;
      if(on){box(x,35,66,3,style.color);star(x+6,19,4,style.color);}
      text(label,x+37,20,12,on?style.color:muted,'center');
    });
    box(0,315,640,45,ink);box(0,315,640,1,'#426376');
    const values=[['히트 스톱',style.stop[k],'ms'],['반동',style.push[k],'px'],['흔들림',style.shake[k],'px']];
    values.forEach(([label,n,unit],i)=>{
      const x=82+i*189;
      if(i)box(x-43,328,1,16,'#345168');
      text(label,x+49,337,12,muted,'right');
      text((still?0:n)+' '+unit,x+63,337,14,style.color,'left',true);
    });
    box(0,357,640,3,'#1b3241');box(0,357,640*t/duration,3,style.color);
  }
  return function draw(t,b=0,mode='all',still=false){
    const style=styles[b],hits=sequence(mode),combo=mode==='combo';
    const active=hits.filter(e=>t>=e.at).at(-1);
    const current=(combo?active:hits.filter(e=>t>=e.at-.50).at(-1))||hits[0];
    const e=active||hits[0],age=t-e.at,k=e.k;
    const freeze=still?0:style.stop[k]/1000;
    const dt=Math.max(0,age-freeze),h=age>=0&&!still?style.shake[k]*(1-clamp(dt/.20))**2:0;
    const upcoming=hits.find(e=>t<e.at);
    const until=upcoming?upcoming.at-t:9;
    const wind=upcoming?style.wind[upcoming.k]:.12;
    const charge=until>style.flight?clamp(1-(until-style.flight)/wind):0;
    const release=until<=style.flight?1-(style.flight-until)/style.flight:0;
    c.save();c.setTransform(canvas.width/640,0,0,canvas.height/360,0,0);c.imageSmoothingEnabled=false;
    c.save();c.translate(Math.round(-h*Math.cos(dt*99)),Math.round(h*.6*Math.sin(dt*140)));
    const sceneTime=still?0:t-hits.reduce((s,v)=>s+Math.min(style.stop[v.k]/1000,Math.max(0,t-v.at)),0);
    board(sceneTime,still);
    if(!(age>.4&&k===2))focus(416,180,'#ff997c');
    drawHero(sceneTime,charge,release,still,style);
    drawEnemy(sceneTime,e,age,freeze,style,still);
    if(until<=style.flight)bolt(1-until/style.flight,style,upcoming.k,b);
    impact(e,age,style,b,still,combo);
    c.restore();
    const hp=active?active.hp-active.dmg:hits[0].hp;
    if(hp>0||age<.45)hpbar(hp,hits,t);
    hits.forEach((v,i)=>damage(v,t-v.at,style,b,still,combo?i:0));
    hud(b,style,current.k,mode,t,lengthOf(mode),still);
    c.restore();
  };
}
