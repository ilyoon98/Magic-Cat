// Static UI art only. Never resample or write into the game's portrait atlases.
// node Docs/VisualReview-2026-12/portrait-seals.mjs <pixelfx> <pixelcore> <out-dir> [review.png]
import {createRequire} from 'node:module';
import {pathToFileURL} from 'node:url';
import {mkdirSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
const {createCanvas,ImageData,loadImage}=createRequire(import.meta.url)('@napi-rs/canvas');
const [fx,pc,out,review]=process.argv.slice(2);
const imp=(base,file)=>import(pathToFileURL(join(base,file)));
const {createFrame,painterFor,composite,hex,sparkle}=await imp(fx,'src/core/index.js');
const {rampFrom,litRamp,hexToLinear}=await imp(pc,'assets/engine/gfx/palette.js');
mkdirSync(out,{recursive:true});
const rune=[
 ['........55..','.....44576..','....457653..','..2457753...','.35687542...','24578753....','2588652.....','368643......','47522.......','62..........'],
 ['.....35...','...356....','..468.....','.3684.....','.5784.....','.5784.....','.45753...6','..45764576','...355665.','.....23...'],
 ['.....4.....','.....5.....','..3..6..3..','...45654...','...46764...','24667876642','...46764...','...45654...','..3..6..3..','.....5.....','.....4.....']
];
const {PI,cos,sin,round,abs,pow}=Math;
const N=192,m=N/2,step=PI/180;
const atlas=createCanvas(N*6,N).getContext('2d');
const doc=createCanvas(810,680).getContext('2d');
doc.imageSmoothingEnabled=false;
for(const hp of [2,1]){
 const base=hp===2?[0x271833,0x85413e,0xec7936,0xffb448,0xffe59a,0xfff3d4]:
  [0x260e32,0x6c173d,0xde2a4e,0xff5b52,0xff9581,0xffdfaa];
 const ramp=rampFrom(base,9),lit=litRamp(ramp,hexToLinear(base[4]),{steps:9,fill:[.48,.4,.5],litClamp:1});
 const asColor=n=>hex('#'+n.toString(16).padStart(6,'0'));
 const C=ramp.map(asColor),K=lit.map(asColor);
 for(let stage=1;stage<=3;stage++){
  const frame=createFrame(N,N),p=painterFor(frame);
  const gaps=hp===2?[[42,9],[225,6]]:[[42,15],[225,13],[117,16],[318,9],[162,7]];
  const broken=(angle,r)=>gaps.some(([a,w])=>abs((angle-a+540)%360-180+sin(r*.53)*2+(.24*(r-80)))<w);
  const pt=(a,r)=>[m-.5+r*cos(a*step),m-.5+r*sin(a*step)];
  // Two engraved edges with small beads of light. The broken side loses both rim and teeth.
  for(let y=0;y<N;y++)for(let x=0;x<N;x++){
   const u=x+.5-m,v=y+.5-m,r=Math.hypot(u,v);
   if(r<68||r>92)continue;
   const a=(Math.atan2(v,u)/step+360)%360;
   if(broken(a,r))continue;
   const edge=abs(r-86),inner=abs(r-78);
   const shine=pow(.5+.5*cos((a-226)*step),3);
   const period=abs((a+7.5)%15-7.5);
   if(edge<.88)p.dot(x,y,C[5+round(2*shine)],.89);
   else if(inner<.74||abs(r-89)<.58)p.dot(x,y,C[4],.68);
   else if(r>79&&r<85&&period<.52)p.dot(x,y,K[5],.78);
   else if(r>78&&r<86)p.dot(x,y,C[2],.15);
   if(abs(r-70)<.64&&a%45<27)p.dot(x,y,C[3],.62);
   if(r>86&&r<92&&period<.66&&a%45<30)p.dot(x,y,C[6],.68);
  }
  for(const [angle,gap] of gaps){
   for(const sign of [-1,1]){
    const [u,v]=pt(angle+sign*(gap+1),85);
    p.glow(u,v,14,C[3],.46);
    for(let j=0;j<(hp===2?4:7);j++){
     const [x,y]=pt(angle+sign*(gap-j*.9),84+sin(j*9+sign)*8);
     p.line(x,y,x+sign*(1+j%2),y+2,C[4+j%4],.9);
     p.dot(x,y+1,C[6],.78);
    }
   }
   const [x,y]=pt(angle,73);
   sparkle(p,x,y,3,C[7],C[3],.33);
  }
  // Each side carries the class emblem, clear of the face. Facets glint toward the top left.
  for(const side of [-1,1]){
   const x=m+side*80,y=m-1;
   for(let dy=-10;dy<=10;dy++)for(let dx=-10;dx<=10;dx++){
    const r=abs(dx)+abs(dy);
    if(r<=10)p.dot(x+dx,y+dy,r===10?C[5]:r===9?C[2]:C[0],.95);
   }
   const glyph=rune[stage-1];
   glyph.forEach((row,b)=>[...row].forEach((v,a)=>{
    if(v!=='.')p.dot(x+(stage===1?side:1)*(a-5),y+b-5,C[+v],1);
   }));
   p.glow(x,y,16,C[3],.62);
  }
  const rgba=new Uint8ClampedArray(N*N*4);composite(frame,rgba);
  const index=(stage-1)*2+(2-hp);
  atlas.putImageData(new ImageData(rgba,N,N),N*index,0);
  if(review){
   const org=await loadImage('Assets/Resources/Portraits/Stage'+stage+'/Stage'+stage+'_HP_Idle_Atlas.png');
   const x=135+(stage-1)*270,y=(2-hp)*340;
   doc.fillStyle='#0b1428';doc.fillRect(x-133,y,266,338);
   doc.globalAlpha=.60;
   doc.drawImage(atlas.canvas,N*index,0,N,N,x-128,y+43,256,256);
   doc.globalAlpha=1;
   doc.drawImage(org,0,160*(3-hp),112,160,x-112,y+10,224,320);
  }
 }
}
writeFileSync(join(out,'PortraitSeals.png'),atlas.canvas.toBuffer('image/png'));
if(review)writeFileSync(review,doc.canvas.toBuffer('image/png'));
