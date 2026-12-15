// MIT • original procedural sample assets, not the official character or voice pack.
// The generator only writes to a NEW directory. No image/audio inputs or network.
'use strict';
const {createCanvas, Path2D} = require('@napi-rs/canvas');
const fs = require('node:fs'), path = require('node:path'), zlib = require('node:zlib');
const root = path.resolve(process.argv[2] || path.join(__dirname, '..', 'demo-run'));
const art = path.join(root, '素材'), small = path.join(root, '角色', '小奶蛙');
const snd = path.join(art, '键鼠音效');
fs.mkdirSync(root); // EEXIST is intentional: never overlay a user's own asset pack.
for (const dir of [small,snd]) fs.mkdirSync(dir, {recursive:true});
const save = (dir,name,data) => fs.writeFileSync(path.join(dir,name),data,{flag:'wx'});
const ink = '#523525', peach = '#f49a85', mint = '#85bab2', gold = '#f1ce59';
const clamp = n => Math.max(0,Math.min(1,n));
function ease(x) { const t=clamp(x); return t*t*(3-2*t); }
const phase = (a,b,t) => ease((t-a)/(b-a));
const blend = (a,b,t) => a+(b-a)*t;

function draw(w,h,fn) {
  const image=createCanvas(w,h), c=image.getContext('2d');
  c.lineCap='round'; c.lineJoin='round';
  fn(c);
  return image;
}
function png(name,w,h,fn,dir=art) { save(dir,name+'.png',draw(w,h,fn).toBuffer('image/png')); }
function ellipse(c,x,y,rx,ry,col,angle=0) {
  c.fillStyle=col; c.beginPath(); c.ellipse(x,y,rx,ry,angle,0,2*Math.PI); c.fill();
}
function shape(c,d,col) { c.fillStyle=col; c.fill(new Path2D(d)); }
function line(c,x,y,midX,midY,bx,by,size,col) {
  c.strokeStyle=col; c.lineWidth=size; c.beginPath(); c.moveTo(x,y);
  c.quadraticCurveTo(midX,midY,bx,by); c.stroke();
}
function block(c,x,y,w,h,r,color) {
  c.fillStyle=color; c.beginPath(); c.roundRect(x,y,w,h,r); c.fill();
}
function skin(c,x,y,size,col=gold) {
  const g=c.createRadialGradient(x,y,5,x,y,size);
  g.addColorStop(0,'#fff3aa'); g.addColorStop(.62,col); g.addColorStop(1,'#d9a345'); return g;
}
function eye(c,x,y,r,closed=false) {
  if(closed) { line(c,x-r,y,x,y-r,x+r,y,r*.23,ink);return; }
  ellipse(c,x,y,r*1.15,r*1.15,'#fffae5');
  ellipse(c,x,y,r,r,'#86ae76');
  ellipse(c,x,y+.03*r,r*.60,r*.62,'#262120');
  ellipse(c,x-r*.2,y-r*.26,r*.14,r*.14,'#fff');
}
function grin(c,x,y,w,h) {
  c.save(); c.translate(x,y); c.scale(w,h);
  shape(c,'M-1,-.15 Q0,.14 1,-.15 C.80,1.30 -.81,1.30 -1,-.15Z',ink);
  shape(c,'M-.48,.60 Q0,.28 .48,.60 Q0,.98 -.48,.60Z',peach); c.restore();
}
function sprout(c,x,y,scale) {
  c.save(); c.translate(x,y); c.scale(scale,scale);
  ellipse(c,-16,-7,24,10,'#6da488',.55);
  ellipse(c,16,-14,25,11,'#8abf8e',-.71); c.restore();
}
function egg(c,col=gold) {
  const g=c.createRadialGradient(220,115,20,210,135,570);
  g.addColorStop(0,'#fffce0');g.addColorStop(.45,col);g.addColorStop(1,col);
  shape(c,'M306,0 C122,0 1,243 1,429 C1,599 125,680 306,680 C487,680 610,599 610,429 C610,243 490,0 306,0',g);
  ellipse(c,155,238,34,16,'#ffb5a3');ellipse(c,464,238,34,16,'#ffb5a3');
  eye(c,208,176,35);eye(c,409,175,36);grin(c,306,237,60,24);
  ellipse(c,302,451,161,137,'rgba(255,250,218,.58)');
  sprout(c,302,66,1.18);
}
function palm(c,w,h,frog) {
  const fill=frog?'#886235':skin(c,w*.3,h*.3,h);
  block(c,w*.18,0,w*.64,h*.69,w*.19,fill); ellipse(c,w/2,h*.56,w*.48,h*.31,fill);
  for(let i=0;i<4;i++) ellipse(c,w*(.16+.225*i),h*(.72+.065*Math.sin(i)),w*.135,h*.19,fill);
}
// Layout contract: 707x1249 tall frog, upper arms end at the mesh's elbow seams.
function frog(c,{lean=0,opening=0,guard=0,closed=false,arms=false,turn=0,bare=false}={}) {
  c.save(); c.translate(353,0);
  for (const s of [-1,1]) {
    const x=s*(166+107*guard)-turn*26, y=1197;
    line(c,s*156,810,s*(158+209*guard),1010,x,y,137,skin(c,-94,850,390));
    ellipse(c,x+s*20,y+10,99,42,'#906938');
  }
  c.translate(0,932);
  c.rotate(lean*.14);
  c.translate(0,-932+guard*97);
  const coat=skin(c,-105,285,745);
  shape(c,'M0,0 C-188,0 -170,182 -216,284 C-287,432 -302,554 -287,718 C-270,930 -177,972 0,970 C177,972 270,930 287,718 C302,554 287,432 216,284 C170,182 188,0 0,0',coat);
  ellipse(c,turn*98,638,207-49*Math.abs(turn),235,'#fff2ce');
  ellipse(c,turn*96,583,140-45*Math.abs(turn),155,'rgba(255,255,255,.27)');
  for(const s of [-1,1]){
    const x=s*295, y=604;
    line(c,s*170,313,s*311,361,x,y,98,skin(c,s*155,311,393));
    if (arms){
      const hx=s>0?blend(100,110,guard):blend(-100,-492,guard);
      const hy=s>0?blend(609,451,guard):blend(609,280,guard);
      line(c,x,y,blend(x*.93,s>0?231:-410,guard),blend(710,455,guard),hx,hy,94,'#f2cb63');
      ellipse(c,hx,hy,s<0?54:58,63,'#886235');
      if(s<0 && guard>.75) block(c,hx-42,hy-105,77,126,38,'#886235');
    }
  }
  if(!bare){
    c.save(); c.translate(turn*94,0);
    eye(c,-69,92,30,closed||opening>.10);eye(c,83,92,30,closed||opening>.10);
    grin(c,6,158,47+40*opening,11+81*opening);
    c.restore();
  }
  c.restore();
}
function tiny(c,raise=0) {
  for(const s of [-1,1]){
    const x=209+s*110;
    block(c,x-52,400,104,135,38,skin(c,x,415,128));
    line(c,209+s*115,242,209+s*194,274,209+s*179,368-204*raise,59,gold);
  }
  shape(c,'M209,3 C83,3 94,129 60,213 C-30,424 95,484 209,484 C323,484 448,424 358,213 C324,129 335,3 209,3',skin(c,176,120,405));
  eye(c,130,107,31);eye(c,290,107,31);grin(c,209,173,48,11+raise*13);
  sprout(c,207,50,1.19);
}
function tile(c,x,y,w,h,fn) {
  c.save(); c.beginPath(); c.rect(x,y,w,h);c.clip(); c.translate(x,y); fn(c); c.restore();
}
function atlas(name,n,cols,w,h,fn,dir=art) {
  png(name,cols*w,Math.ceil(n/cols)*h,c=>{
    for(let i=0;i<n;i++) tile(c,(i%cols)*w,Math.floor(i/cols)*h,w,h,
         ctx=>fn(ctx,i/(n-1)));
  },dir);
}
function pose(c,t,legs=false) {
  if(legs)c.translate(0,-211);
  c.translate(112,329); c.scale(.232,.232);c.translate(-353,-1249);
  frog(c,{turn:t,closed:true,arms:true,lean:t*.13});
}
function actors() {
  png('body-standard',611,680,c=>egg(c));
  png('hand-standard-four',345,440,c=>palm(c,345,440,false));
  save(art,'eyes-standard.txt','0.3404 0.2588 0.0573\n0.6694 0.2574 0.0589\n');
  png('frog-upper-arms',707,1249,c=>frog(c));
  png('frog-hand',205,300,c=>palm(c,205,300,true));
  save(art,'eyes-frog-upper-arms.txt','0.4017 0.07366 0.04243\n0.6167 0.07366 0.04243\n');
  png('frog-pat-original-profile',628,1251,c=>{
    c.translate(628,0); c.scale(-628/707,1); frog(c,{arms:true,turn:1,bare:true});
    grin(c,470,146,43,9);
  });
  atlas('frog-pat-profile-turn',16,16,224,330,(c,t)=>pose(c,t));
  atlas('frog-pat-leg-turn',33,6,224,119,(c,t)=>pose(c,t,true));
  atlas('frog-sleep-turn',41,8,224,330,(c,t)=>pose(c,-t));
  png('body',418,538,c=>tiny(c),small);
  png('peace',413,537,c=>{c.scale(.98,.99);tiny(c,1);},small);
  png('skip',504,540,c=>{c.translate(42,0);tiny(c,.72);},small);
  atlas('grab-turn',12,4,432,404,(c,t)=>{c.translate(59,0);c.scale(.75,.75);tiny(c,t*.72);},small);
  save(small,'eyes.txt','0.31099 0.19888 0.07416\n0.69378 0.19888 0.07416\n');
}
function peripherals() {
  png('keyboard-naidan',920,391,c=>{
    block(c,2,2,916,387,58,'#ab742f');block(c,2,2,916,362,58,'#f8d165');
    const rows=[[804,721,636,550,466,383,298,210,125],[791,699,613,526,441,354,268,181,94],
                [828,738,648,558,469,382,293,206,116],[829,740,457,178,89]];
    rows.forEach((row,j)=>row.forEach(x=>{
      const y=[72,148,226,306][j],wide=(j===3 && x===457),w=wide?454:68;
      block(c,x-w/2,y-23,w,65,32,'#c99139');
      block(c,x-w/2,y-33,w,65,32,wide?mint:'#fff2be');
      if(!wide) line(c,x-8,y-5,x+1,y-1,x+9,y-5,6,'#b27e4a');
    }));
  });
  png('mouse-naidan',215,280,c=>{
    block(c,4,5,208,274,101,'#a2682e');block(c,4,0,208,256,99,skin(c,68,52,233));
    line(c,107,6,106,30,106,58,4,'#b6934b');block(c,92,35,31,63,15,mint);
  });
}
function garments() {
  for (const [name,base] of [['christmas','#cc6243'],['bow','#ed9e99'],['nightcap','#9ab9dd']]) {
    png(name+'-outfit-reference',1254,1254,c=>{
      c.fillStyle=base;c.fillRect(0,0,1254,1254);
      for(let y=15;y<1254;y+=58) for(let x=20;x<1254;x+=58)
        ellipse(c,x+(y%116>58?25:0),y,9,9,'#fff3d4');
      if(name!=='bow'){
        line(c,244,400,566,136,969,357,91,'#fff3da');
        ellipse(c,218,426,78,80,'#fff3da');
      }else ellipse(c,623,209,61,73,'#ffc669');
    });
  }
  png('onsen-outfit-reference',600,254,c=>{
    block(c,55,62,490,117,47,'#fffdeb'); block(c,67,24,462,128,50,'#fcf6d5');
    line(c,102,108,268,83,494,108,12,mint);
  });
  for (const side of ['left','right']) png('angel-wing-'+side,348,345,c=>{
    if(side==='right'){c.translate(348,0);c.scale(-1,1);}
    shape(c,'M337,221 Q100,215 17,16 Q-12,155 91,165 Q40,202 156,225 Q117,302 328,272Z','#e1f7ff');
  });
  png('angel-halo',468,178,c=>{
    c.strokeStyle='#eca348';c.lineWidth=24;c.beginPath();c.ellipse(234,89,214,61,0,0,Math.PI*2);c.stroke();
    c.strokeStyle='#fff2a5';c.lineWidth=12;c.stroke();
  });
  const itemColors=['','#cb5239','#8dbdb9','#f9a1a2','#8cabd1','#fbfce8'];
  const sheet=draw(720,600,c=>{
    [gold,'#efacba','#abe0bb','#c5afe3','#a3d2ed'].forEach((col,j)=>{
      itemColors.forEach((accent,i)=>{
        tile(c,i*120,j*120,120,120,ctx=>{
          ctx.translate(16,17);ctx.scale(.145,.145);egg(ctx,col);
          if(i===2){ctx.strokeStyle='#e6b548';ctx.lineWidth=25;ctx.beginPath();ctx.ellipse(305,-12,183,42,0,0,6.2832);ctx.stroke();}
          else if(i===3){ellipse(ctx,246,37,83,51,accent,.34);ellipse(ctx,365,37,83,51,accent,-.34);ellipse(ctx,305,37,30,33,gold);}
          else if(i===5)block(ctx,148,0,316,89,34,accent);
          else if(i){ellipse(ctx,306,38,166,103,accent);block(ctx,103,40,406,65,32,'#fff2e2');}
        });
      });
    });
  });
  save(art,'wardrobe-previews.pbgra.gz',zlib.gzipSync(pbgra(sheet)));
}
function pbgra(canvas) {
  const b=Buffer.from(canvas.getContext('2d').getImageData(0,0,canvas.width,canvas.height).data);
  for(let i=0;i<b.length;i+=4){
    const a=b[i+3]/255, r=b[i];b[i]=Math.round(b[i+2]*a);
    b[i+1]=Math.round(b[i+1]*a);b[i+2]=Math.round(r*a);
  }
  return b;
}
// Frame order is the app's wire format, not playback order. Offsets index RAW deflate blocks.
function actionPack() {
  const table=Buffer.alloc(207*4), blocks=[table];
  let offset=table.length;
  for(let index=0;index<207;index++){
    const t=index<158?index:(index<173?index-173:index-15);
    const up=phase(-15,0,t)*(1-phase(164,191,t)), stance=phase(121,133,t)*(1-phase(158,180,t));
    const wave=(.5+.5*Math.sin(t*Math.PI/4))*phase(-1,4,t)*(1-phase(114,121,t));
    const frame=draw(288,296,c=>{
      const scale=.20;
      c.translate(162,291);c.scale(scale,scale);c.translate(-353,-1249);
      frog(c,{arms:true,opening:wave,turn:-.35*up,lean:up*(.19+.33*wave),guard:stance});
    });
    const block=zlib.deflateRawSync(pbgra(frame),{level:5});
    table.writeUInt32LE(offset,index*4);offset+=block.length;blocks.push(block);
  }
  save(art,'frog-laugh-v5.frames',Buffer.concat(blocks));
}
// Synthetic test cues only: generated PCM, no voices or sampled recordings.
function tone(name,length,notes,level) {
  const b=Buffer.alloc(length*2+44);
  const u32=(v,i)=>b.writeUInt32LE(v,i),u16=(v,i)=>b.writeUInt16LE(v,i);
  b.write('RIFF'); u32(b.length-8,4); b.write('WAVEfmt ',8); u32(16,16);u16(1,20);
  u16(1,22);u32(44100,24);u32(88200,28);u16(2,32);u16(16,34);b.write('data',36);u32(length*2,40);
  for(const [when,hz,d] of notes){
    const start=Math.round(when*44100);
    for(let i=0;i<d*44100&&i+start<length;i++){
      const t=i/44100,amp=ease(t/.003)*Math.exp(-t*5/d)*(1-ease(t/d));
      const wave=Math.sin(2*Math.PI*t*hz);
      b.writeInt16LE(Math.round(level*amp*wave),44+2*(i+start));
    }
  }
  save(snd,name+'.wav',b);
}
function sounds() {
  const ticks=['mouse_up0','mouse_down0','mouse_down1','space_up','space0','space1','enter','enter_up','backspace'];
  for(let i=0;i<8;i++)ticks.push('k'+i);
  for(let i=0;i<4;i++)ticks.push('up'+i);
  ticks.forEach((name,i)=>tone(name,1900,[[0,348+19*i,.04]],1350));
  tone('naidan-cheer',40439,[[.04,622,.25],[.58,784,.28]],5300);
  tone('small-frog-peace',4100,[[0,784,.08]],4700);
  tone('small-frog-hop',7000,[[0,587,.064],[.068,880,.075]],4700);
  tone('frog-laugh-v2',Math.round(44100*5.01),[0,1,3,6,7,10,12,13].map((i,j)=>[(8*i+2)/24,j%2?554:440,.177]),3950);
}
actors();peripherals();garments();actionPack();sounds();
save(root,'DEMO.txt','Procedural test art & tones only. Not the full visual or voice pack.\r\n');
console.log('Created test resources in', root);

