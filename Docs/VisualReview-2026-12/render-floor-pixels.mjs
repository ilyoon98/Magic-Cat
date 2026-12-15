// node render-floor-pixels.mjs <pixelfx checkout> <pixelcore skill> <output dir>
// pixelfx 5294518ce7c72e48b6100a744596e0acf57f2826, pixelcore 0.2, @napi-rs/canvas.
// Run at Magic Cats root. PNG packing only; art is sampled from the two pixel engines.
import { createRequire } from 'node:module';
import { pathToFileURL } from 'node:url';
import { join } from 'node:path';
import { writeFileSync } from 'node:fs';
const { createCanvas, ImageData, loadImage } = createRequire(import.meta.url)('@napi-rs/canvas');
const [fxRoot, pcRoot, out] = process.argv.slice(2);
const moduleAt = (root, name) => import(pathToFileURL(join(root, name)));
const {createFrame,createFx,clearFrame,composite,fit} = await moduleAt(fxRoot,'src/core/index.js');
const {burn,hotFirst,noiseFor}=await moduleAt(fxRoot,'src/fx/fire/_lib.js');
const {buildPaletteLUT,litRamp,rampFrom,hexToLinear} = await moduleAt(pcRoot,'assets/engine/gfx/palette.js');
const shots = {
  Fire: [0x381024,0xc52328,0xff5217,0xffb427,0xfff097,0xfffff4],
  Wood: [0x0c2027,0x105036,0x4d9b26,0x98e83b,0xe3ff8b,0xf9fff1],
  Water:[0x09143b,0x17429f,0x098de9,0x29d9ff,0xb7faff,0xfaffff],
  Earth:[0x251524,0x66321b,0xb66623,0xffb439,0xffea94,0xffffee]
};
const canvas=(w,h)=>createCanvas(w,h).getContext('2d');
const actor=await loadImage('Assets/Resources/Units/Stage1/Orc_Stage1.png');
const contact=canvas(128*8,128*4);
const tiles=await loadImage('Assets/Resources/Stage/Shared/Arena1.png');
contact.drawImage(tiles,0,0,1024,512);
const hex=n=>'#'+n.toString(16).padStart(6,'0');
const fade=x=>Math.min(1,Math.max(0,x));
let row=0;
for(const [key,anchors] of Object.entries(shots)){
  const ramp=rampFrom(anchors,18);
  const colors=[...ramp,...litRamp(ramp,hexToLinear(anchors[3]),{steps:8}),
    ...rampFrom([0x171225,0x665369,0xc3b9b4],7),0xffffff];
  const lut=buildPaletteLUT(colors,{size:32});
  const strip=[canvas(2048,128),canvas(2048,128)];
  const layers=[];
  // Advance the actual simulation through chosen action beats, preserving each effect's seed.
  async function layer(id,side,beats,scale,x,y,options={},pass,opacity=1){
    const mod=typeof id==='string'?await moduleAt(fxRoot,'src/fx/'+id+'.js'):id;
    const [w,h]=mod.meta.size, [ox,oy]=mod.meta.origin;
    const frame=createFrame(w,h), buf=new Uint8ClampedArray(w*h*4), tmp=canvas(w,h);
    const fx=createFx(mod,{x:ox,y:oy,light:.45,...options});
    let time=0;
    layers.push(i=>{
      const f=i*(beats.length-1)/15,j=Math.min(Math.floor(f),beats.length-2);
      const next=beats[j]+(beats[j+1]-beats[j])*(f-j);
      if(next<0)return;
      fx.update(next-time);time=next;
      clearFrame(frame);fx.draw(frame,pass);composite(frame,buf);
      tmp.putImageData(new ImageData(buf,w,h),0,0);
      const target=strip[side], [sx,sy]=Array.isArray(scale)?scale:[scale,scale];
      target.save();target.beginPath();target.rect(i*128,0,128,128);target.clip();
      target.imageSmoothingEnabled=false;
      target.globalAlpha=(typeof opacity==='function'?opacity(i):opacity)*fade((15-i)/3);
      target.drawImage(tmp.canvas,i*128+64+Math.round(x-ox*sx),84+Math.round(y-oy*sy),
        Math.round(w*sx),Math.round(h*sy));target.restore();
    });
  }
  if(key==='Fire'){
    const H=hotFirst(fit(rampFrom(anchors,9).map(hex),9)), NL=noiseFor(2);
    const tongues=[[-22,0,.69,5,1],[6,0,1,10,1],[23,0,.71,6,1],[-15,0,.93,8],
      [16,0,.84,9],[-4,0,.75,10],[-24,0,.46,5],[25,0,.40,4]];
    const pillar={
      meta:{size:[128,128],origin:[64,84],duration:1,loop:false,options:{}},
      draw(p,t){
        const rise=fade(t/.14),tail=fade((.82-t)/.39);
        if(!tail)return;
        burn(p,t,tongues,{H,D:2,NL,S:31,height:60*rise*tail,lean:.08,glow:.55,
          spread:22,smoke:3,puffs:4,licks:4,embers:22});
      }
    };
    await layer(pillar,0,[.018,.84],1,0,0,{},undefined,i=>fade((i+1)/2)*fade((15-i)/5));
    await layer('fire/fire-ring',1,[.23,.48,.87,1.22,1.82,2.7],[.86,1.33],0,-4,{reach:29,light:.22});
  }
  if(key==='Wood'){
    const green=rampFrom(anchors,8).map(hex);
    for(const side of [0,1]){
      const pass=side?'front':'back';
      await layer('nature/root-snare',side,[.22,.53,.83,1.55,1.87,2.58],[1.42,1.65],0,-1,
        {palette:green,glow:green.slice(3,7)},pass);
      await layer('nature/leaf-storm',side,[.21,1.94],.94,0,-1,
        {leaves:[...green.slice(2,6),...green.slice(3,7),...green.slice(4,8)],palette:green},pass,i=>fade((i+.1)/4));
    }
  }
  if(key==='Water'){
    const palette=rampFrom(anchors,8).map(hex);
    await layer('water/wave-crash',0,[.88,1.04,1.17,1.26,1.55,2.25],[1.18,1.46],-1,0,{palette},'front');
    await layer('water/splash',1,[.163,.31,.55,.98,1.45,2.36],.85,1,-1,{stone:false,palette},'front',.92);
  }
  if(key==='Earth'){
    await layer('impacts/ground-slam',0,[.016,.14,.38,.82,1.44,2.7],[.62,.83],0,-4,
      {reach:77,stone:'#b86a29',light:.55},undefined,i=>fade((12-i)/7));
    await layer('nature/boulder',1,[.485,.58,.74,.98,1.41,2.27],1,-112,-9,
      {palette:rampFrom(anchors,8).map(hex),size:11,light:.3});
  }
  for(let i=0;i<16;i++) for(const paint of layers)paint(i);
  for(const [s,target] of strip.entries()){
    const image=target.getImageData(0,0,2048,128),d=image.data;
    for(let j=0;j<d.length;j+=4){
      const x=(j/4)%128,y=Math.floor(j/8192);
      const a=Math.round(d[j+3]*fade(Math.min(x,127-x,y,127-y)/8));
      if(a<10){d.fill(0,j,j+4);continue}
      const index=(d[j]>>3)+32*(d[j+1]>>3)+1024*(d[j+2]>>3);
      const col=colors[lut.data[index*4]];
      d[j]=col>>16;d[j+1]=(col>>8)&255;d[j+2]=col&255;d[j+3]=a;
    }
    target.putImageData(image,0,0);
    writeFileSync(join(out,'Floor'+key+(s?'Front':'Back')+'.png'),target.canvas.toBuffer('image/png'));
  }
  for(let j=0;j<8;j++){
    const x=j*128,y=row*128;
    contact.imageSmoothingEnabled=false;
    contact.drawImage(strip[0].canvas,j*256,0,128,128,x,y,128,128);
    contact.drawImage(actor,x+32,y+27,64,64);
    contact.drawImage(strip[1].canvas,j*256,0,128,128,x,y,128,128);
  }
  row++;
}
writeFileSync(join(out,'contact.png'),contact.canvas.toBuffer('image/png'));
