// Forest motion plate, Magic Cats. Render from the project root with Node 22+.
// node rune-forest.mjs <pixelfx checkout> <pixelcore> <output dir> [A|B|checks|unity]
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
const {drawLeaf}=await imp(fx,'src/fx/nature/_lib.js');
const {createWind}=await imp(pc,'assets/engine/live/core.js');
const {rampFrom,litRamp,hexToLinear}=await imp(pc,'assets/engine/gfx/palette.js');
const W=640,H=360,D=8,frames=D*30,raw={width:1280,height:720,channels:3};
const stage=await sharp('Assets/Resources/Stage/Shared/Arena1.png').resize(1280,720,{fit:'cover'}).removeAlpha().raw().toBuffer();
const wind=createWind({loop:D,scale:230,speed:.24,seed:511,baseX:0,gust:22});
const {floor,round,sin,cos,abs,max,min,pow,PI}=Math,TAU=2*PI;
const frac=x=>x-floor(x),cl=x=>max(0,min(1,x)),bell=x=>sin(PI*cl(x))**2;
const wav=x=>.5+.5*sin(x*TAU),R=(i,j)=>rand(617,i,j,5);
const packed=n=>hex('#'+n.toString(16).padStart(6,'0'));
const tones=(a,n)=>rampFrom(a,n).map(packed);
const water=tones([0x056881,0x14c5cd,0x74f4f6,0xf4ffff],13);
const cyan=hex('#5df7ff'),jade=hex('#82ff88'),amber=hex('#ffb541'),sun=hex('#ffeb8a'),white=hex('#fefff3');
const insect=tones([0x89ba45,0xe8ff59,0xffffde],6);
const leafRamps=[[0x16342b,0x608620,0xbce041,0xfffe91],[0x47391a,0xc18123,0xffbd38,0xffef83],[0x093d37,0x2f8d55,0x74db52,0xe5ff80]].map(cols=>{
  const skin=rampFrom(cols,10);
  const spec=litRamp(skin,hexToLinear(0xfff7c3),{fill:[.41,.51,.48],steps:8,litClamp:1,from:.35,to:1});
  return [cols[0],skin[3],skin[6],spec.at(-1)].map(packed);
});
const frame=createFrame(W,H);
const falls=[
 // origin, width, height, travel to left, foam spread, stride
 [420,79,28,27,2,5,1],[565,157,32,16,4,6,2],[438,313,27,16,6,5,2],[423,308,6,13,3,3,2]
];
function cascade(p,t,[x,y,w,h,lean,spill,speed],id){
  for(let j=0;j<w;j++){
    const k=id*101+j, u=j/w, delta=round(1.1*sin(u*7+1.7)+.6*cos(u*21));
    const a=y+delta, depth=h-delta+round(1.35*sin(j*1.7));
    const band=.5+.5*sin(j*1.36+id+sin(j*.69+TAU*t)*.36);
    const tuft=floor(j/3)+id*13;
    const flow=frac(t*speed*(1+floor(3*R(tuft,9))*.25)+R(tuft,21)+R(k,21)*.07);
    const lip=x+j;
    for(let row=0;row<=depth;row++){
      const v=row/depth, z=Math.sqrt(v);
      const fall=frac(z-flow), second=frac(z-flow+.43+R(k,10)*.22);
      const shine=max(bell(fall/.29),.67*bell(second/.18));
      const edge=cl(1-v*5), surface=cl(1-(1-v)*6);
      const facing=.5+.5*sin(j*2.5+sin(TAU*(v-t*speed))*.95);
      const view=.24*band+.22*facing+.62*shine+.39*edge+.26*surface;
      const cx=lip-round(lean*z+.45*sin(v*7+t*TAU+j*.12));
      p.blend(cx,a+row,water[min(12,round(1+11*view))],min(.94,.33+band*.2+shine*.6+edge*.21));
      if(row===0&&band>.35)p.blend(cx+1,a-1,water[11],.62);
    }
  }
  for(let i=0;i<w*2;i++){
    const k=i+id*1022,phase=frac(t*(1.5+.25*floor(R(k,41)*4))+R(k,7));
    const base=x-lean-1+R(k,19)*(w+3),cx=base+(R(k,16)-.5)*spill*2*phase;
    const cy=y+h+1+R(k,9)*2-(.4+R(k,6)**3*spill)*4*phase*(1-phase);
    const strength=.68*sin(PI*phase);
    p.blend(cx,cy,water[12],strength);
    if(i%3)p.blend(cx+1,cy+.5,water[10],strength*.94);
  }
  for(let i=0;i<12;i++){
    const a=frac(t*(.625+.125*(i%3))+R(i,4)),cx=x-lean+w*R(i,44),cy=y+h+.5+4*a;
    for(let j=-9;j<=9;j++){
      const k=j/(3+a*7);
      if(abs(k)>1||abs(k)<.3||j===-5)continue;
      p.blend(cx+j,cy-round(k*k*1.3),water[12],sin(PI*a)*.85);
    }
  }
  p.glowLine(x-lean,y+h,x+w-lean,y+h,10,cyan,.13+.06*cos(TAU*t));
}
// Sun broken by the high canopy. Narrow reflections move along paths surveyed on Arena1.
const reaches=[
 [430,109,482,117,2.5],[507,112,552,131,3],[548,133,591,148,4],[576,148,594,155,4],
 [563,176,608,197,5],[583,192,609,210,6],[605,210,588,242,7],
 [589,244,534,275,8],[533,275,509,296,6],[466,301,436,311,3],
 [449,333,379,359,9],[432,332,357,345,5],[584,288,623,319,4]
];
function glint(p,x,y,life,c,big){
  const l=sin(PI*life)**3;
  if(l<.02)return;
  p.glow(x,y,9,c,l*.68);
  p.blend(x,y,white,l);
  for(let j=1;j<=(big?4:2);j++){
    const k=cl(l*4.6-j);
    for(const s of [-1,1]){
      p.blend(x+s*j,y,white,k*.93);
      p.blend(x,y+s*j,white,cl(k*1.26-j*.19));
    }
  }
}
function brook(p,t,magic){
  for(const [i,[x,y,x1,y1,width]] of reaches.entries()){
    for(let n=0;n<20;n++){
      const k=604+i*351+n,a=frac(t*(.25+.125*(n%4))+R(k,1));
      const dx=x1-x,dy=y1-y, d=(R(k,5)*2-1)*width/Math.hypot(dx,dy);
      const xx=x+a*dx-dy*d,yy=y+a*dy+dx*d+.75*sin(a*TAU*2+R(k,9)*TAU);
      const l=round(1+R(k,7)*4),shine=bell(a)*(.56+.38*wav(a*2+R(k,6)));
      for(let j=-l;j<=l;j++)p.blend(xx+j,yy+.5*cos(j*.9+a*TAU),water[n%4?12:2],shine*(1-.6*abs(j/l)));
      if(n===5 || (magic&&n===14))glint(p,round(xx),round(yy),a,cyan,true);
    }
  }
  for(const [i,fall] of falls.entries())cascade(p,t,fall,i);
}
function lights(p,t,magic){
  const pulse=wav(t/4-.16)**2, radiance=(magic?.85:.23)*pulse;
  p.glow(113,108,43,jade,.075+.57*radiance);
  p.glow(113,111,18,jade,.06+.4*radiance);
  for(const [i,[x,y]] of [[66,71],[56,80],[43,140],[59,150],[147,73],[198,104],[496,108],[109,277],[494,277]].entries()){
    const f=wav(t*.75+R(i,4))*.17+wav(t*1.375+R(i,8))*.10;
    p.glow(x,y,10+16*f,amber,.14+f);
    p.glow(x,y+2,25,amber,.08+f*.5);
  }
  for(const [x,y,r] of [[81,29,49],[138,20,51],[220,41,54],[300,14,73],[396,32,100],[470,47,81]]){
    const g=wind.at(x,y);
    p.glow(x,y,r,sun,.03+.105*cl(.48+g));
  }
  if(!magic)return;
  // Follow the carved path out from the coil, then release a flock of seeds.
  const path=[[114,108],[116,111],[112,114],[107,112],[105,109],[106,103],[111,98],[116,95],[117,90],[115,87]];
  const u=frac(t/4+.03);
  for(let i=0;i<10;i++){
    const z=(u-.012*i)*20;if(z<0||z>=path.length-1)continue;
    const j=floor(z),a=frac(z),x=path[j][0]*(1-a)+path[j+1][0]*a,y=path[j][1]*(1-a)+path[j+1][1]*a;
    p.glow(x,y,5,jade,(1-i/10)*.8);p.blend(x,y,white,1-i/10);
  }
  for(let i=0;i<14;i++){
    const a=frac(u-.365-.24*R(i,3)),b=bell(a);
    const x=round(116+sin(11*a+R(i,6)*TAU)*a*20+a*a*(R(i,1)-.7)*128);
    const y=round(89-a*(39+R(i,9)*55)+a*sin(10*a)*5);
    p.glow(x,y,6,jade,b*.41);
    p.blend(x,y,white,b);
    if(i%6===0)glint(p,x,y,a,jade,false);
  }
}
const banks=[[11,78,87,83],[16,27,134,70],[8,158,101,79],[33,256,134,93],[143,44,112,69],[186,21,177,68],[513,29,122,111],[552,135,81,122],[490,248,128,108],[177,315,108,40]];
function fireflies(p,t,magic){
  for(let i=0;i<(magic?87:48);i++){
    const [x,y,w,h]=banks[i%banks.length],a=t/D+R(i,1),ph=TAU*a;
    const k=frac(a*(2+i%3)),flash=bell(k/.62),g=flash*.93+.07;
    const X=round(x+R(i,3)*w+sin(ph*2)*9+sin(ph*5)*2.7);
    const Y=round(y+R(i,4)*h+cos(ph*3)*5.3+4*sin(ph+R(i,9)*TAU));
    const colour=magic&&i%3===1?jade:insect[2];
    const big=i%4===0;
    p.glow(X+.5,Y+.5,big?14:8,colour,g*(big?1.03:.82));
    p.blend(X,Y,white,g);
    if(big){
      p.blend(X+1,Y,white,g);p.blend(X,Y+1,insect[4],g);
      p.blend(X-1,Y-1,colour,g*.54);
    }
  }
}
function breeze(p,t,magic){
  // Different drop heights frame the quiet centre, with near leaves crossing the low banks.
  const lanes=[[13,-16,98,171],[58,-20,137,86],[166,-11,52,138],[501,-13,75,119],[569,-12,96,211],
  [260,-18,90,114],[27,78,57,181],[136,45,38,163],[527,55,90,171],[597,108,62,141],
  [7,145,93,154],[20,203,78,142],[84,246,119,121],[155,270,86,116],[483,248,98,124],[566,224,88,140],
  [17,50,125,95],[481,5,150,74],[222,7,86,87],[105,12,114,80],[532,147,106,159],[41,230,152,130]];
  for(let i=0;i<lanes.length;i++){
    const [x,y,dx,dy]=lanes[i],a=frac(t/8+R(i,8)),near=i%3===1||i===12;
    const spin=TAU*(a*(2+i%3)+R(i,3)),size=(near?9:6)+floor(3*R(i,6));
    const gust=wind.at(x+dx*a,y+dy*a);
    const X=x+dx*a+(near?17:12)*sin(spin)+gust*13;
    const Y=y+dy*a-4*cos(spin*2)-sin(spin)*4+gust*3;
    const alpha=cl((1-a)*8)*(y<0?1:cl(a*9))*(near?1:.91);
    const pal=leafRamps[[0,1,0,2,0,1,2][i%7]];
    if(alpha<=0)continue;
    const angle=.83*cos(spin)+.37+gust*.34,flip=spin*(1+(i%2)*.5);
    drawLeaf({dot:(x,y,c)=>p.blend(x,y,c,c===pal[0]?alpha*.63:alpha)},X,Y,size,size*.3,angle,flip,pal);
    if(magic&&i%5===0)p.glow(X,Y,11,sun,.22*alpha);
  }
}
function shafts(p,t,magic){
  const drift=wind.at(362,40);
  for(const [i,[cx,w]] of [[392,6],[409,12],[422,3],[439,8],[457,2]].entries()){
    const strength=(magic?.22:.13)*(.18+.82*wav(t/8+.1*i));
    for(let y=0;y<146;y++){
      const x=cx-y*.59+round(drift*(5+y*.025)), r=w*(1+y/125);
      const fade=strength*cl((146-y)/82);
      for(let u=-floor(r);u<=r;u++){
        const k=fade*cl(4-4*abs(u/r))*(1-.16*cos(u*1.75));
        p.add(round(x+u),y,sun,k);
      }
    }
  }
  for(let i=0;i<39;i++){
    const a=frac(t/8+R(i,21)),y=round(6+111*a),x=round(389+R(i,59)*69-y*.59+drift*9+sin(TAU*a*3+i)*5);
    p.blend(x,y,white,bell(a)*(.29+.71*wav(a*3)));
    if(magic&&i%8===1)glint(p,x,y,a,sun,false);
  }
}
function paint(t,magic){
  wind.time=t;
  const p=painterFor(clearFrame(frame));
  shafts(p,t,magic);lights(p,t,magic);brook(p,t,magic);fireflies(p,t,magic);breeze(p,t,magic);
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
  await bakeAtlas(join(out,'RuneForestMotion.png'),frame,paint);
}else if(mode==='checks'){
  for(const b of [false,true]){
    const start=render(0,b);
    const diff=(a,b)=>a.reduce((s,p,i)=>s+abs(p-b[i]),0)/a.length;
    console.log('B?',b,'seam error',diff(start,render(8,b)),'last-first',diff(start,render(239/30,b)),'step',diff(start,render(1/30,b)));
    for(const i of [0,33,115,169,205])await sharp(render(i/30,b),{raw}).png().toFile(join(out,(b?'B':'A')+i+'.png'));
  }
}else{
  const b=mode==='B';
  assert.deepEqual(render(0,b),render(D,b));
  const ff=spawn(process.env.FFMPEG||'ffmpeg',['-loglevel','error','-y','-f','rawvideo','-pixel_format','rgb24','-video_size','1280x720','-framerate','30','-i','-','-c:v','libx264','-threads','4','-pix_fmt','yuv420p','-preset','fast','-crf','14','-movflags','+faststart',join(out,'rune-forest-'+mode+'.mp4')],{stdio:['pipe','inherit','inherit']});
  const done=once(ff,'close');
  for(let k=0;k<frames;k++)if(!ff.stdin.write(render(k/30,b)))await once(ff.stdin,'drain');
  ff.stdin.end();assert.equal((await done)[0],0);
}
