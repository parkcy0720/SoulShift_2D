'use strict';
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict'),crypto=require('node:crypto');
const sharp=require('C:/Users/user/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const E=require('./engine.js'),OUT=path.dirname(__dirname),DEST=path.join(OUT,'Preview_StoryEnding_Revised_320');fs.mkdirSync(DEST,{recursive:true});
const pack=JSON.parse(fs.readFileSync(path.join(__dirname,'Assets.json'),'utf8')),assets={};
for(const [key,frames] of Object.entries(pack.assets))if(key==='font'){assets.font={};for(const[ch,g]of Object.entries(frames))assets.font[ch]={...g,pixels:Uint8Array.from(g.bits,b=>Number(b))};}else assets[key]=frames.map(f=>({w:f.w,h:f.h,pixels:Buffer.from(f.data,'base64')}));
function word(n){const b=Buffer.alloc(2);b.writeUInt16LE(n);return b;}
function literalLzw(pixels){const codes=[];for(let i=0;i<pixels.length;i+=30){codes.push(64);for(let j=i;j<Math.min(i+30,pixels.length);j++)codes.push(pixels[j]);}codes.push(65);const bytes=[];let bits=0,count=0;for(const code of codes){bits|=code<<count;count+=7;while(count>=8){bytes.push(bits&255);bits>>>=8;count-=8;}}if(count)bytes.push(bits&255);const blocks=[Buffer.from([6])];for(let i=0;i<bytes.length;i+=255){const part=bytes.slice(i,i+255);blocks.push(Buffer.from([part.length,...part]));}blocks.push(Buffer.from([0]));return Buffer.concat(blocks);}
function gif(frames,delay){const parts=[Buffer.from('GIF89a'),word(E.W),word(E.H),Buffer.from([0xd5,0,0]),Buffer.from(E.RGB.flat()),Buffer.from([0x21,0xff,11]),Buffer.from('NETSCAPE2.0'),Buffer.from([3,1,0,0,0])];for(const pixels of frames){parts.push(Buffer.from([0x21,0xf9,4,4]),word(delay),Buffer.from([0,0]),Buffer.from([0x2c]),word(0),word(0),word(E.W),word(E.H),Buffer.from([0]),literalLzw(pixels));}parts.push(Buffer.from([0x3b]));return Buffer.concat(parts);}
async function main(){
 const report={canvas:[E.W,E.H],paletteSize:64,cuts:[],assets:[],noRuntimeSpriteScale:true};
 for(const[key,frames]of Object.entries(assets)){if(key==='font')continue;for(const f of frames){assert.equal(f.pixels.length,f.w*f.h);assert.ok(f.pixels.every(c=>c===255||c<64));}report.assets.push({key,width:frames[0].w,height:frames[0].h,frames:frames.length,paletteOnly:true});}
 const pictures=[];
 for(let i=0;i<E.SCENES.length;i++){
  const cut=E.SCENES[i];assert.ok(assets[cut.background],cut.id+': missing background');for(const key of cut.requiredAssets)assert.ok(assets[key],cut.id+': missing '+key);
  for(const[,line]of cut.lines)for(const ch of Array.from(line))assert.ok(assets.font[ch],cut.id+': missing glyph '+ch);
  const state=E.createState();E.choose(state,i);state.time=cut.previewTime;state.line=cut.previewLine;state.reveal=999;
  const raster=E.render(new E.Raster(),assets,state),rgba=Buffer.from(raster.rgba());
  const name=String(i+1).padStart(2,'0')+'_'+E.SCENES[i].id;
  if(i<11){const original=await sharp(path.join(OUT,'Preview_StoryComplete_320',name+'_320.png')).ensureAlpha().raw().toBuffer();assert.deepEqual(rgba,original,'Front cut changed: '+cut.id);}
  await sharp(rgba,{raw:{width:320,height:180,channels:4}}).png().toFile(path.join(DEST,name+'_320.png'));
  await sharp(rgba,{raw:{width:320,height:180,channels:4}}).resize(1280,720,{kernel:'nearest'}).png().toFile(path.join(DEST,name+'_4x.png'));
  pictures.push({chapter:cut.chapter,rgba});
  const frames=[],duration=cut.duration;
  for(let n=0;n<duration*8;n++){state.time=n/8;frames.push(Uint8Array.from(E.render(new E.Raster(),assets,state).pixels));}
  const gifPath=path.join(DEST,name+'_motion.gif'),gifData=gif(frames,12);
  if(!fs.existsSync(gifPath)||!fs.readFileSync(gifPath).equals(gifData)){fs.writeFileSync(gifPath+'.tmp',gifData);fs.renameSync(gifPath+'.tmp',gifPath);}
  const hashes=new Set(frames.map(f=>crypto.createHash('sha256').update(f).digest('hex')));assert.ok(hashes.size>1);
  report.cuts.push({scene:cut.id,chapter:cut.chapter,sourceId:cut.sourceId,previewTime:cut.previewTime,frames:frames.length,uniqueFrames:hashes.size,background:'assets_320/'+cut.background+'_0.png',nativeSpriteScale:1,alpha:255,requiredAssetsPresent:true,allGlyphsPresent:true});
 }
 async function sheet(entries,name){const width=960,height=Math.ceil(entries.length/3)*180,grid=Buffer.alloc(width*height*4);for(let i=3;i<grid.length;i+=4)grid[i]=255;entries.forEach(({rgba},i)=>{const gx=i%3*320,gy=Math.floor(i/3)*180;for(let y=0;y<180;y++)rgba.copy(grid,((gy+y)*width+gx)*4,y*320*4,(y+1)*320*4);});await sharp(grid,{raw:{width,height,channels:4}}).resize(width*2,height*2,{kernel:'nearest'}).png().toFile(path.join(DEST,name));}
 await sheet(pictures,'All_16_Cuts.png');for(const[chapter,name]of [['도입','Intro_6_Cuts.png'],['진행','Boss_and_Progress_5_Cuts.png'],['엔딩','Ending_5_Cuts.png']])await sheet(pictures.filter(p=>p.chapter===chapter),name);
 const hashes=Object.keys(assets).filter(k=>k.startsWith('mid')).map(k=>crypto.createHash('sha256').update(assets[k][0].pixels).digest('hex'));assert.equal(new Set(hashes).size,15);report.uniqueBackgrounds=15;
 report.endingContinuity='last keeper killed; forest falls silent; slain victims emerge among trees; player flees into opening forest fork; pursuit unresolved without contact';report.firstElevenPixelsUnchanged=true;
 fs.writeFileSync(path.join(OUT,'RenderVerification_320.json'),JSON.stringify(report,null,2));console.log(JSON.stringify({cuts:E.SCENES.length,uniqueBackgrounds:15,assets:report.assets.length,firstElevenPixelsUnchanged:true,rendered:'native 320x180; palette indices only',gifFrames:report.cuts.map(c=>c.frames)}));
}
main().catch(e=>{console.error(e);process.exitCode=1;});
