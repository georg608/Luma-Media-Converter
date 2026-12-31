const fs=require("fs"), z=require("zlib");
function png(w,h,draw){
 const buf=Buffer.alloc((4*w+1)*h),u=n=>{let b=Buffer.alloc(4);b.writeUInt32BE(n>>>0);return b};
 const chunk=(name,d)=>{let b=Buffer.concat([Buffer.from(name),d]);return Buffer.concat([u(d.length),b,u(z.crc32(b))])};
 for(let j=0;j<h;j++)for(let i=0;i<w;i++){
   let c=draw(i/w,j/h);for(let k=0;k<4;k++)buf[j*(4*w+1)+4*i+k+1]=Math.min(255,Math.max(0,Math.round(c[k]??255)));
 }
 return Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk("IHDR",Buffer.concat([u(w),u(h),Buffer.from([8,6,0,0,0])])),chunk("IDAT",z.deflateSync(buf)),chunk("IEND",Buffer.alloc(0))])
}
let {sin,cos,exp,abs,pow,sqrt,min,max}=Math;
let mix=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t),sat=x=>min(1,max(0,x));
let seed=72;
fs.writeFileSync("glass.png",png(2000,1300,(x,y)=>{
 let c=[9,13,28],glow=(a,b,w,h,col)=>{let f=exp(-(((x-a)/w)**2+((y-b)/h)**2));for(let k=0;k<3;k++)c[k]+=f*col[k]};
 glow(.08,.26,.36,.53,[16,31,61]);glow(.93,.22,.37,.45,[59,32,104]);glow(.36,.9,.4,.32,[25,28,92]);glow(-.02,.68,.26,.27,[0,76,108]);
 for(let l=0;l<3;l++){
 let t=x*.95+.045*l,u=.65+.22*sin(t*6.8-1.10)-.09*l,v=.67+.24*cos(t*5.7-.64)-.12*l;
 let a=(y-u),b=(y-v),q=a/(v-u);
 let col=mix([38,220,248],[91,110,255],sat(x*2.7+.05*l));col=mix(col,[206,102,255],sat((x-.35)*2.6+.1*l));
 let f=.11*exp(-abs(a)*20)+.12*exp(-abs(b)*25);
 if(q>=0&&q<1) f+=(.12+.32*pow(1-q,4)+.09*pow(q,3)+.023*sin(14*q))*sat(abs(u-v)*50);
 let edge=exp(-abs(a)*550)+.8*exp(-abs(b)*620);
 for(let k=0;k<3;k++)c[k]=c[k]*(q>=0&&q<1?.83:1)+col[k]*f+edge*(col[k]+65)*.59;
 }
 let d=1-.75*exp(-(((x-.31)/.22)**2+((y-.53)/.31)**2)),r=((seed=seed*16807%2147483647)/2147483647-.5)*3;
 return c.map(v=>v*d+r)
}));
function icon(x,y){
 let c=[0,0,0,0];
 for(let k=0;k<3;k++){
 let a=x-.5,b=y-.31-.188*k;
 let dist=abs(a*.57)+abs(b);
 let outer=min(.274-dist,.403-abs(a));
 if(outer>0){
 let col=mix([[148,157,255],[86,180,255],[83,255,248]][k],[[124,65,231],[62,84,252],[37,117,253]][k],sat(x*.76+y*.4));
 if(outer<.012)col=mix(col,[235,255,255],.52);
 c=c[3]?mix(c,[...col,255],.76):[...col,255];
 }}
 return c;
}
let ico=png(256,256,icon);fs.writeFileSync("logo.png",ico);
let head=Buffer.from("00000100010000000000010020000000000016000000","hex");head.writeUInt32LE(ico.length,14);
fs.writeFileSync("Luma.ico",Buffer.concat([head,ico]));
