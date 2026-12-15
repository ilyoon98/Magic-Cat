// Shared atlas writer and palette tools live in eclipse-effects.mjs.
// node Docs/VisualReview-2026-12/eclipse-effects.mjs <pixelfx> <pixelcore> <out> <contact.png> --astral
export async function buildAstral({strip,swatch,sparkle}){
 const {sin,cos,PI,max,min,round}=Math,turn=2*PI;
 const gold=swatch([0x241339,0x793d3b,0xce7328,0xffbd2e,0xffea7f,0xfff7c9,0xffffff]);
 const blue=swatch([0x151544,0x283f98,0x237cdc,0x47d6f8,0xadffff,0xffffff]);
 const tip=[
   ['....4....','...474...','...686...','.5688865.','468888864','.5688865.','...686...','...474...','....4....'],
   ['......3..........','.....45..........','....4563.........','...357764........','..357888764......',
    '.3578888887642...','46788888888887643','.3578888887642...','..357888764......','...357764........',
    '....4563.........','.....45..........','......3..........'],
   ['.5..........','..63........','...874......','...588764...','....68888763','...588764...','...874......','..63........','.5..........']
 ];
 // Keep collision centre on the brightest part, not on the tail.
 for(const [id,name] of ['Spark','Comet','Echo'].entries()){
   const s=strip(name,id===2?blue:gold,true);
   s.paint((p,i,C,m)=>{
     const a=turn*i/8;
     for(let j=0;j<28;j++){
       const x=m-j,y=sin(a-j*.3),k=1-j/29;
       if(id===0&&j>=17)continue;
       if(id===2){
         for(const side of [-1,1]){
           const v=m+side*round(2+1.8*y);
           if(j<15||((j+i)%6)<4)p.dot(x,v,C[6],k);
           p.dot(x,v+side,C[3],k);
         }
       }else{
         const w=id===1?round(4*k):0;
         for(let l=-w;l<=w;l++)p.dot(x,m+l,C[l===0?7:4],k);
         if(id===1)for(const side of [-1,1])p.dot(x,m+side*round(6+y*2),C[5],k*.9);
       }
       if((j+i*3)%9===3)p.dot(x,m+6*cos(j*2+a),C[6],k);
     }
     tip[id].forEach((line,y)=>[...line].forEach((n,x)=>{
       if(n!=='.')p.dot(m+x-[4,7,6][id],m+y-[4,6,4][id],C[n]);
     }));
     sparkle(p,m-1,m,(id===1?5:2)+sin(a),C[8],C[5]);
   });
   s.finish();
 }
 for(const [name,arrive] of [['Fold',false],['Unfold',true]]){
   const s=strip(name,blue);
   s.paint((p,i,C,m)=>{
     const t=i/15,a=t*PI,fade=min(1,(1-t)*2.7);
     for(let j=0;j<4;j++){
       const r=arrive?8+t*32:32*(1-t)+3,angle=j*PI*.5+a*.63;
       for(let l=0;l<24;l++){
         const b=angle-l*.049,x=m+r*cos(b),y=m+14+r*sin(b)*.41;
         p.dot(x,y,C[l<6?7:4],fade*(1-l/26));p.dot(x,y+1,C[2],fade);
         if(l===0)sparkle(p,x,y,2,C[8],C[5],fade);
       }
     }
     for(let j=0;j<13;j++){
       const u=(t+j*.31)%1,v=arrive?u:1-u,x=m+sin(j*2.4)*21,y=m+14-47*v;
       const start=sin(u*PI)*fade;
       for(let l=0;l<5;l++)p.dot(x,y+(arrive?l:-l),C[7-l],start);
     }
   });
   s.finish();
 }
 for(const [name,shade,small] of [['SparkHit',gold,true],['CometHit',gold,false],['EchoHit',blue,true]]){
   const s=strip(name,shade);
   const echo=shade===blue;
   await s.layer('impacts/hit-spark',[.025,.11,.19,.38,.62],echo?.33:small?.29:.48,0,0,{light:.3});
   s.paint((p,i,C,m)=>{
     const angle=echo?PI*.25:0,t=i/15;
     for(let j=0;j<4;j++){
       const a=angle+PI*.5*j+t*.22,r=5+(small?16:29)*Math.sqrt(t);
       const x=m+r*cos(a),y=m+r*sin(a);
       sparkle(p,x,y,1+(small?2:4)*(1-t),C[echo?6:7],C[3],.68*(1-t));
       for(let k=0;k<(small?5:9);k++){
         const b=a-k*.067;
         p.dot(m+r*cos(b),m+r*sin(b),C[k<2?6:4],1-t);
         p.dot(m+(r+1)*cos(b),m+(r+1)*sin(b),C[3],.88*(1-t));
       }
       for(let l=1;l<9;l++)p.dot(x-l*cos(a),y-l*sin(a),C[5],(1-l/10)*(1-t));
     }
   });
   s.finish();
 }
 const book=strip('Pages',gold);
 book.paint((p,i,C,m)=>{
   const t=i/15,u=1-t;
   for(const side of [-1,1]){
     for(let page=0;page<3;page++)for(let n=0;n<14;n++){
       const x=m+n*side,y=m+5-n*(.26+page*.24+.43*sin(PI*t))-5*t;
       p.dot(x,y,C[page*2+3],u);
       if(n===13)for(let l=1;l<=5;l++)p.dot(x,y+l,C[6],u);
     }
     sparkle(p,m+side*(14-11*t),m-3-15*t,2,C[7],C[4],u);
   }
   sparkle(p,m,m-7,2+3*sin(t*PI),C[8],C[6],u);
 });
 book.finish();
}
