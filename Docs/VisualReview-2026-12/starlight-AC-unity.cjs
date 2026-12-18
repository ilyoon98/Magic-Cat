const fs=require('fs'),path=require('path'),{createCanvas,ImageData,loadImage,GlobalFonts}=require('@napi-rs/canvas'),cp=require('child_process');
const D=__dirname,work=D,q=process.argv[2],W=896,H=384,S=W*H*3,order=[9,10,14],names={9:"별나방",10:"도플갱어",14:"시계 부엉이"};
const draw=(w,h)=>createCanvas(w,h).getContext('2d');
const data={},handles={};
const buf=Buffer.alloc(S);
for(const id of order){const d=fs.readFileSync(q+'/'+id+'.csv','utf8').trim().split(/\r?\n/).slice(1).map(s=>s.split(',')); const contact=d.findIndex(l=>+l[1]<3);data[id]={d,contact};handles[id]=fs.openSync(q+'/'+id+'.rgb','r');if(d.length!==210||contact<0||!d[58][9].includes('True')||fs.statSync(q+'/'+id+'.rgb').size!==210*S)throw Error('bad actor '+id)}
const frame=draw(W,H),mb=new Uint8ClampedArray(W*H*4);mb.fill(255);
function read(id,n){
 if(fs.readSync(handles[id],buf,0,S,S*Math.min(209,Math.max(0,n)))!==S)throw Error('missing frame');
 for(let y=0;y<H;y++){let k=(H-1-y)*W*3,j=y*W*4;for(let x=0;x<W;x++){mb[j++]=buf[k++];mb[j++]=buf[k++];mb[j++]=buf[k++];j++}}
 frame.putImageData(new ImageData(mb,W,H),0,0);return frame.canvas;
}
const write=(g,n)=>fs.writeFileSync(n+'.png',g.canvas.toBuffer('image/png'));

const {once}=require('events'),ff=process.env.FFMPEG||'ffmpeg';
const old=order.map(id=>cp.execFileSync(ff,['-loglevel','error','-i',path.join(D,'monster-motion','unit-'+id+'.mp4'),'-vf','crop=720:226:0:67','-pix_fmt','rgba','-f','rawvideo','-'],{maxBuffer:140*1024*1024}));
GlobalFonts.registerFromPath('C:/Windows/Fonts/malgunbd.ttf','MC');
const p=draw(1504,900),tile=draw(720,226),gold='#ffda8d';
function label(s,x,y,size,color){p.font=size+'px MC';p.fillStyle=color;p.fillText(s,x,y)}
function paint(f){
 p.fillStyle='#0b1022';p.fillRect(0,0,1504,900);
 label('03    별빛 성채    /    변경 전',24,46,27,'#d0dcf5');
 label('A + C     /    Unity 적용 후',760,46,27,gold);
 label(f<22?'등장':f<45?'접근':f<72?'공격 예고':f<103?'공격':f<127?'피격':'처치',1330,46,23,gold);
 for(const [i,id] of order.entries()){
   const y=106+260*i;
   const color=['#8cebdd','#e4acff','#92cdff'][i];
   label(names[id],24,y-9,21,color);
   label(names[id]+'    /    '+['프리즘 급습','교차 광선','시계 맥동'][i],760,y-9,21,color);
   const sz=720*226*4;
   tile.putImageData(new ImageData(new Uint8ClampedArray(old[i].buffer,old[i].byteOffset+f*sz,sz),720,226),0,0);
   p.drawImage(tile.canvas,24,y);
   p.drawImage(read(id,f),48,79,720,226,760,y,720,226);
 }
 p.fillStyle='#354157';p.fillRect(24,874,1456,5);p.fillStyle=gold;p.fillRect(24,874,Math.round(1456*f/179),5);
}
(async()=>{
 const enc=cp.spawn(ff,['-loglevel','error','-y','-f','rawvideo','-pixel_format','rgba','-video_size','1504x900','-framerate','30','-i','-','-an','-c:v','libx264','-crf','14','-preset','veryfast','-threads','4','-pix_fmt','yuv420p','-g','15','-movflags','+faststart',D+'/starlight-AC-unity.mp4'],{stdio:['pipe','inherit','inherit']});
 const done=once(enc,'close');
 for(let i=0;i<180;i++){
   paint(i);
   if(!enc.stdin.write(p.canvas.data()))await once(enc.stdin,'drain');
 }
 enc.stdin.end();const [code]=await done;if(code)throw Error('encode '+code);
 cp.execFileSync(ff,['-loglevel','error','-y','-i',D+'/starlight-AC-unity.mp4','-filter_complex','crop=752:900:752:0,fps=15,scale=600:-2:flags=lanczos,split[v][p];[p]palettegen=max_colors=256[pal];[v][pal]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle','-loop','0',D+'/starlight-AC-unity.gif']);
})();
