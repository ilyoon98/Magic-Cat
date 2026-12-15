import {createRequire} from 'node:module';
import assert from 'node:assert/strict';
const sharp=createRequire(import.meta.url)('sharp');
const {min,round,floor}=Math;

// Atlas in bottom-up Unity UVs. One texel per 4x4 block indexes shared RGBA tiles.
// Store premultiplied colour plus emitted light in RGB, surface coverage in A.
export async function bakeAtlas(file,frame,paint){
  const {w:W,h:H}=frame,frames=240;
  assert(W===640 && H===360,'BattleBackdropMotion expects a 640x360 effect field');
  const size=4096,block=4,cols=size/block;
  const tex=Buffer.alloc(size*size*4),tile=Buffer.alloc(block*block*4);
  const lut=new Map();
  const offset=cols*Math.ceil((W/block)*(H/block)*frames/(size*block));
  for(let f=0;f<frames;f++){
    paint(f/30,true);
    for(let y=0;y<H;y+=block)for(let x=0;x<W;x+=block){
      let at=0,empty=true;
      for(let v=0;v<block;v++)for(let u=0;u<block;u++){
        const i=(H-1-y-v)*W+x+u,c=frame.color[i],l=frame.light[i],a=c>>>24;
        for(let d=0;d<24;d+=8){
          const value=((c>>>d)&255)*a/255+((l>>>d)&255);
          tile[at++]=min(255,round(value/6)*6);
        }
        tile[at++]=a;
        if(tile.readUInt32LE(at-4))empty=false;
      }
      if(empty)continue;
      const key=tile.toString('latin1');
      let id=lut.get(key);
      if(id===undefined){
        id=offset+lut.size;
        assert(id<cols*cols,'Motion atlas exceeds 4096px');
        lut.set(key,id);
        const start=block*((id%cols)+floor(id/cols)*size);
        for(let row=0;row<block;row++)tile.copy(tex,4*(start+row*size),row*block*4,(row+1)*block*4);
      }
      const index=(f*H/block+y/block)*W/block+x/block;
      tex.writeUInt32LE(id,index*4);
    }
  }
  const height=block*Math.ceil((offset+lut.size)/cols);
  console.log({offset,tiles:lut.size,height});
  assert(height<=size);
  await sharp(tex.subarray(0,size*height*4),{raw:{width:size,height,channels:4}}).flip().png({compressionLevel:9}).toFile(file);
}
