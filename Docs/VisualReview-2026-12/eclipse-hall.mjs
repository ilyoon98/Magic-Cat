// Magic Cats, stage 2. Run at repository root with Node 22+ and sharp.
// node eclipse-hall.mjs <pixelfx> <pixelcore> <output> [A|B|checks|unity]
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
const {noiseFor}=await imp(fx,'src/fx/fire/_lib.js');
const fire=await imp(fx,'src/fx/fire/spirit-flame.js');
const moon=await imp(fx,'src/fx/shadow/eclipse.js');
const {createWind}=await imp(pc,'assets/engine/live/core.js');
const {rampFrom,litRamp,hexToLinear}=await imp(pc,'assets/engine/gfx/palette.js');
const W=640,H=360,D=8,frames=240,raw={width:1280,height:720,channels:3};
const stage=await sharp('Assets/Resources/Stage/Shared/Arena2.png').resize(1280,720,{fit:'cover'}).removeAlpha().raw().toBuffer();
const wind=createWind({loop:D,scale:216,speed:.32,seed:571,baseX:0,gust:22});
const {floor,round,sin,cos,abs,max,min,PI}=Math,TAU=2*PI;
const frac=x=>x-floor(x),cl=x=>max(0,min(1,x)),bell=x=>sin(PI*cl(x))**2;
const wav=x=>.5+.5*sin(x*TAU),R=(i,j)=>rand(281,i,j,5);
const packed=n=>hex('#'+n.toString(16).padStart(6,'0'));
const tones=(a,n)=>rampFrom(a,n).map(packed);
const violet=hex('#a14cff'),lilac=hex('#e6a1ff'),ice=hex('#8fd6ff'),ink=hex('#1b1238'),white=hex('#fffcff');
const corona=tones([0x2e216f,0x5584e4,0x8eeaff,0xf1ffff],12);
const metal=rampFrom([0x564581,0x948cb1,0xffdb99,0xfff0ce],10);
const silver=litRamp(metal,hexToLinear(0xbddfff),{fill:[.56,.54,.81],steps:9,litClamp:1,from:.25,to:1}).map(packed);
const frame=createFrame(W,H),flames=createFrame(W,H),noise=noiseFor(D);
const nodes=[
 // centres and bounds of existing lunar reliefs, measured on the half-scale plate
 [47,65,12,15],[48,87,6,7],[592,65,12,15],[592,87,6,7],
 [61,196,14,8],[108,290,13,8],[145,306,17,10],[188,316,18,11],[238,325,19,12],
 [281,329,19,11],[320,330,17,12],[359,329,19,11],[402,325,19,12],[452,316,18,11],
 [495,306,17,10],[532,290,13,8],[579,196,14,8],[320,126,11,4],
 [172,140,12,5],[468,140,12,5]
];
// Only the silver/gold thread catches the moving light. Keep the dark cuts in the stone open.
const relief=nodes.map(([cx,cy,w,h],i)=>{
 const mask=[];
 for(let y=cy-h;y<=cy+h;y++)for(let x=cx-w;x<=cx+w;x++){
  const off=(y*2560+x*2)*3;
  let value=0;
  for(const j of [off,off+3,off+3840,off+3843]){
   const [r,g,b]=[stage[j],stage[j+1],stage[j+2]];
   const k=i<4?cl((r-82)/59)*cl((g-50)/52):cl((r-79)/85)*cl((g-72)/80);
   value=max(value,k);
  }
  const edge=1-Math.max(abs(x-cx)/w,abs(y-cy)/h);
  if(i>=4)value*=cl(edge*5);
  if(value>.04)mask.push([x,y,value]);
 }
 return mask;
});
function star(p,x,y,k,c,n=4){
 if(k<=.035)return;
 x=round(x);y=round(y);
 p.glow(x+.5,y+.5,n*2.7,c,k*.67);p.blend(x,y,white,k);
 for(let j=1;j<=n;j++)for(const s of [-1,1]){
  p.blend(x+j*s,y,c,k*cl(n*k-j+.25));
  p.blend(x,y+j*s,c,k*cl(n*k-j+1));
 }
}
function eclipse(p,t,B){
 const x=319.5,y=33.2,a=t/D,phase=a*TAU;
 const pulse=.24+.76*wav(2*a-.12)**2;
 const halo=B?.79:.45;
 // Use the pixelfx streamer pass around the existing moon. The cut-out below
 // keeps the black disk identical to the stage art throughout the orbit.
 const stream={
  dot:(u,v,c,k=1)=>{
   const r=Math.hypot(u,v),q=Math.atan2(v,u),len=1+sin(phase*2+q*5)*.12;
   const dst=24+max(0,r-19)*(B?.84:.45)*len;
   const strength=cl(1-(r-19)/34)**1.4;
   p.blend(x+cos(q)*dst,y+sin(q)*dst,c,k*halo*strength*.38);
  },
  glow:(u,v,r,c,k)=>p.glow(x+u,y+v,r,c,k*halo*(.39+.48*pulse)),
  glowLine:(a,b,c,d,r,h,k)=>p.glowLine(x+1.28*a,y+1.28*b,x+1.28*c,y+1.28*d,r,h,k*halo)
 };
 moon.drawBack(stream,t/2,{...moon.meta.options,pearl:['#5366bb','#9cb9ff','#ceeaff','#f5ffff']});
 const theta=phase-.91;
 for(let v=0;v<85;v++)for(let u=267;u<374;u++){
  const r=Math.hypot(u-x,v-y),d=r-24.6;
  if(d<-.36||d>22)continue;
  const q=Math.atan2(v-y,u-x), crest=cos(q*23+2*sin(4*q+phase)+2*phase);
  const shine=wav(q*6/TAU-a)**2;
  const reach=(3.8+shine*5.5+3.4*crest+wav(41*q/TAU+3*a)*4.2)*(1+.29*pulse);
  const intensity=cl(1-d/reach);
  const hot=cl(.75+cos(q-theta)*.55);
  if(d<.98)p.blend(u,v,white,.64+.29*hot);
  else if(intensity>0)p.blend(u,v,corona[round(2+9*intensity)],intensity*(.26+.57*hot));
  if(d>0)p.add(u,v,ice,halo*cl(1-d/21)**3*(.18+.61*shine+.12*pulse));
 }
 if(B){
  const bx=x+25.2*cos(theta),by=y+25.2*sin(theta),k=.6+.4*wav(2*a);
  p.glow(bx,by,22,ice,k*.58);star(p,bx,by,k,white,11);
  for(let j=0;j<24;j++){
    const ang=theta-j*.025;
   p.glow(x+26*cos(ang),y+26*sin(ang),5,ice,(1-j/24)*.31);
  }
 }
 for(let v=8;v<59;v++)for(let u=294;u<346;u++)if(Math.hypot(u-x,v-y)<24.05){
   frame.light[v*W+u]=frame.color[v*W+u]=0;
 }
 // The streak below the arch aligns with the gap in the clouds.
 p.glow(320,94,43,ice,.06+pulse*halo*.17);
 for(let i=0;i<44;i++){
  const f=frac(a*(2+i%4)+R(i,2)),xp=319+sin(TAU*(a*2+R(i,6)))*f*14,yp=124+f*87;
  const width=3+R(i,9)*(6+14*f);
  for(let u=-floor(width);u<=width;u++)
   p.blend(xp+u,yp+sin(.45*u+f*TAU)*.48,ice,cl(1-abs(u)/width)*bell(f)*(.11+.25*pulse));
 }
}
function braziers(p,t,B){
 const torch=painterFor(clearFrame(flames));
 const palette=['#381483','#6327ba','#863ee0','#aa56ed','#c07aff','#d897ff','#edc6ff','#fff8ff','#ffffff'];
 for(let side=0;side<2;side++){
  const cx=side?538:101,phase=t/D+side*.39,g=wind.at(cx,96);
  const f=.54+.46*noise(t,2.2,side+7);
  torch.place(cx,107,!!side,0);torch.lightK=.39;
  fire.draw(torch,frac(phase*3)*3,{palette,seed:side?23:7});
  p.glow(cx,96,40,violet,.10+f*.21);
  p.glow(cx,106,18,lilac,.055+.13*f);
  p.glow(cx+(side?29:-29),109,33,violet,.044+.17*f);
  const ref=side?529:110;
  for(let i=0;i<16;i++){
   const age=frac(phase*(2+i%4)+R(i,2)),xx=ref+R(i,4)*6-3+sin(12*age)*1.3;
   const yy=163+age*55;
   p.glow(xx,yy,6,violet,.16*bell(age)*f);
   for(let j=-2;j<=2;j++)p.blend(xx+j,yy,lilac,bell(age)*f*(.26-.07*abs(j)));
  }
  for(let i=0;i<(B?28:13);i++){
   const u=frac((3+i%4)*phase+R(i,8)),k=bell(u)**.55;
   const x=cx+sin(u*TAU+R(i,5)*TAU)*(3+9*u)+u*((R(i,2)-.5)*34+g*12);
   const y=102-u*(36+50*R(i,9));
   p.blend(x,y,lilac,k*.95);p.blend(x,y+1,violet,k*.87);
   p.glow(x,y,6,violet,k*.66);
   if(B&&i%7===2)star(p,x,y,k*.85,lilac,3);
  }
  for(let y=8;y<=109;y++)for(let x=cx-38;x<=cx+38;x++){
   const j=y*W+x,c=flames.color[j],l=flames.light[j],a=c>>>24;
   if(l)p.add(x,y,l,.51);
   if(a)p.blend(x,y,c,(a/255)*cl((109-y)*.42)*(y>86?.4:.83));
  }
 }
}
function moonwork(p,t,B){
 const ph=t/D;
 for(const [i,[cx,cy,w,h]] of nodes.entries()){
  const d=abs(i-10);
  const phase=i<4?.045+.042*(i%2):i>16?.84:.19+(6-d)*.077;
  const wave=bell(frac(ph-phase+.19)/.38),breath=wav(ph*2-.045*d)**2;
  const k=B?.09+.83*wave+.11*breath:.05+.33*breath;
  const tint=i<4?lilac:ice;
  p.glow(cx,cy,w*1.95,tint,k*(i<4?.39:.16));
  for(const [x,y,m] of relief[i]){
   const stroke=bell(frac(ph-phase+.09-(x-cx)*.004)/.18);
   p.blend(x,y,mix(silver.at(-1),white,stroke),k*m*.64);
   p.add(x,y,tint,.15*k*m);
  }
  if(!B)continue;
  if(i===0||i===2||i===10||i===5||i===15||i===17)star(p,cx+(i<4?3:0),cy-h/2,wave*(i===10?.6:1),tint,5);
  for(let z=0;z<(i<4?11:5);z++){
   const u=frac(ph-phase+.04-R(i,z)*.12)/.28;
   if(u>1)continue;
   const x=cx+(2*R(i+61,z)-1)*w*.76+sin(8*u+z)*u*6;
   const y=cy-(12+R(i+24,z)*34)*u;
   p.blend(x,y,white,bell(u)*.85);p.glow(x,y,5,tint,bell(u)*.48);
  }
 }
}
function night(p,t,B){
 const ph=t/8;
 // A draft threads through the openings below the balustrade. Wisps lift
 // in stages and trail back into the silhouette before the next wave.
 if(B)for(let side=0;side<2;side++)for(let n=0;n<9;n++){
   const age=frac(ph*2+R(n,53)+side*.32),power=bell(age);
   const X=20+R(n,27)*121,Y=364+R(n,16)*18-age*(68+R(n,18)*39);
   const shift=wind.at(side?640-X:X,Y);
   for(let v=0;v<24;v++){
     const u=v/24,shape=sin(PI*u),q=age*TAU+u*3+n*7;
     const dx=sin(q)*5+sin(q*2)*1.6+age*shift*11+u*6;
     const x=round(side?639-X-dx:X+dx),y=round(Y+v);
     if(v===0)star(p,x,y,power*.81,lilac,3);
     const w=1+floor(2.8*shape*(1+.46*sin(q*3)));
     for(let j=-w;j<=w;j++){
       const strength=power*shape*(1-abs(j)/(w+1));
       p.blend(x+j,y,ink,strength*.74);
       if(j===-w+1)p.blend(x+j,y,violet,power*shape*.44);
     }
   }
 }
 // Small broken silhouettes of floating black ash. Highlight only the windward side.
 for(let i=0;i<(B?78:48);i++){
  const side=i%2,age=frac(ph*(1+i%3)+R(i,7)),k=bell(age)**.69;
  const dx=R(i,1)*152, x0=side?639-dx:dx;
  const windX=wind.at(x0,280);
  const x=round(x0+15*sin(age*7+i)+windX*age*15),y=round(376-age*(137+R(i,2)*149));
  if(i%4===1){
    star(p,x,y,k*wav(age*2+.2),lilac,2);continue;
  }
  const n=round(1.3+R(i,14)*2), lean=sin(TAU*age*2+i);
  for(let j=0;j<=n;j++){
    const u=x+round(lean*j);
    p.blend(u,y+j,ink,k);p.blend(u+1,y+j,j===n?violet:ink,k*.91);
    if(j<n&&j>0)p.blend(u-1,y+j,mix(violet,lilac,wav(age*3+i)),k*.8);
  }
  p.glow(x,y+n,5,violet,k*.18);
 }
 // Distant, still pinpoints, outside the dark face and between the columns.
 for(let i=0;i<85;i++){
  const span=[[84,119],[160,205],[244,283],[359,394],[430,482],[525,553]][i%6];
  const x=round(span[0]+(span[1]-span[0])*R(i,3)),y=round(17+R(i,4)*41);
  const k=wav(ph*(2+i%3)+R(i,10))**3;
  if(i%6===2||i%6===3)star(p,x,y,k*.78,ice,2);
  else p.blend(x,y,white,k*.74);
 }
}
function paint(t,B){
 t=frac(t/D)*D;
 wind.time=t;
 const p=painterFor(clearFrame(frame));
 eclipse(p,t,B);braziers(p,t,B);moonwork(p,t,B);night(p,t,B);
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
  await bakeAtlas(join(out,'EclipseHallMotion.png'),frame,paint);
}else if(mode==='checks'){
  for(const b of [false,true]){
    const start=render(0,b);
    const diff=(a,b)=>a.reduce((s,p,i)=>s+abs(p-b[i]),0)/a.length;
    console.log('B?',b,'seam error',diff(start,render(8,b)),'last-first',diff(start,render(239/30,b)),'step',diff(start,render(1/30,b)));
    for(const i of [0,33,90,157,211])await sharp(render(i/30,b),{raw}).png().toFile(join(out,(b?'MoonB':'MoonA')+i+'.png'));
  }
}else{
  const b=mode==='B';
  assert.deepEqual(render(0,b),render(D,b));
  const ff=spawn(process.env.FFMPEG||'ffmpeg',['-loglevel','error','-y','-f','rawvideo','-pixel_format','rgb24','-video_size','1280x720','-framerate','30','-i','-','-c:v','libx264','-threads','4','-pix_fmt','yuv420p','-preset','fast','-crf','14','-movflags','+faststart',join(out,'eclipse-hall-'+mode+'.mp4')],{stdio:['pipe','inherit','inherit']});
  const done=once(ff,'close');
  for(let k=0;k<frames;k++)if(!ff.stdin.write(render(k/30,b)))await once(ff.stdin,'drain');
  ff.stdin.end();assert.equal((await done)[0],0);
}
