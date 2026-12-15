// Magic Cats, stage 3. Run at repository root with Node 22+ and sharp.
// node starlight-citadel.mjs <pixelfx> <pixelcore> <output> [A|B|checks|unity]
import {bakeAtlas} from './battle-atlas.mjs';
import { createRequire } from 'node:module';
import { pathToFileURL } from 'node:url';
import { join } from 'node:path';
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import assert from 'node:assert/strict';
const sharp=createRequire(import.meta.url)('sharp');
const [fx,pc,out,mode='checks']=process.argv.slice(2);
const imp=(dir,file)=>import(pathToFileURL(join(dir,file)));
const {createFrame,painterFor,clearFrame,hex,rand,mix}=await imp(fx,'src/core/index.js');
const {createWind}=await imp(pc,'assets/engine/live/core.js');
const {rampFrom,litRamp,hexToLinear}=await imp(pc,'assets/engine/gfx/palette.js');
const W=640,H=360,D=8,frames=240,raw={width:1280,height:720,channels:3};
const stage=await sharp('Assets/Resources/Stage/Shared/Arena3.png').resize(1280,720,{fit:'cover'}).removeAlpha().raw().toBuffer();
const wind=createWind({loop:D,scale:216,speed:.32,seed:779,baseX:0,gust:22});
const {floor,round,sin,cos,abs,max,min,PI}=Math,TAU=2*PI;
const frac=x=>x-floor(x),cl=x=>max(0,min(1,x)),bell=x=>sin(PI*cl(x))**2;
const wav=x=>.5+.5*sin(x*TAU),R=(i,j)=>rand(281,i,j,5);
const packed=n=>hex('#'+n.toString(16).padStart(6,'0'));
const tones=(a,n)=>rampFrom(a,n).map(packed);
const frame=createFrame(W,H);
const white=hex('#fffee8'),gold=hex('#ffbf69'),ice=hex('#84dcff'),lilac=hex('#dc9aff');
const sky=tones([0x25275c,0x5465dc,0xce85ff,0xf9d6ff],13);
const bronze=rampFrom([0x381e31,0x98552b,0xf2ab58,0xffffdc],9);
const metal=litRamp(bronze,hexToLinear(0xffebb6),{fill:[.68,.51,.48],steps:10,litClamp:1,from:.28,to:1}).map(packed);
function star(p,x,y,k,c,n=4){
 if(k<=.035)return;
 x=round(x);y=round(y);
 p.glow(x+.5,y+.5,n*2.7,c,k*.67);p.blend(x,y,white,k);
 for(let j=1;j<=n;j++)for(const s of [-1,1]){
  p.blend(x+j*s,y,c,k*cl(n*k-j+.25));
  p.blend(x,y+j*s,c,k*cl(n*k-j+1));
 }
}

// Retain the brass ribs and printed stars of the painted dome. Drift the light behind them.
const vault=[];
for(let x=221;x<475;x++)for(let y=0;y<47;y++){
 const i=(x+1280*y)*6;
 const [r,g,b]=[stage[i],stage[i+1],stage[i+2]];
 const v=y-(178-x*.495+4*cos(x*.085));
 if(b<r*.98||b<g*1.25||b<49||abs(v)>24||y>=47-(x-320)**2*.00084)continue;
 vault.push([x,y,v,cl((b-r+32)/105)*cl(1-abs(v)/25)]);
}
function milkyWay(p,ph,B){
 const a=ph*TAU;
 for(const [x,y,v,mask] of vault){
   const wave=sin(x*.07+a+sin(y*.45+a*2))*3+sin(x*.18+a*2)*1.7;
   const q=abs(v-wave),b=cl(1-q/16);
   const k=cl(.3+.6*wav(x*.011+ph+y*.018)+R(x,y)*.33);
   const index=round(cl((1-q/16)*.72+.28*k)*12);
   p.blend(x,y,sky[index],mask*b*k*(B?.42:.30));
 }
 for(let i=0;i<80;i++){
   const x=round(215+R(i,9)*262),y=round(R(i,3)*46);
   if(y>45-(x-320)**2*.0011||stage[(x+y*1280)*6+2]<stage[(x+y*1280)*6])continue;
   const k=wav(ph*(2+i%2)+R(i,6))**4;
   if(i%7===1)star(p,x,y,k*.73,ice,2+i%2);
   else p.blend(x,y,white,k*.86);
 }
 for(const [offset,sx,sy] of [[.22,451,7],[.62,331,1]]){
   const u=frac(ph+offset)*6.4;
   if(u>1)continue;
   const x=sx-81*u,y=sy+33*u;
   for(let i=0;i<26;i++)p.blend(round(x+i),round(y-i*.41),sky[12-floor(i*.4)],bell(u)*(1-i/26));
   star(p,x,y,bell(u),white,2);
 }
}
// Rotate the lit face of the upper-left planet on its own axis. The ring is a fixed occluder.
const face=[];
for(let x=52;x<=124;x++)for(let y=0;y<=64;y++){
 const u=(x-89)/35.6,v=(y-26.5)/35.6;
 if(u*u+v*v>=1)continue;
 const i=(x+y*1280)*6;
 if((stage[i]>stage[i+2]*1.12&&y>26&&y<47)||abs(y-(44-(x-138)**2*.00145))<=4.1)continue;
 const z=Math.sqrt(1-u*u-v*v);
 face.push([x,y,Math.atan2(u,z),v,z,R(x,y)]);
}
function orrery(p,ph,B){
 const a=ph*TAU;
 for(const [x,y,angle,v,z,noise] of face){
   const b=v*26+sin(angle+a+v*3)*1.9+sin(3*(angle+a)+v*7)*.6;
   const k=cl(.46+.29*sin(b)+.24*sin(b*2.3+angle+a)+noise*.21);
   p.blend(x,y,k>.57?metal[7]:sky[0],abs(k-.54)*.73*z);
 }
 // Sweep three polished highlights along the existing eccentric tracks.
 for(const [cx,cy,rx,ry,tilt,offset,reverse] of [[99,7,87,32,.19,.1,1],[46,8,111,85,-.17,.5,-1],[31,11,190,14,-.094,0,1]]){
   for(let m=14;m>=0;m--){
     const angle=reverse*(ph*TAU+offset*TAU-m*.016),u=rx*cos(angle),v=ry*sin(angle);
     const x=round(cx+u*cos(tilt)-v*sin(tilt)),y=round(cy+v*cos(tilt)+u*sin(tilt));
     if(x<0||x>=W||y<0||y>=H||stage[(y*1280+x)*6]<90)continue;
     const k=1-m/15;
     p.blend(x,y,metal[9],k*.91);
     if(m===0)star(p,x,y,k*.96,gold,4);
   }
 }
 if(!B)return;
 // Two foreground brass armillaries. The front and rear halves exchange as the axes turn.
 for(const [x,y,sign] of [[16,266,1],[618,277,-1]]){
   const pitch=sign*a+sign*.2,tilt=sign*.48;
   for(let i=0;i<176;i++){
     const q=TAU*i/176,u=26*cos(q),v=23*sin(q)*cos(pitch);
     const lit=sin(q)*sin(pitch),e=cl(.35+.55*cos(q+pitch-.53)+.23*lit);
     const px=round(x+u*cos(tilt)-v*sin(tilt)),py=round(y+v*cos(tilt)+u*sin(tilt));
     if(px<0||px>=W)continue;
     if(lit<0&&stage[(py*1280+px)*6]<19)continue;
     p.blend(px,py+1,metal[1],lit<0?.24:.68);
     p.blend(px,py,metal[round(2+e*6)],lit<0?.33:.72);
     if(i%22===0)p.blend(px+1,py,metal[round(3+e*6)],.73);
     if(i===22||i===110)star(p,px,py,cl(lit)*.95,gold,3);
   }
 }
}

// Warm lantern glass, opposing stained-glass windows and the telescope lens.
// Only the lit facets of the original take the moving sheen.
const fittings=[[64,263,10,17],[572,263,11,17],[159,319,14,20],[477,319,14,20],
 [132,119,8,12],[507,119,8,12],[29,135,5,7],[609,165,5,8],[623,100,12,12],
 [188,72,31,28],[452,72,31,28],[515,30,11,13]];
const facets=fittings.map(([cx,cy,w,h],n)=>{
 const list=[];
 for(let x=cx-w;x<=cx+w;x++)for(let y=cy-h;y<=cy+h;y++){
   const i=(x+y*1280)*6;
   const v=(n===9||n===10)?(stage[i+2]-170)/83:(stage[i]-137)/117;
   if(v<=0)continue;
   list.push([x,y,v*cl((1-abs(x-cx)/w)*6)]);
 }
 return list;
});
function lamps(p,ph,B){
 fittings.forEach(([x,y],n)=>{
   const hue=n>=9?ice:gold,k=wav(ph*2+.39*n+.09*sin(ph*TAU*5+n));
   for(const [u,v,lum] of facets[n]){
     const w=n>=9?wav(ph*2+.012*u+.006*v)**4:k;
     p.blend(u,v,n>=9?white:metal[9],lum*w*.58);
   }
   if(n<9)p.glow(x,y,n<4?23:12,hue,.12+k*.23);
   if(n>7)star(p,x,y,wav(ph*2+n*.36)**5*.92,hue,n===8?5:3);
 });
 if(!B)return;
 for(let i=0;i<59;i++){
   const r=R(i,41)*155,x0=i%2?r:639-r,age=frac(ph+R(i,2));
   const y=round(330-203*age+cos(i+age*8)*9);
   const x=round(x0+sin(age*7+i)*11+wind.at(x0,y)*14);
   const power=bell(age)*(.65+.32*sin(age*12+i));
   if(i%5===0)star(p,x,y,power,i%2?gold:ice,2);
   else{
     p.blend(x,y,gold,power*.92);
     p.blend(x,y+1,metal[6],power*.68);
   }
 }
}
function paint(t,B){
 t=frac(t/D)*D;
 wind.time=t;
 const p=painterFor(clearFrame(frame));
 milkyWay(p,t/D,B);orrery(p,t/D,B);lamps(p,t/D,B);
}
function render(t,magic){
  paint(t,magic);
  const rgb=Buffer.from(stage);
  for(let i=0;i<W*H;i++){
    const col=frame.color[i],lit=frame.light[i];if(!col&&!lit)continue;
    const a=(col>>>24)/255,o=(floor(i/W)*2560+(i%W)*2)*3;
    for(let d=0;d<3;d++){
      const off=o+d,add=((col>>>(d*8))&255)*a+((lit>>>(d*8))&255),m=1-a;
      for(let y=off;y<=off+3840;y+=3840){
        rgb[y]=min(255,round(stage[y]*m+add));
        rgb[y+3]=min(255,round(stage[y+3]*m+add));
      }
    }
  }
  return rgb;
}
if(mode==='unity'){
  assert.deepEqual(render(0,true),render(D,true));
  await bakeAtlas(join(out,'StarlightCitadelMotion.png'),frame,paint);
}else if(mode==='checks'){
  for(const b of [false,true]){
    const start=render(0,b);
    const diff=(a,b)=>a.reduce((s,p,i)=>s+abs(p-b[i]),0)/a.length;
    console.log('B?',b,'seam error',diff(start,render(8,b)),'last-first',diff(start,render(239/30,b)),'step',diff(start,render(1/30,b)));
    for(const i of [0,33,90,157,211])await sharp(render(i/30,b),{raw}).png().toFile(join(out,(b?'StarB':'StarA')+i+'.png'));
  }
}else{
  const b=mode==='B';
  assert.deepEqual(render(0,b),render(D,b));
  const ff=spawn(process.env.FFMPEG||'ffmpeg',['-loglevel','error','-y','-f','rawvideo','-pixel_format','rgb24','-video_size','1280x720','-framerate','30','-i','-','-c:v','libx264','-threads','4','-pix_fmt','yuv420p','-preset','fast','-crf','14','-movflags','+faststart',join(out,'starlight-citadel-'+mode+'.mp4')],{stdio:['pipe','inherit','inherit']});
  const done=once(ff,'close');
  for(let k=0;k<frames;k++)if(!ff.stdin.write(render(k/30,b)))await once(ff.stdin,'drain');
  ff.stdin.end();assert.equal((await done)[0],0);
}
