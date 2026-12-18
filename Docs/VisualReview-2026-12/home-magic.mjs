// Run from project root with <pixelfx> <pixelcore> <review-dir> [study|unity].
// Only transparent UI effects are exported. The menu uses the existing character atlas and sky.
import {createRequire} from 'node:module';
import {mkdirSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {pathToFileURL} from 'node:url';
import {existsSync,readFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
import assert from 'node:assert/strict';
const {createCanvas,ImageData}=createRequire(import.meta.url)('@napi-rs/canvas');
const [fx,pc,out,mode='study']=process.argv.slice(2);
mkdirSync(out,{recursive:true});
const moduleAt=(root,file)=>import(pathToFileURL(join(root,file)));
const {createFrame,painterFor,hex,composite,sparkle:glint}=await moduleAt(fx,'src/core/index.js');
const {litRamp,rampFrom,hexToLinear}=await moduleAt(pc,'assets/engine/gfx/palette.js');
const {sin,cos,round,floor,min,max,hypot,abs,PI}=Math, tau=2*PI;
const sat=x=>min(1,max(0,x)),u=(x,a,b)=>sat((x-a)/(b-a)),ease=t=>t*t*(3-2*t),wave=x=>sin(PI*sat(x));
const frac=x=>x-floor(x),rand=(j,k=0)=>frac(sin(j*45.271+k*81.78+8.9)*83935.031);
function ctx(w,h){const g=createCanvas(w,h).getContext('2d');g.imageSmoothingEnabled=false;return g}
const swatch=stops=>{
 const ramp=rampFrom(stops,9),lit=litRamp(ramp,hexToLinear(stops[3]),{steps:9,fill:[.47,.40,.59],litClamp:1});
 const pal=ramp.map(n=>'#'+n.toString(16).padStart(6,'0'));
 return {pal,c:pal.map(n=>hex(n)),lit:lit.map(n=>hex('#'+n.toString(16).padStart(6,'0')))}
};
function pixels(g,w,h,fn){
 const f=createFrame(w,h),dest=new Uint8ClampedArray(w*h*4);
 fn(painterFor(f));composite(f,dest,null,.36);const c=ctx(w,h);c.putImageData(new ImageData(dest,w,h),0,0);g.drawImage(c.canvas,0,0)
}
const root='Assets/Resources/Effects/',art={};
const moon=swatch([0x1c1438,0x682092,0xbf40de,0xf99cff,0xfff7ff]);
const gold=swatch([0x46205e,0xac5334,0xe78b3b,0xffd257,0xfffee6]);
const river=swatch([0x092457,0x135fbc,0x1db5ee,0x78f2ff,0xfcffff]);
const polar=swatch([0x191b62,0x026f9e,0x06b8ba,0x47ebca,0xd1fff6]);
const flash=(p,x,y,n,r,k)=>glint(p,x,y,n,r.c[8],r.lit[5],k*.48);
function strip(name,size,len,draw){
 const g=ctx(len*size,size);
 for(let i=0;i<len;i++){
   const a=ctx(size,size);
   draw(a,i,i/(len-1),size);
   g.drawImage(a.canvas,i*size,0);
 }
 art[name]={sheet:g.canvas,size,len};
 if(mode==='unity'){
   const file=root+'Home'+name+'.png',meta=readFileSync(root+'AstralSpark.png.meta','utf8');
   assert.ok(g.canvas.width<=2048);assert.match(meta,/filterMode: 0/);
   writeFileSync(file,g.canvas.toBuffer('image/png'));
   if(!existsSync(file+'.meta'))writeFileSync(file+'.meta',meta.replace(/^guid: .+$/m,'guid: '+createHash('md5').update('MagicCats/'+file).digest('hex')));
 }
}

// Frame endpoints are dark. Every hero has its own timing and spell vocabulary.
strip('Tide',48,16,(g,i,t,w)=>pixels(g,w,w,p=>{
 const k=wave(t),c=river.c;
 p.glow(24,24,13,c[5],.66*k);
 for(let j=0;j<2;j++){
  for(let h=0;h<23;h++){
   const a=t*6.3+PI*j-h*.10, r=3+9*(1-(1-t)**2)+h*.09;
   const x=24+r*cos(a),y=24+sin(a)*r*.63-cos(a)*5;
   p.dot(x,y,c[7-floor(h*.23)],k*(1-h/23));
   if(!h){p.dot(x+1,y,c[6],k);p.glow(x,y,4,c[4],.46*k)}
  }
 }
 for(let j=0;j<5;j++){
  const v=u(t,j*.068,.75+j*.06),h=wave(v),x=24+(j%2?-1:1)*(6+j*2),y=25-v*17+j;
  if(h>.1)flash(p,x,y,1+round(h*2),river,h*.84);
 }
 if(k>.15)flash(p,24,24,2+round(k*3),river,k);
}));
strip('Twins',48,16,(g,i,t,w)=>pixels(g,w,w,p=>{
 const k=wave(t);
 for(let j=0;j<2;j++){
  let r=j?gold:moon,c=r.c;
  for(let q=0;q<=17;q++){
   let a=j*PI+t*5.6-q*.113,x=24+(4+k*6)*cos(a),y=24-5*k+sin(a)*4-3*cos(a);
   p.dot(x,y,c[6-floor(q/4)],k*(1-q/18));
   if(q===0){p.glow(x,y,7,c[4],.65*k);if(k>.1)flash(p,x,y,round(1+2*k),r,k)}
  }
 }
 for(let j=0;j<6;j++){
  let v=frac(t+j/6),h=k*wave(v),x=11+rand(j)*26,y=29-v*23;
  p.dot(x,y,(j%2?moon:gold).c[6],h);
 }
}));
strip('Atlas',48,16,(g,i,t,w)=>pixels(g,w,w,p=>{
 const k=wave(t),stars=[[12,20],[18,12],[26,15],[31,8],[39,14]].map(([x,y])=>[x,round(y+10*(1-t))]);
 p.glow(25,26,13,gold.c[6],.31*k);
 for(let j=0;j<stars.length;j++){
  const [x,y]=stars[j],v=u(t,.08*j,.08*j+.23),h=k*ease(v),r=j%2?river:gold;
  if(!h)continue;
  if(j>0){
   const [x0,y0]=stars[j-1];
   p.line(x0,y0,x0+(x-x0)*v,y0+(y-y0)*v,gold.c[6],.68*k);
  }
  flash(p,x,y,round(1+2*h),r,h);p.glow(x,y,5,r.c[5],.6*h);
 }
}));
strip('Aurora',128,16,(g,i,t,w)=>pixels(g,w,w,p=>{
 const phase=tau*i/16,c=polar.c;
 // Two waves of light across the existing ridgeline. Use periodic phases for a clean loop.
 for(let x=0;x<128;x++){
  const a=x/128;
  for(let j=0;j<2;j++){
   const h=j?u(a,.32,.53)*(1-u(a,.77,.97)):u(a,.18,.33)*(1-u(a,.62,.79));
   if(h<.01)continue;
   const y=j?88+5*cos(x*.163)+2*sin(x*.24+phase):76-40*Math.tanh((x-55)*.056)+3*sin(phase+x*.19);
   const k=h*(.63+.27*sin(x*.135+phase)+.1*cos(x*.72-phase))*(.7+rand(x,j)*.3);
   const n=min(y,round((j?19:39)*(1+.23*sin(x*.2+phase))));
   for(let b=-2;b<n;b++){
    const f=max(0,b)/n,energy=(1-f)**1.7*(b<0?(3+b)/4:1);
    p.blend(x,y-b,c[round(5-4*f)],k*energy*(j?.57:.76));
   }
   p.blend(x,y,c[6],.43*k);
  }
 }
}));
strip('Comet',112,18,(g,i,t,w)=>pixels(g,w,w,p=>{
 const k=wave(t),x=87-t*80,y=39+t*32;
 if(k<.01)return;
 for(let b=0;b<26;b++){
  let a=(1-b/26)**1.5*k;
  if(x+b>=112)break;
  p.dot(x+b,y-b*.4,river.c[7-floor(b/6)],a);
  if(b<14)p.dot(x+b,y+1-b*.4,river.c[5],a*.42);
 }
 p.glow(x,y,6,river.c[5],.56*k);flash(p,x,y,round(1+k*2),gold,k);
 for(let j=0;j<12;j++){
  let b=rand(i,j)*24;
  if(x+b<112)p.dot(x+b,y-b*.4+rand(j,i)*5-2,river.c[6],.72*k*(1-b/24));
 }
}));
for(const [name,item] of Object.entries(art))console.log(name,item.len,item.size);
