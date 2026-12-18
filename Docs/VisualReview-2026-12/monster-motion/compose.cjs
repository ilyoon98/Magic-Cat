const fs=require('fs'),path=require('path'),{createCanvas,ImageData,loadImage,GlobalFonts}=require('@napi-rs/canvas'),cp=require('child_process');
if(!process.argv[2])throw Error('Pass the absolute path to the isolated UnityCheck folder');
const D=__dirname,work=path.resolve(process.argv[2]),q=path.join(work,'BattleFrames'),W=896,H=384,S=W*H*3,order=[1,2,13,3,8,7,12,4,5,6,9,10,14],names={"1":"고블린","2":"오크","3":"켄타우로스","4":"슬라임","5":"소형 슬라임","6":"골렘","7":"아이볼","8":"그림자 손","9":"별나방","10":"도플갱어","12":"월식 담비","13":"가시 사냥개","14":"시계 부엉이"};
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
const ff=process.env.FFMPEG||'ffmpeg';
function run(args){cp.execFileSync(ff,['-y','-loglevel','error',...args],{stdio:'inherit'})}
for(const c of ['A','B']){
 run(['-threads','3','-i',path.join(D,'..','starlight-trio-'+c+'.mp4'),'-vf','crop=1536:384:0:256','-f','rawvideo','-pix_fmt','rgba',work+'/'+c+'.rgba']);
}
for(const id of order){
 run(['-f','rawvideo','-pixel_format','rgb24','-video_size','896x384','-framerate','30','-i',q+'/'+id+'.rgb','-vf','vflip,crop=800:360:48:12','-frames:v','180','-an','-g','15','-c:v','libx264','-preset','veryfast','-threads','3','-crf','15','-pix_fmt','yuv420p','-movflags','+faststart',D+'/unit-'+id+'.mp4']);
}
const {once}=require('events');
GlobalFonts.registerFromPath('C:/Windows/Fonts/malgunbd.ttf','MC');
const sets=[[1,8,9],[2,7,14],[13,12,10],[3,6,4,5]];
const titles=['근접 공격  /  별나방','직선 공격  /  시계 부엉이','동물형과 변신  /  도플갱어','보스와 슬라임 2종'];
const colors=['','#8de9c8','#d9b0ff','#9fceff'],gold='#ffda8d',white='#f4f6ff',gray='#a3b1ce';
const drafts=['A','B'].map(x=>fs.openSync(work+'/'+x+'.rgba','r')),bytes=1536*384*4,ab=new Uint8ClampedArray(bytes),src=draw(1536,384);
const p=draw(1600,864),N=180;
function box(x,y,w,h,c){p.fillStyle=c;p.fillRect(x,y,w,h)}
function label(txt,x,y,size=24,color=white,align='left'){p.fillStyle=color;p.textAlign=align;p.textBaseline='middle';p.font=size+'px MC';p.fillText(txt,x,y)}
function render(i,f){
 box(0,0,1600,864,'#0a0e1c');label('MAGIC CATS',24,34,23,gold);label('전투 모션 비교',204,34,28);label('0'+(i+1)+'   '+titles[i],456,34,24,gray);
 label(f<18?'등장':f<41?'이동 · 대기':f<65?'공격 예고':f<73?'공격':f<89?'명중':f<99?'공격 종료':f<123?'몬스터 피격': '처치 · 소멸',1576,34,25,f>=65&&f<89?gold:white,'right');
 box(980,32,364,5,'#323e5a');box(980,32,364*(f+1)/N,5,gold);box(980+364*73/N,25,3,19,white);
 for(let z=0;z<4;z++){
   const x=24+z%2*784,y=70+Math.floor(z/2)*390,id=sets[i][z];
   box(x,y,768,374,'#172036');
   if(id){
     const s=order.indexOf(id)<4?1:order.indexOf(id)<10?2:3;
     label('STAGE  0'+s,x+16,y+24,20,colors[s]);label(names[id],x+152,y+23,25);
     label((s===3?'현재 적용 중   /   ':'')+'Unity',x+750,y+24,19,gray,'right');
     p.drawImage(read(id,f+data[id].contact-73),56,30,768,324,x,y+50,768,324);
   }else{
     label('STAGE  03',x+16,y+24,20,colors[3]);label(names[sets[i][2]]+' 시안',x+152,y+23,25);
     label('시안 확대   /   미적용',x+750,y+24,19,gold,'right');
     box(x,y+50,768,324,'#10152c');
     for(let b=0;b<2;b++){
       const k=Math.min(239,f+59),cx=x+384*b;
       if(fs.readSync(drafts[b],ab,0,bytes,bytes*k)!==bytes)throw Error('draft EOF');
       src.putImageData(new ImageData(ab,1536,384),0,0);
       p.drawImage(src.canvas,30+[0,2,1][i]*498,0,480,384,cx+12,y+50,360,288);
       label(b?'B   잔광 강조':'A   동작 강조',cx+192,y+350,22,b?gold:white,'center');
     }
     box(x+383,y+50,2,324,'#273351');
   }
 }
}
(async()=>{
 for(const id of order){let {d,contact}=data[id];let last=d.findIndex(row=>row[3]=='off');console.log(id,contact,last,last-contact+73); if(last<128||last-contact+73>=N)throw Error('clip end '+id)}
 if(process.argv.includes('--check')){for(let i=0;i<4;i++){render(i,73);write(p,work+'/shot'+i)}return}
 const proc=cp.spawn(ff,['-loglevel','error','-y','-f','rawvideo','-pixel_format','rgba','-video_size','1600x864','-framerate','30','-i','-','-an','-c:v','libx264','-crf','15','-preset','veryfast','-threads','4','-pix_fmt','yuv420p','-g','15','-movflags','+faststart',D+'/motion-review.mp4'],{stdio:['pipe','inherit','inherit']});
 const done=once(proc,'close');
 for(let i=0;i<4;i++)for(let f=0;f<N;f++){
   render(i,f);
   if(!proc.stdin.write(p.canvas.data()))await once(proc.stdin,'drain');
 }
 proc.stdin.end();const [code]=await done;if(code)throw Error('encode '+code)
 run(['-i',D+'/motion-review.mp4','-filter_complex',"select='between(mod(n,180),52,96)',setpts=N/(15*TB),fps=15,trim=end_frame=180,scale=880:-2:flags=lanczos,split[v][p];[p]palettegen=max_colors=244:stats_mode=full[pal];[v][pal]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle",'-frames:v','180','-loop','0',D+'/strikes.gif']);
})();
