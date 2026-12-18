// Export the combined 3-1 through 3-3 trap as two synchronized, point-filtered strips.
// Run specimen.mjs with "unity". The original trial and Stage 1/2 sheets stay intact.
import {createHash} from 'node:crypto';
import {readFileSync,writeFileSync,existsSync} from 'node:fs';
import {join} from 'node:path';
import assert from 'node:assert/strict';

export function exportSeal({out,ctx,frame,idle,hurt,trap,fore,clasp,prism,swatch,fx,glow,honey,X,Y,W,H}){
 const lilac=swatch([0x281447,0x70409f,0xb882f5,0xe7c8ff,0xfff8ff]);
 const path='Assets/Resources/FloorObjects/Stage3/Trap_Stage3';
 const size=96, back=ctx(19*size,size),front=ctx(20*size,size);
 const study=ctx(5*size,4*size);
 const wheel=[1,3,5,7,9,11,13,15,17,19,21,23,25,27];
 const spikes=[0,0,1,3,5,7,9,11,13,15,17,20,23,26];
 for(let n=0;n<20;n++){
   const b=ctx(W,H),f=ctx(W,H);
   const i=n===0?0:n<=5?n:n<=15||n===19?6:n-9;
   frame(b,trap,i,X,Y);
   if(n>0&&n<15){
     // A locks on the fourth beat. B rises behind the head, with short facets in front.
     for(const [g,near] of [[b,false],[f,true]]){
       const layer=ctx(W,H);
       clasp(layer,wheel[n-1],near);
       g.globalAlpha=n>5?Math.max(0,1-(n-5)*.25):1;
       g.drawImage(layer.canvas,0,0);g.globalAlpha=1;
       if(n>2)prism(g,spikes[n-1],near,lilac);
     }
   }else if(n!==0){
     // Keep only the timer on the movable plane. The scattered clasps stay on the tile.
     if(i===6){
       const col=(n===19?10:6)*size;
       b.drawImage(fore,col,0,size,72,X-48,Y-48,size,72);
       f.drawImage(fore,col,72,size,24,X-48,Y+24,size,24);
     }else frame(f,fore,i,X,Y);
     if(n>=16&&n<=18){
       fx(f,p=>{
         for(let j=0;j<4;j++){
           const a=j*Math.PI/2+(n-16)*Math.PI/4,r=34-(n-16)*3;
           glow(p,X+Math.cos(a)*r,Y+Math.sin(a)*r,n===17?4:2,j%2?lilac.c:honey.c);
         }
       });
     }
   }
   const plane=(g,dest)=>dest.drawImage(g.canvas,X-48,Y-48,size,size,n*size,0,size,size);
   if(n<19)plane(b,back);
   plane(f,front);
   const x=n%5*size,y=Math.floor(n/5)*size;
   study.fillStyle='#40394f';study.fillRect(x,y,size-1,size-1);
   const show=g=>study.drawImage(g.canvas,X-48,Y-48,size,size,x,y,size,size);
   show(b);
   if(n>0&&n<15)frame(study,n<4?hurt:idle,0,x+48,y+48);
   show(f);
 }
 function save(tag,g){
   const file=path+'_Seal_'+tag+'.png';
   const meta=readFileSync(path+'_Foreground.png.meta','utf8');
   assert.match(meta,/filterMode: 0/);
   assert.ok(g.canvas.width<=2048);
   if(!existsSync(file+'.meta'))writeFileSync(file+'.meta',meta.replace(/^guid: .+$/m,'guid: '+createHash('md5').update('MagicCats/'+file).digest('hex')));
   writeFileSync(file,g.canvas.toBuffer('image/png'));
 }
 save('Cycle',back);save('Foreground',front);
 writeFileSync(join(out,'seal-study.png'),study.canvas.toBuffer('image/png'));
}
