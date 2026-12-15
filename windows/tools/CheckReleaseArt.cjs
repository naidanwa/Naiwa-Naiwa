// SPDX-License-Identifier: MIT
'use strict';
const {createCanvas,loadImage}=require('@napi-rs/canvas');
const fs=require('node:fs'),path=require('node:path'),zlib=require('node:zlib'),crypto=require('node:crypto'),check=require('node:assert/strict');
const root=path.resolve(process.argv[2]),art='素材/',small='角色/小奶蛙/',snd=art+'键鼠音效/';
const items=new Set();
const pngs={
 'body-standard':[611,680],'hand-standard-four':[345,440],'frog-hand':[205,300],'frog-upper-arms':[707,1249],
 'frog-pat-original-profile':[628,1251],'frog-pat-profile-turn':[16*224,330],
 'frog-pat-leg-turn':[6*224,6*119],'frog-sleep-turn':[8*224,6*330],
 'keyboard-naidan':[920,391],'mouse-naidan':[215,280],'panel-brand':[96,96],
 'christmas-outfit-reference':[1254,1254],'nightcap-outfit-reference':[1254,1254],'bow-outfit-reference':[1254,1254],
 'onsen-outfit-reference':[600,254],'angel-wing-left':[348,345],'angel-wing-right':[348,345],'angel-halo':[468,178]
};
const mini={'body':[418,538],peace:[413,537],skip:[504,540],'grab-turn':[4*432,3*404]};
const asset=(p)=>fs.readFileSync(path.join(root,...p.split('/')));
const sha=b=>crypto.createHash('sha256').update(b).digest('hex');
function opaque(img,x,y,w,h) {
 const canvas=createCanvas(w,h),c=canvas.getContext('2d');
 c.drawImage(img,x,y,w,h,0,0,w,h);
 const d=c.getImageData(0,0,w,h).data;
 let hard=0;for(let i=3;i<d.length;i+=4) if(d[i]>179)hard++;
 return hard;
}
async function images(list,directory) {
 for(const [name,[w,h]] of Object.entries(list)){
  const key=directory+name+'.png',bytes=asset(key);items.add(key);
  check.equal(bytes.subarray(1,4).toString(),'PNG',key);check.equal(bytes.readUInt32BE(16),w,key);
  check.equal(bytes.readUInt32BE(20),h,key);
  const img=await loadImage(bytes);check(opaque(img,0,0,w,h)>w*h*.12,key);
  const spec={'frog-pat-profile-turn':[224,330,16],'frog-pat-leg-turn':[224,119,33],'frog-sleep-turn':[224,330,41],'grab-turn':[432,404,12]}[name];
  if(spec){
   const [u,v,count]=spec,ncol=w/u;
   for(let i=0;i<count;i++)check(opaque(img,i%ncol*u,Math.floor(i/ncol)*v,u,v)>u*v*.08,key+':'+i);
  }
 }
}
function synth() {
 const cues=[
  ...Array.from({length:8},(_,i)=>['k'+i,4096]), ...Array.from({length:4},(_,i)=>['up'+i,4096]),
  ...'mouse_down0 mouse_down1 mouse_up0 space0 space1 space_up enter enter_up backspace'.split(' ').map(n=>[n,4096]),
  ['naidan-cheer',44100],['small-frog-peace',8192],['small-frog-hop',8192],['frog-laugh-v2',441000],['frog-shift-laugh',44100]
 ];
 for(const [name,limit] of cues){
  const key=snd+name+'.wav',b=asset(key);items.add(key);
  check.equal(b.subarray(0,4).toString(),'RIFF',key);check.equal(b.subarray(8,12).toString(),'WAVE',key);
  check.equal(b.subarray(36,40).toString(),'data',key);check.equal(b.readUInt16LE(20),1,key);
  check.equal(b.readUInt16LE(22),1,key);check.equal(b.readUInt16LE(34),16,key);check.equal(b.readUInt32LE(24),44100,key);
  const n=b.readUInt32LE(40);check.equal(b.length,n+44,key);check(n>1400&&n<=2*limit,key);
  let peak=0;
  for(let i=44;i<b.length;i+=2) peak=Math.max(peak,Math.abs(b.readInt16LE(i)));
  check(peak>300&&peak<24500,key);check.equal(b.readInt16LE(44),0,key);check.equal(b.readInt16LE(b.length-2),0,key);
 }
}
function wardrobe() {
 const key=art+'wardrobe-previews.pbgra.gz';items.add(key);
 const atlas=zlib.gunzipSync(asset(key));
 check.equal(atlas.length,720*600*4,key);
 for(let i=0;i<30;i++){
   const x=i%6*120,y=Math.floor(i/6)*120;
   let ink=0;
   for(let r=0;r<120;r++)for(let j=0;j<120;j++)if(atlas[((y+r)*720+x+j)*4+3]>179)ink++;
   check(ink>3200,key+':'+i);
 }
}
function motion() {
 const key=art+'frog-laugh-v5.frames';items.add(key);
 const frames=asset(key),N=207,w=288,h=296;
 const read=(i)=>frames.readUInt32LE(i*4);check.equal(read(0),N*4);
 const previous=[];let maxJump=0,empty=0;
 // Playback: 15 entry, 158 main, 34 exit. Each packet is individually decodable.
 for(const i of [...Array.from({length:15},(_,j)=>j+158),...Array.from({length:158},(_,j)=>j),...Array.from({length:34},(_,j)=>j+173)]){
  const next=i===N-1?frames.length:read(i+1),start=read(i);
  check(next>start&&next<=frames.length,'frame offset '+i);
  const packet=zlib.inflateRawSync(frames.subarray(start,next));
  check.equal(packet.length,w*h*4,i);
  const mask=[];let count=0;
  for(let y=0;y<h;y++)for(let x=0;x<w;x++){
   const j=y*w+x,k=j*4+3,a=packet[k];
   check(Math.max(packet[k-3],packet[k-2],packet[k-1])<=a,i);
   mask.push(a>127);
   if(a>127){
    count++;
    check(x>0&&x<w-1&&y>0&&y<h-1,'opaque motion cut by canvas: '+i);
   }
  }
  if(!count)empty++;
  check(count>w*h*.15&&count<w*h*.65,'mask size '+i);
  if(previous.length){
   let change=0,total=0;
   for(let j=0;j<mask.length;j++){
    if(mask[j]!==previous[j])change++;
    if(mask[j]||previous[j])total++;
    previous[j]=mask[j];
   }
   maxJump=Math.max(maxJump,change/total);
  }else previous.push(...mask);
 }
 check.equal(empty,0);check(maxJump<.25,'motion contour jumps: '+maxJump.toFixed(4));
 console.log('207 action frames, maximum adjacent silhouette change = '+(maxJump*100).toFixed(2)+'%');
}
function other() {
 for(const p of [art+'eyes-standard.txt',art+'eyes-frog-upper-arms.txt',small+'eyes.txt']){
  items.add(p);
  const lines=asset(p).toString().trim().split('\n');
  check.equal(lines.length,2,p);
  for(const line of lines){
   const xy=line.split(' ').map(Number);
   check(xy.length===3&&xy[0]>0&&xy[0]<1&&xy[1]>0&&xy[1]<1&&xy[2]>0&&xy[2]<.2,p);
  }
 }
 const key=art+'naidan.ico',ico=asset(key);items.add(key);
 check.equal(ico.readUInt16LE(2),1);check.equal(ico.readUInt16LE(4),1);check.equal(ico.readUInt16LE(12),32);
 check.equal(ico.readUInt32LE(14)+ico.readUInt32LE(18),ico.length);
}
function tree(dir,files){
 for(const item of fs.readdirSync(dir,{withFileTypes:true})){
  const p=path.join(dir,item.name);
  if(item.isDirectory())tree(p,files);
  else{
   check(item.isFile(),'no symbolic links or devices');
   files.add(path.relative(root,p).split(path.sep).join('/'));
  }
 }
}
async function main(){
 await images(pngs,art);await images(mini,small);synth();wardrobe();motion();other();
 const entries=asset('ART_RELEASE.json'),record=JSON.parse(entries);
 check.equal(record.schema,1);check.equal(record.pack,'naiwa-original-preview-1');
 const found=new Set(),actual=new Set();tree(root,actual);actual.delete('ART_RELEASE.json');
 for(const r of record.files){
  check(!found.has(r.path),'duplicate '+r.path);check(items.has(r.path),'unknown '+r.path);
  const bytes=asset(r.path);check.equal(r.size,bytes.length,r.path);check.equal(r.sha256,sha(bytes),r.path);found.add(r.path);
 }
 check.deepEqual(found,items);check.deepEqual(actual,items);check.equal(found.size,54);
 console.log('PASS: 54 exact runtime assets; 22 images (102 animation tiles), 26 PCM sounds, 30 wardrobe tiles and a 32-bit icon.');
 console.log('SHA-256 ART_RELEASE.json '+sha(entries));
}
main().catch(error=>{console.error(error);process.exitCode=1;});

