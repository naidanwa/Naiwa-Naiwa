// SPDX-License-Identifier: MIT
// Naiwa-Naidan original release-preview art and sound. No external art, samples,
// fonts or model files. Only writes to new directories specified by the caller.
'use strict';
const {createCanvas, loadImage, Path2D} = require('@napi-rs/canvas');
const fs = require('node:fs'), path = require('node:path'), zlib = require('node:zlib'), crypto = require('node:crypto');
if (!process.argv[2] || process.argv.length > 4) throw new Error('Usage: node MakeReleaseArt.cjs NEW_RUNTIME_DIRECTORY [NEW_REVIEW_DIRECTORY]');
const root = path.resolve(process.argv[2]), review = process.argv[3] && path.resolve(process.argv[3]);
if (review && (review === root || review.startsWith(root + path.sep))) throw new Error('Review must be outside runtime');
const art=path.join(root,'素材'),small=path.join(root,'角色','小奶蛙'),snd=path.join(art,'键鼠音效');
fs.mkdirSync(root);
for (const dir of [small,snd]) fs.mkdirSync(dir,{recursive:true});
if (review) fs.mkdirSync(review);
const gold=['#fff2a5','#f0cd61','#daa843','#b47833'];
const warm=['#fff9e5','#f2dfad','#d7b87a','#b48f57'];
const sage=['#edf5cd','#afbc7a','#708d59','#475d3b'];
const toe=['#d2b476','#af8d57','#86633a','#65472c'];
const night=['#ffc8a7','#c96652','#903d37','#66302f'];
const jaw=['#964433','#692c26','#4f2623','#331f21'];
const ease=x=>{const t=Math.max(0,Math.min(1,x));return t*t*(3-2*t);};
const mix=(a,b,t)=>a+(b-a)*t;
const step=(a,b,t)=>ease((t-a)/(b-a));
const max=Math.max;
const save=(dir,name,data)=>fs.writeFileSync(path.join(dir,name),data,{flag:'wx'});
const hash=b=>crypto.createHash('sha256').update(b).digest('hex');
function draw(w,h,fn) {
  const image=createCanvas(w,h), c=image.getContext('2d');
  c.lineCap='round';c.lineJoin='round';fn(c);return image;
}
function png(name,w,h,fn,dir=art) {save(dir,name+'.png',draw(w,h,fn).toBuffer('image/png'));}
function radial(c,x,y,r,tones) {
  const g=c.createRadialGradient(x,y,0,x,y,r);
  [0,.44,.82,1].forEach((t,i)=>g.addColorStop(t,tones[i]));return g;
}
function liner(c,x,y,u,v,tones) {
  const g=c.createLinearGradient(x,y,u,v);
  tones.forEach((a,i)=>g.addColorStop(i/(tones.length-1),a));return g;
}
function p(c,d,fill) {c.fillStyle=fill;c.fill(new Path2D(d));}
function mat(c,d,x,y,r,tones) {p(c,d,radial(c,x,y,r,tones));}
function stroke(c,d,paint,width) {
  c.strokeStyle=paint;c.lineWidth=width;c.stroke(new Path2D(d));
}
function el(c,x,y,rx,ry,paint,rot=0) {
  c.fillStyle=paint;c.beginPath();c.ellipse(x,y,rx,ry,rot,0,2*Math.PI);c.fill();
}
function block(c,x,y,w,h,r,paint) {
  c.fillStyle=paint;c.beginPath();c.roundRect(x,y,w,h,r);c.fill();
}
function shadow(c,x,y,rx,ry,value,rot=0) {
  c.save();c.translate(x,y);c.rotate(rot);c.scale(rx,ry);
  const g=c.createRadialGradient(0,0,.08,0,0,1);
  g.addColorStop(0,'rgba(100,58,24,'+value+')');g.addColorStop(1,'rgba(100,58,24,0)');
  el(c,0,0,1,1,g);c.restore();
}
function glint(c,x,y,r,opacity) {
  const g=c.createRadialGradient(x,y,0,x,y,r);
  g.addColorStop(0,'rgba(255,253,227,'+opacity+')');g.addColorStop(.62,'rgba(255,253,227,'+opacity*.58+')');g.addColorStop(1,'rgba(255,255,240,0)');
  el(c,x,y,r,r,g);
}
function eye(c,x,y,r,close=0,side=0) {
  c.save();c.translate(x,y);c.scale(r,r);
  const lid='M-.97,.24 Q0,.75 .97,.19';
  if(close>.97) {
    stroke(c,lid,'rgba(164,111,58,.53)',.17);stroke(c,'M-.87,.20 Q.02,.61 .86,.15','#654530',.11);
    c.restore();return;
  }
  el(c,-.005,.085,1.09,1.10,radial(c,-.16,-.27,1.5,['#fff8bb','#ecd17c','#bf9651','#b98744']));
  if (close>0) {
    const t=close;
    c.clip(new Path2D('M-1,.18 Q0,'+mix(-2.08,.54,t)+' 1,.18 Q0,'+mix(1.78,.54,t)+' -1,.18Z'));
  }
  el(c,0,0,1,1,radial(c,-.24,-.30,1.41,sage));
  el(c,.16*side,.023,.642,.648,liner(c,-.5,-.57,.42,.75,['#263029','#151e17','#0b130e']));
  glint(c,-.27+.16*side,-.31,.216,.93);glint(c,.23+.16*side,.34,.109,.37);
  c.restore();
}
function mouth(c,x,y,w,h,opened=0) {
  c.save();c.translate(x,y);c.scale(w,h);
  stroke(c,'M-.94,.24 Q0,.87 .94,.20','rgba(255,241,183,.70)',.31);
  mat(c,'M-1,-.10 Q-.56,-.035 0,-.06 Q.59,-.01 1,-.14 C.78,'+(1.24+.07*opened)+' -.79,1.24 -1,-.10Z',-.19,.03,1.29,jaw);
  if(opened>.32) p(c,'M-.69,.63 Q-.11,.28 .18,.49 Q.47,.36 .66,.61 Q.02,1.07 -.69,.63Z',liner(c,-.4,.42,.25,.88,['#df9a79','#af594a','#87483a']));
  c.restore();
}
function blush(c,x,y,rx,ry) {
  c.save();c.translate(x,y);c.scale(rx,ry);
  const g=c.createRadialGradient(-.12,0,0,0,0,1);g.addColorStop(0,'rgba(228,114,86,.49)');g.addColorStop(1,'rgba(234,123,94,0)');
  el(c,0,0,1,1,g);c.restore();
}
function egg(c,color=gold,cheeks=true) {
  const d='M306,2 C147,2 56,169 23,312 C-3,423 8,548 96,614 C150,660 228,678 306,678 C388,678 479,651 533,602 C615,530 624,419 590,309 C549,171 464,2 306,2Z';
  c.save();c.clip(new Path2D(d));
  mat(c,d,208,154,575,color);shadow(c,465,541,239,153,.12,-.22);
  c.restore();
  if(cheeks){blush(c,142,222,52,26);blush(c,472,219,49,25);}
  eye(c,208,176,35);eye(c,409,175,36);
  mouth(c,306,232,61,25);
}
function palm(c,w,h,frog) {
  c.save(); c.scale(w/240,h/300);
  const d='M52,-4 C87,-9 131,-11 162,6 C189,31 191,68 200,103 C216,124 233,150 237,199 C246,244 225,263 208,255 C199,251 192,239 191,230 C193,272 174,296 151,287 C140,283 137,276 135,260 C136,293 112,307 90,291 C75,279 75,258 75,249 C72,276 50,280 35,265 C20,250 29,209 32,194 C15,194 -6,178 5,147 C13,125 30,111 33,102 C37,55 35,12 52,-4Z';
  p(c,d,liner(c,38,19,143,282,frog?['#eed171','#ddbd68','#b69255','#8c693d']:['#ffeca4','#f1ca64','#dfa947','#c48e3c']));
  c.save();c.clip(new Path2D(d));shadow(c,186,232,88,80,.16);c.restore();
  for(const [x,y] of [[77,240],[133,250],[190,222]])stroke(c,'M'+x+','+y+' q-3,-16 -3,-26','rgba(109,71,39,.16)',2.9);
  c.restore();
}
function foot(c,x,y,s,a=0) {
  c.save();c.translate(x,y);c.scale(s,1);c.rotate(a);
  const d='M-59,-42 Q-46,-63 -8,-49 Q19,-43 25,-21 C49,-23 72,-11 80,-1 C89,11 80,28 65,28 Q57,38 43,35 Q34,49 13,40 Q3,49 -13,42 Q-55,43 -72,29 C-87,14 -85,-18 -59,-42Z';
  mat(c,d,-28,-41,132,toe);
  stroke(c,'M20,35 q-1,-9 -7,-10 M45,32 q-1,-8 -7,-11 M67,24 q-4,-8 -10,-10','rgba(87,56,33,.53)',3.6);
  c.restore();
}
// Articulated pieces with continuous shading; frame animation uses rotations
// and joint trajectories. No body texture is sampled or stretched between poses.
function limb(c,x,y,kx,ky,ex,ey,r,tones,falloff=1) {
  const cg=radial(c,kx-r*.3,ky-r*1.2,Math.abs(ey-y)+Math.abs(ex-x)+r*1.73,tones);
  stroke(c,'M'+x+','+y+' Q'+kx+','+ky+' '+ex+','+ey,cg,2*r);
  if(falloff<1) el(c,ex,ey,r*falloff,r*falloff,cg);return cg;
}
function arms(c,s,kind,turn,g,custom,layer='all') {
  const rear=(s===1 && turn<-.12)||(s===-1 && turn>.12);
  const x=353+s*(204-20*Math.abs(turn))+54*turn, y=396;
  const elbowX=353+s*(298-33*Math.abs(turn))+41*turn, elbowY=580;
  const tones=rear?['#f0d687','#e5bd60','#c99542','#ae7735']:gold;
  // Front client UVs anchor at the procedural upper arm's elbow at roughly y=.50.
  if(kind==='upper') {
    c.save();c.translate(353,0);c.scale(s,1);
    const d='M154,382 C237,315 306,406 325,475 C337,514 337,558 337,602 C337,639 278,641 255,616 C247,590 250,541 231,510 C210,488 192,483 144,477Z';
    mat(c,d,181,427,243,tones);c.restore();return;
  }
  let hx=mix(353+s*136, s>0?353+120:353-465,g), hy=mix(640,s>0?550:375,g);
  if(kind==='entry'||kind==='exit'){const h=custom;hx=mix(353+s*298,hx,h);hy=mix(633,hy,h);}
  if(kind==='sleep'){hx=353+s*137 + 93*turn;hy=621+s*10;}
  const bend=(_y)=>mix(elbowY+(_y||0),elbowY+(_y||0)-74*g,g);
  if (layer !== 'fore') limb(c,x,y,elbowX-s*16,mix(488,465,g),elbowX,bend(0),47,tones);
  if (layer === 'upper') return;
  limb(c,elbowX,bend(0),mix(elbowX+s*6,hx+s*83,.38),bend(83),hx,hy,43,tones);
  c.save();c.translate(hx,hy);
  c.rotate((s<0?-1:1)*mix(1.00,2.91,g*(s<0?1:.14)));
  c.translate(-51,-37);
  palm(c,103,122,true);c.restore();
}
function frog(c,q={}) {
  const {shift=0,dip=0,lean=0,turn=0,smile=0,close=0,guard=0,kind='upper',hand=1,bare=false}=q;
  c.save();c.translate(shift,0);
  for(const s of [1,-1]){
    const x=353+s*(169+111*guard)+35*turn,y=1199;
    limb(c,353+s*140+28*turn,846+dip,353+s*(181+212*guard)+38*turn,1020-20*guard,x,y-49,75,gold);
    foot(c,x,y,s,guard*s*.12);
  }
  c.translate(353,858+dip);c.rotate(lean);
  c.scale(1-.13*Math.abs(turn),1);
  c.translate(-353,-858);
  if(kind!=='upper') arms(c,1,kind,turn,guard,hand,'upper');
  const d='M353,4 C232,4 201,96 203,163 C206,251 152,320 100,416 C46,516 65,688 102,789 C134,892 208,977 359,980 C498,980 584,929 620,802 C664,658 661,489 615,409 C566,324 499,237 502,152 C503,71 462,4 353,4Z';
  c.save();c.clip(new Path2D(d));mat(c,d,266,243,758,gold);shadow(c,527,791,187,156,.19,-.2);
  const x=353+turn*108,y=640;
  c.save();c.translate(x,y);c.scale(1-.22*Math.abs(turn),1);
  mat(c,'M-204,40 C-190,-87 -134,-186 0,-197 C103,-196 178,-125 198,-7 C221,124 142,224 -1,218 C-141,218 -220,130 -204,40Z',-72,-95,357,warm);
  shadow(c,103,171,123,58,.14,-.2);c.restore();
  c.restore();
  if(kind==='upper'){arms(c,-1,kind,turn,guard,hand);arms(c,1,kind,turn,guard,hand);}
  else {
    // Far forearm rests over the belly instead of vanishing behind the side.
    // The overlap order is stable through yaw and throughout the martial pose.
    arms(c,1,kind,turn,guard,hand,'fore');
    arms(c,-1,kind,turn,guard,hand);
  }
  const ax=353+turn*123, ay=91+14*Math.abs(turn);
  shadow(c,ax,139,155,82,.075);
  const offsetL=-69*(1+turn*.31),offsetR=83*(1-turn*.31);
  if(!bare){
    eye(c,ax+offsetL,ay,30*(1+turn*.22),close,turn);
    eye(c,ax+offsetR,ay-1-4*turn,30*(1-turn*.22),close,turn);
  }
  mouth(c,ax+4,155-31*smile,Math.max(38,47+44*smile-15*Math.abs(turn)),6+101*smile,smile);
  c.restore();
}
function tiny(c,variant='idle',amount=0) {
  const d='M208,5 C119,5 84,55 84,137 C84,182 58,212 50,268 C41,318 48,373 57,404 C75,465 130,485 208,485 C290,485 342,463 361,402 C375,356 370,306 366,273 C357,222 331,178 331,132 C331,55 296,5 208,5Z';
  for (const s of [-1,1]) {
    const y=variant==='hop'?501+9*s:511,x=208+s*(113+12*amount);
    c.save();c.translate(x,y);c.rotate(s*(variant==='hop'?.12:.035));
    mat(c,'M-47,-104 C-49,-63 -54,-36 -54,-17 C-54,18 -35,20 3,20 C42,20 58,11 56,-20 C54,-46 43,-73 48,-104Z',-22,-91,137,gold);c.restore();
    if(variant==='greet'&&s===-1){
      limb(c,103,238,55,236,31,131,24,gold);
      limb(c,31,134,17,107,21,85,8,gold);
      limb(c,34,134,38,112,42,93,8,gold);
    }else{
      c.save();c.translate(208,0);c.scale(s,1);
      mat(c,'M121,246 C168,224 186,251 202,300 C213,333 205,379 187,398 C168,413 153,399 150,366 C146,321 139,300 111,291Z',137,261,122,gold);c.restore();
    }
  }
  c.save();c.clip(new Path2D(d));mat(c,d,159,138,413,gold);shadow(c,283,425,137,81,.15,-.15);
  mat(c,'M-10,320 C46,194 96,177 184,184 C283,186 363,248 359,335 C360,423 287,470 203,467 C105,464 44,440 -10,320Z',161,270,244,['#fff6c6','#f9df91','#e6bc63','#d6ad53']);
  c.restore();
  eye(c,130,107,31,0,-.1);eye(c,290,107,31,0,-.1);
  mouth(c,210,170,48,variant==='idle'?10:22);
}
function tile(c,x,y,w,h,fn) {
  c.save();c.beginPath();c.rect(x,y,w,h);c.clip();c.translate(x,y);fn(c);c.restore();
}
function atlas(name,n,cols,w,h,fn,dir=art) {
  png(name,cols*w,Math.ceil(n/cols)*h,c=>{
    for(let i=0;i<n;i++)tile(c,(i%cols)*w,Math.floor(i/cols)*h,w,h,ctx=>fn(ctx,i/(n-1),i));
  },dir);
}
function fitFrog(c,q={},ratio=.236) { c.translate(112,327);c.scale(ratio,ratio);c.translate(-353,-1249);frog(c,q); }
function actors() {
  png('body-standard',611,680,c=>egg(c));
  png('hand-standard-four',345,440,c=>palm(c,345,440,false));
  save(art,'eyes-standard.txt','0.3404255 0.25882353 0.057283142\n0.6693944 0.25735294 0.0589198\n');
  png('frog-upper-arms',707,1249,c=>frog(c));
  png('frog-hand',205,300,c=>palm(c,205,300,true));
  save(art,'eyes-frog-upper-arms.txt','0.40169731 0.07285829 0.042432815\n0.61669024 0.07205765 0.042432815\n');
  png('frog-pat-original-profile',628,1251,c=>{
    c.translate(628,0);c.scale(-628/707,1);
    frog(c,{turn:.27,kind:'sleep',lean:.017,bare:true});
  });
  atlas('frog-pat-profile-turn',16,16,224,330,(c,t)=>fitFrog(c,{turn:.26*t,kind:'sleep',close:1,lean:.015*t}));
  atlas('frog-pat-leg-turn',33,6,224,119,(c,t)=>{c.translate(0,-211);fitFrog(c,{turn:.26*t,kind:'sleep',close:1,lean:.015*t});});
  atlas('frog-sleep-turn',41,8,224,330,(c,t)=>fitFrog(c,{turn:-.31*t,kind:'sleep',close:1,lean:-.072*t,dip:t*38}));
  png('body',418,538,c=>tiny(c),small);
  png('peace',413,537,c=>{c.translate(1,1);c.scale(.98,.99);tiny(c,'greet');},small);
  png('skip',504,540,c=>{c.translate(40,1);c.rotate(.032);tiny(c,'hop',.8);},small);
  atlas('grab-turn',12,4,432,404,(c,t)=>{
    c.translate(59,0);c.scale(.75,.75);
    c.translate(209,242);c.rotate(.1*t);c.translate(-209,-242);tiny(c,t>.75?'hop':'idle',t);
  },small);
  save(small,'eyes.txt','0.31100478 0.19888476 0.074162679\n0.6937799 0.19888476 0.074162679\n');
}
function peripherals() {
  png('keyboard-naidan',920,391,c=>{
    block(c,3,6,914,383,56,liner(c,70,111,860,384,['#e2b566','#a67542','#875439']));
    block(c,3,2,914,373,56,liner(c,150,45,829,396,['#f9df98','#eac26e','#b78449']));
    block(c,25,25,870,343,43,liner(c,89,47,94,373,['#cc9e55','#dbb272','#bb9050']));
    const rows=[[804,721,636,550,466,383,298,210,125],[791,699,613,526,441,354,268,181,94],
      [828,738,648,558,469,382,293,206,116],[829,740,457,178,89]];
    const legends=['QWERTYUIO','ASDFGHJKL','ZXCVBNM.P'];
    const side=['#eff0cd','#d8e3a7','#abc182'];
    const shell=['#fff6d8','#eedcb0','#caab72'];
    rows.forEach((row,j)=>row.forEach((x,i)=>{
      const y=[72,148,226,306][j],wide=(j===3&&x===457),w=wide?454:68;
      block(c,x-w/2-1,y-31,w+3,68,30,'#916539');
      block(c,x-w/2,y-32,w,61,28,liner(c,x,y-29,x,y+29,wide?side:shell));
      block(c,x-w/2+6,y-28,w-12,45,24,liner(c,x,y-28,x,y+17,wide?['#eef4c5','#d3de9a']:['#fff9e1','#f2e4bb']));
      c.save();c.translate(x,y);c.scale(-1,1);
      if(j<3){
        // Engraved strokes, intentionally abstract; no platform font dependency.
        const code=legends[j].charCodeAt(i), j0=code&1?-8:6;
        stroke(c,'M-8,6 L'+j0+',-7 L9,5','rgba(123,101,67,.57)',4.2);
      }else if(wide)stroke(c,'M-35,3 Q0,-9 35,3','rgba(95,114,61,.50)',5.2);
      else el(c,-3,-1,5,5,'rgba(123,101,67,.52)');
      c.restore();
    }));
    for(let i=0;i<3;i++)el(c,50+i*14,365,3.1,3.1,i? '#bd934e':'#e7f0ac');
  });
  png('mouse-naidan',215,280,c=>{
    c.translate(215,280);c.scale(-1,-1);
    const d='M106,2 C49,3 23,24 11,77 C-9,152 0,227 41,261 C79,293 147,283 180,260 C220,228 225,156 206,77 C193,25 164,1 106,2Z';
    mat(c,d,60,51,269,['#fff2b4','#ecd48b','#c6a264','#996d3d']);
    const inner='M106,9 C51,9 31,31 24,76 C20,99 23,118 30,126 Q61,138 94,129 L107,115 L124,129 Q157,138 184,125 C200,106 194,82 192,62 C180,23 150,9 106,9Z';
    mat(c,inner,69,38,152,['#fff5c2','#f3dda0','#dcbc7f','#b99756']);
    stroke(c,'M106,10 L106,115 M32,125 Q67,136 96,128 M117,128 Q153,136 180,125','rgba(124,92,47,.45)',3.6);
    block(c,92,37,29,65,14,liner(c,92,44,118,44,['#a39b60','#64794a','#4f623f']));
    for(let i=0;i<5;i++)stroke(c,'M95,'+(49+8*i)+' h19','rgba(233,237,174,.35)',1.3);
    block(c,7,104,10,26,4,'#9d864d');block(c,7,136,9,29,4,'#a18a4c');
    el(c,106,215,8,8,'#dfe6a4');el(c,102,213,2,2,'#f1f0bc');
  });
}
function bow(c) {
  const d='M613,149 C470,28 414,84 378,181 C335,313 413,352 528,296 Q573,261 624,281 Q663,261 718,293 C831,355 903,312 877,172 C847,79 777,21 635,149Z';
  mat(c,d,538,107,366,night);
  shadow(c,623,255,202,56,.22);block(c,568,145,118,146,54,radial(c,600,170,143,['#ffe4b1','#eaa872','#ca7760','#a65346']));
}
function fabrics(c,name) {
  const pal={christmas:['#f9a288','#d77051','#b04438','#8b342d'],
   bow:['#ffd7bd','#e99883','#bd695e','#9d5148'],nightcap:['#d6e4df','#8fb4b9','#588688','#3d6364']};
  const ts=pal[name];
  c.fillStyle=liner(c,220,134,815,775,ts);c.fillRect(0,0,1254,1254);
  for(let y=-20;y<1254;y+=37)stroke(c,'M0,'+y+' Q560,'+(y+34)+' 1254,'+(y-15),'rgba(255,250,225,.075)',3.8);
  for(let y=31;y<1254;y+=72)for(let x=26;x<1254;x+=67){
    const u=x+(y%144===31?0:28);
    if(name==='nightcap')p(c,'M'+u+','+(y-10)+' l3,7 7,3 -7,3 -3,7 -3,-7 -7,-3 7,-3z','rgba(252,245,214,.52)');
    else el(c,u,y,4.6,4.6,'rgba(255,238,206,.35)');
  }
  if(name==='bow'){bow(c);return;}
  const pom=name==='nightcap'?[177,478]:[215,451];
  mat(c,'M224,343 Q489,151 707,230 Q827,254 931,380 L935,429 Q673,240 430,381 Q310,442 226,399Z',537,302,412,warm);
  el(c,pom[0],pom[1],49,50,radial(c,pom[0]-16,pom[1]-18,68,warm));
  if(name==='christmas'){
    for(let i=0;i<3;i++)stroke(c,'M210,'+(641+i*22)+' Q620,'+(748+i*13)+' 1016,'+(626+i*13),'rgba(255,232,187,.43)',9);
  }
}
function pbgra(image) {
  const b=Buffer.from(image.getContext('2d').getImageData(0,0,image.width,image.height).data);
  for(let i=0;i<b.length;i+=4) {
    const r=b[i],a=b[i+3]/255;b[i]=Math.round(b[i+2]*a);b[i+1]=Math.round(b[i+1]*a);b[i+2]=Math.round(r*a);
  }
  return b;
}
function garments() {
  for(const n of ['bow','nightcap','christmas'])png(n+'-outfit-reference',1254,1254,c=>fabrics(c,n));
  png('onsen-outfit-reference',600,254,c=>{
    block(c,12,17,574,213,85,liner(c,113,38,520,231,['#fbf5de','#e1d7b7','#c8b690']));
    block(c,18,32,565,137,65,liner(c,27,37,518,198,['#fffbed','#f3ead2','#e5d9b7']));
    stroke(c,'M47,143 Q299,114 554,149','rgba(123,150,120,.49)',15);
    stroke(c,'M47,168 Q299,141 553,173','rgba(116,142,115,.31)',5);
  });
  for(const side of ['left','right'])png('angel-wing-'+side,348,345,c=>{
    if(side==='right'){c.translate(348,0);c.scale(-1,1);}
    mat(c,'M341,188 C228,193 100,143 31,37 Q9,8 7,44 C1,104 12,146 45,177 Q18,174 22,193 C29,220 62,239 91,246 Q54,254 72,275 C111,307 201,316 267,277 Q307,251 343,232Z',76,84,302,['#fbffff','#e8f4ec','#b9d2cd','#93afad']);
    stroke(c,'M37,92 Q114,198 244,215 M48,192 Q116,241 203,241 M86,259 Q147,276 193,271','rgba(113,151,146,.27)',4.5);
  });
  png('angel-halo',468,178,c=>{
    c.lineWidth=27;c.strokeStyle=liner(c,108,36,294,152,['#ffeab2','#eac25a','#c79544']);
    c.beginPath();c.ellipse(234,89,211,60,0,0,2*Math.PI);c.stroke();
    stroke(c,'M35,71 Q67,24 212,24','rgba(255,253,208,.73)',7.4);
  });
  const palettes=[gold,['#ffeadf','#f2b8bd','#d48797','#b16a7d'],['#f2f5ca','#bfdbad','#8fb78c','#6c976e'],['#f5e8f2','#d4b7dc','#aa8cb6','#96739f'],['#e7f4ef','#b5dbe1','#84b5cc','#6394ad']];
  const thumbs=draw(720,600,c=>{
    palettes.forEach((col,y)=>{
      for(let x=0;x<6;x++)tile(c,x*120,y*120,120,120,k=>{
        if(x===2){el(k,21,70,17,28,'#d6e6de',-.7);el(k,99,70,17,28,'#d6e6de',.7);}
        k.save();k.translate(18,22);k.scale(.138,.138);egg(k,col,y===0);k.restore();
        if(x===1) {
          p(k,'M24,44 C30,22 48,9 68,10 Q89,10 96,37 Q103,40 102,51 L90,45 Q66,32 29,49Z',liner(k,41,16,85,48,night));
          stroke(k,'M24,46 Q63,30 94,45','#fff2cc',7);el(k,97,50,7,7,'#fff4da');
          stroke(k,'M28,83 Q61,98 96,82','#c2684d',9);stroke(k,'M81,92 L88,109','#cb7553',8);
        }else if(x===2){
          k.strokeStyle='#d6a64a';k.lineWidth=4.2;k.beginPath();k.ellipse(58,16,24,8,0,0,2*Math.PI);k.stroke();
        }else if(x===3){k.save();k.translate(29,7);k.scale(.051,.058);k.translate(-51,-13);bow(k);k.restore();}
        else if(x===4){
          p(k,'M24,52 C29,24 43,6 70,9 Q84,10 94,35 Q84,40 82,45 Q50,31 30,55Z','#9fbbb9');
          el(k,22,57,7,7,'#fcf4df');
        }else if(x===5){
          block(k,26,18,67,25,11,'#fff7d8');stroke(k,'M31,36 Q59,30 89,35','#adc09b',3);
        }
      });
    });
  });
  save(art,'wardrobe-previews.pbgra.gz',zlib.gzipSync(pbgra(thumbs),{level:9}));
}
const laughNotes = [
  [.38,.19,211,.72],[.63,.25,223,.91],[.93,.24,210,1],[1.23,.23,198,.84],[1.53,.20,183,.69],
  [2.31,.27,194,.86],[2.66,.25,209,.96],[2.99,.26,194,.90],[3.32,.24,185,.82],[3.67,.21,183,.73],[3.99,.23,174,.57],[4.31,.22,158,.32]
];
function laughPose(t) {
  const relax=t>158/24 ? 1-step(158/24,7.85,t):step(-.625,0,t);
  const pose=step(-.625,-.035,t)*(1-step(6.57,7.943,t));
  const bend=step(1.53,2.15,t)*(1-step(3.61,4.44,t));
  const yaw=-.18*pose-.12*bend;
  const settle=step(4.52,4.84,t)*(1-step(5.78,6.28,t));
  const still=step(4.93,5.15,t)*(1-step(5.63,6.08,t));
  const stance=step(4.98,5.40,t)*(1-step(5.846,6.43,t));
  let hit=0;
  for(const [start,length,,volume] of laughNotes){
    const dt=(t-start)/length;
    hit+=volume*ease(dt/.22)*(1-ease((dt-.34)/.66));
  }
  const curl=.055*pose+.154*bend+.033*hit;
  return {turn:yaw*(1-still*.43), lean:-curl+.048*stance,shift:22*pose-40*stance,
      dip:12*hit+32*bend+94*stance, smile:hit, close:Math.min(1,.43*pose+hit*.95+.24*bend-.48*settle),
      guard:stance, hand:relax, kind:t<0?'entry':t>=158/24?'exit':'act'};
}
function frogFrame(t) {
  // Multisample the original paths at 2x; clean edges on transparent desktop.
  const large = draw(576,592,c=>{
    c.scale(2,2);c.translate(162,291);
    c.scale(.204,.204);c.translate(-353,-1249);
    frog(c,laughPose(t));
  });
  return draw(288,296,c=>{c.imageSmoothingEnabled=true;c.imageSmoothingQuality='high';c.drawImage(large,0,0,288,296);});
}
const reviewFrames=[];
function actionPack() {
  const table=Buffer.alloc(207*4), chunks=[table];
  let offset=table.length;
  for(let i=0;i<207;i++){
    const t=(i<158?i:i<173?i-173:i-15)/24;
    const frame=frogFrame(t),raw=pbgra(frame);
    const compressed=zlib.deflateRawSync(raw,{level:6});
    table.writeUInt32LE(offset,i*4);offset+=compressed.length;chunks.push(compressed);
    if(review && [158,165,7,26,51,68,94,118,130,137,157,206].includes(i)) reviewFrames.push([t,frame]);
  }
  save(art,'frog-laugh-v5.frames',Buffer.concat(chunks));
}
function waveFile(name,seconds,fn) {
  const rate=44100,n=Math.round(seconds*rate), b=Buffer.alloc(44+2*n);
  b.write('RIFF');b.writeUInt32LE(b.length-8,4);b.write('WAVEfmt ',8);b.writeUInt32LE(16,16);
  b.writeUInt16LE(1,20);b.writeUInt16LE(1,22);b.writeUInt32LE(rate,24);
  b.writeUInt32LE(rate*2,28);b.writeUInt16LE(2,32);b.writeUInt16LE(16,34);b.write('data',36);b.writeUInt32LE(n*2,40);
  let seed=0x8fc51d17;
  const noise=()=>{seed^=seed<<13;seed^=seed>>>17;seed^=seed<<5;return (seed>>>0)/2147483648-1;};
  for(let i=0;i<n;i++){
    const t=i/rate, gain=Math.min(1,i/88,(n-i-1)/115), v=fn(t,noise(),i);
    b.writeInt16LE(Math.round(32767*gain*Math.max(-.96,Math.min(.96,v))),44+2*i);
  }
  save(snd,name+'.wav',b);
}
const TAU=2*Math.PI,sin=(f,t)=>Math.sin(TAU*f*t);
const decay=(t,a)=>Math.exp(-a*t);
function tick(name,hz,length,level,thud) {
  let prev=0;
  waveFile(name,length,(t,noise)=>{
    const crack=(noise-.65*prev)*decay(t,155);prev=noise;
    const tap=(sin(hz,t)*.42+sin(hz*1.69,t)*.14+sin(hz*2.37,t)*.12)*decay(t,69);
    const thunk=sin(109,t)*decay(t,89)*thud;return (crack*.36+tap+thunk)*level;
  });
}
function vibrato(f,t,drift=23) {
  return sin(f+(drift-t*drift*6)*t,t)+.24*sin(f*2.0,t)+.11*sin(f*3.91,t);
}
function note(t,start,length,f,gain,drift=23) {
  const d=t-start;if(d<=0||d>=length)return 0;
  const u=d/length,en=ease(u/.20)*(1-ease((u-.26)/.74));
  return gain*en*vibrato(f,d,drift);
}
function chuckle(t,noise,notes) {
  let v=0;
  // Soft harmonics and a touch of shaped breath, all synthesized. The voice
  // intentionally sounds like a made-up creature, not speech or an impression.
  for(const [start,length,f,gain] of notes){
    const d=t-start;if(d<-.045||d>=length)continue;
    if(d<0){v+=.048*gain*Math.sin(Math.PI*(d+.045)/.045)*noise*duck(f);continue;}
    const u=d/length,a=ease(u/.19)*(1-ease((u-.37)/.63));
    const vibrato=.70*Math.sin(d*TAU*6.4);
    const phase=TAU*(f*d*(1.06-.16*u)+.0022*vibrato);
    const vowel=.51*Math.sin(phase)+.14*Math.sin(2*phase)+.21*Math.sin(3*phase)+.10*Math.sin(4*phase)+.08*Math.sin(6*phase);
    v+=gain*(vowel*a*.38+noise*a*.027);
  }
  return v;
}
function duck(f){return 1.09-f/980;}
function sounds() {
  for(let i=0;i<8;i++)tick('k'+i,245+i*17,.058,.36+(i%3)*.017,.25);
  for(let i=0;i<4;i++)tick('up'+i,408+i*25,.047,.235,.08);
  for(const [name,f,ms,g,thud] of [
    ['mouse_down0',474,.051,.36,.13],['mouse_down1',427,.050,.34,.16],['mouse_up0',509,.045,.255,.05],
    ['space0',206,.073,.39,.35],['space1',228,.075,.38,.33],['space_up',365,.060,.25,.17],
    ['enter',237,.070,.41,.31],['enter_up',376,.051,.26,.13],['backspace',283,.058,.37,.23]
  ])tick(name,f,ms,g,thud);
  waveFile('naidan-cheer',.94,t=>note(t,.036,.405,440,.19,94)+note(t,.56,.34,659,.185,142)+note(t,.64,.23,992,.037));
  waveFile('small-frog-peace',.112,t=>note(t,.002,.106,732,.19,390));
  waveFile('small-frog-hop',.168,t=>note(t,.002,.086,457,.225,1210)+note(t,.074,.091,759,.166,-80));
  waveFile('frog-laugh-v2',4.62,(t,n)=>chuckle(t,n,laughNotes));
  waveFile('frog-shift-laugh',.68,(t,n)=>chuckle(t,n,[[.035,.17,217,.69],[.245,.16,228,.68],[.445,.21,192,.54]]));
}
function emblem(c) {
  block(c,0,0,96,96,22,liner(c,13,7,83,87,['#fbf2d8','#eadfbb','#caba86']));
  mat(c,'M48,14 C27,14 25,33 19,47 C9,76 31,82 48,82 C65,82 87,76 77,47 C71,33 69,14 48,14Z',34,32,50,gold);
  eye(c,37,35,6.1);eye(c,59,35,6.1);
  mouth(c,48,47,10,4);block(c,32,57,32,15,7,'#fcf1cb');
}
function extras(){
  // Original silhouette icon written as a 32-bit Windows DIB, avoiding source icons.
  const tile=draw(48,48,c=>{c.scale(.5,.5);emblem(c);}), w=48,h=48;
  const base=tile.getContext('2d').getImageData(0,0,w,h).data;
  const rowMask=Math.ceil(w/32)*4;
  const bmp=Buffer.alloc(40+4*w*h+h*rowMask);
  bmp.writeUInt32LE(40);bmp.writeInt32LE(w,4);bmp.writeInt32LE(2*h,8);bmp.writeUInt16LE(1,12);bmp.writeUInt16LE(32,14);bmp.writeUInt32LE(4*w*h,20);
  for(let y=0;y<h;y++)for(let x=0;x<w;x++){
    const i=(y*w+x)*4,j=40+((h-1-y)*w+x)*4;
    bmp[j]=base[i+2];bmp[j+1]=base[i+1];bmp[j+2]=base[i];bmp[j+3]=base[i+3];
    if (!base[i+3]) bmp[40+4*w*h+(h-1-y)*rowMask+(x>>3)]|=1<<(7-(x%8));
  }
  const header=Buffer.alloc(22);header.writeUInt16LE(1,2);header.writeUInt16LE(1,4);
  header[6]=w;header[7]=h;header.writeUInt16LE(1,10);header.writeUInt16LE(32,12);header.writeUInt32LE(bmp.length,14);header.writeUInt32LE(22,18);
  save(art,'naidan.ico',Buffer.concat([header,bmp]));
  // Deliberately no proprietary logotype.
  png('panel-brand',96,96,c=>emblem(c));
}
function gather(folder) {
  const items=[];
  for(const f of fs.readdirSync(folder,{withFileTypes:true})){
    const pth=path.join(folder,f.name);
    if(f.isDirectory())items.push(...gather(pth));
    else {
      const b=fs.readFileSync(pth);
      items.push({path:path.relative(root,pth).split(path.sep).join('/'),size:b.length,sha256:hash(b)});
    }
  }
  return items;
}
async function contactSheets() {
  const cards=[
    ['素材/body-standard.png','01  EGG'],['素材/frog-upper-arms.png','02  FROG / STANDING'],['角色/小奶蛙/body.png','03  LITTLE FROG'],
    ['素材/keyboard-naidan.png','04  KEYBOARD'],['素材/mouse-naidan.png','05  MOUSE'],['素材/panel-brand.png','06  ICON'],
    ['角色/小奶蛙/peace.png','07  WAVE'],['角色/小奶蛙/skip.png','08  HOP'],['素材/frog-pat-original-profile.png','09  RESTING SIDE / BASE']
  ];
  const images=await Promise.all(cards.map(([name])=>loadImage(path.join(root,...name.split('/')))));
  images[1]=draw(707,1249,c=>frog(c,{kind:'entry',hand:0}));
  images[8]=draw(628,1251,c=>{c.translate(628,0);c.scale(-628/707,1);frog(c,{turn:.27,kind:'sleep',lean:.017,close:1});});
  function card(c,x,y,w,h,label,bg,img,transform){
    block(c,x,y,w,h,13,bg);
    const s=Math.min((w-24)/img.width,(h-35)/img.height);
    c.save();c.translate(x+w*.5,y+(h-24)*.5);
    if(transform)transform(c);
    c.drawImage(img,-img.width*s*.5,-img.height*s*.5,img.width*s,img.height*s);c.restore();
    c.fillStyle=bg==='#28332d'?'#f5edce':'#52452e';c.font='13px sans-serif';c.fillText(label,x+13,y+h-11);
  }
  const sheet=draw(1160,876,c=>{
    c.fillStyle='#f7efdd';c.fillRect(0,0,1160,876);
    c.fillStyle='#3d382a';c.font='bold 31px sans-serif';c.fillText('Naiwa-Naidan | Original preview art',20,41);
    c.fillStyle='#67604c';c.font='18px sans-serif';c.fillText('Transparent runtime assets • new drawing, new cues • no private art referenced',20,75);
    for(let i=0;i<9;i++){
      card(c,22+(i%3)*377,97+Math.floor(i/3)*253,361,238,cards[i][1],i%2?'#28332d':'#fff9e9',images[i],i===3||i===4?k=>k.scale(-1,i===4?-1:1):null);
    }
  });
  save(review,'角色及配件.png',sheet.toBuffer('image/png'));
  const frames=draw(1160,812,c=>{
    c.fillStyle='#f7efdd';c.fillRect(0,0,1160,812);c.fillStyle='#3d382a';c.font='bold 30px sans-serif';
    c.fillText('Laugh timeline | pose and transparency check',20,41);
    reviewFrames.sort((a,b)=>a[0]-b[0]).forEach(([t,img],i)=>card(c,21+(i%4)*287,67+Math.floor(i/4)*244,269,229,t.toFixed(2)+' s',i%2?'#28332d':'#fff9e9',img));
  });
  save(review,'笑和马步关键帧.png',frames.toBuffer('image/png'));
}
async function main() {
  actors();peripherals();garments();actionPack();sounds();extras();
  const files=gather(root).sort((a,b)=>a.path<b.path?-1:a.path>b.path?1:0);
  save(root,'ART_RELEASE.json',JSON.stringify({schema:1,pack:'naiwa-original-preview-1',files},null,2)+'\n');
  if(review) await contactSheets();
  console.log('Created '+files.length+' runtime assets, SHA-256 '+hash(fs.readFileSync(path.join(root,'ART_RELEASE.json'))));
}
main().catch(error=>{console.error(error);process.exitCode=1;});

