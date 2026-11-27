'use strict';
const fs=require('node:fs'),path=require('node:path'),zlib=require('node:zlib');
const sharp=require('C:/Users/user/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const E=require('./engine.js'),HERE=__dirname,OUT=path.dirname(HERE),ROOT=path.dirname(path.dirname(OUT));
const NATIVE=path.join(OUT,'assets_320');fs.mkdirSync(NATIVE,{recursive:true});
const index={},audit=[];
const source=JSON.parse(fs.readFileSync(path.join(HERE,'ArtSources.json'),'utf8'));
function nearest(r,g,b){return E.nearest(r,g,b);}
async function indexed(buffer,w,h,{actor=false}={}){
 const raw=await sharp(buffer).resize(w,h,{fit:'fill',kernel:'nearest'}).ensureAlpha().raw().toBuffer();
 const pixels=Buffer.alloc(w*h);for(let i=0;i<w*h;i++){let[r,g,b,a]=raw.subarray(i*4,i*4+4);if(a<128){pixels[i]=255;continue;}
  if(actor){const l=(r+g+b)/3;if(l<80){r=r*.45+9;g=g*.5+15;b=b*.62+27;}else{r*=.73;g*=.82;b=Math.min(255,b*.86+12);}}
  pixels[i]=nearest(r,g,b);
 }
 return{w,h,pixels};
}
async function save(key,frames){
 index[key]=frames.map(f=>({w:f.w,h:f.h,data:Buffer.from(f.pixels).toString('base64')}));
 for(let n=0;n<frames.length;n++){
  const f=frames[n],rgba=Buffer.alloc(f.w*f.h*4);for(let i=0;i<f.pixels.length;i++){const c=f.pixels[i];if(c===255)continue;rgba[i*4]=E.RGB[c][0];rgba[i*4+1]=E.RGB[c][1];rgba[i*4+2]=E.RGB[c][2];rgba[i*4+3]=255;}
  await sharp(rgba,{raw:{width:f.w,height:f.h,channels:4}}).png().toFile(path.join(NATIVE,`${key}_${n}.png`));
 }
 audit.push({key,frames:frames.length,width:frames[0].w,height:frames[0].h,alpha:[0,255],palette:'shared64',runtimeScale:1});
}
async function cropSprite(file,rects,targetHeight,{padding=1}={}){
 const cropped=[];let minX=Infinity,minY=Infinity,maxX=-1,maxY=-1;
 for(const rect of rects){
  const raw=await sharp(file).extract({left:rect[0],top:rect[1],width:rect[2],height:rect[3]}).ensureAlpha().raw().toBuffer();
  for(let y=0;y<rect[3];y++)for(let x=0;x<rect[2];x++)if(raw[(y*rect[2]+x)*4+3]>=128){minX=Math.min(minX,x);maxX=Math.max(maxX,x);minY=Math.min(minY,y);maxY=Math.max(maxY,y);}
  cropped.push({raw,rect});
 }
 const sw=maxX-minX+1,sh=maxY-minY+1,tw=Math.max(1,Math.round(sw*targetHeight/sh));
 const frames=[];
 for(const {raw,rect} of cropped){const png=await sharp(raw,{raw:{width:rect[2],height:rect[3],channels:4}}).extract({left:minX,top:minY,width:sw,height:sh}).png().toBuffer();frames.push(await indexed(png,tw,targetHeight,{actor:true}));}
 return frames;
}
async function main(){
 const originals=path.join(HERE,'source_art');fs.mkdirSync(originals,{recursive:true});
 for(let i=1;i<=4;i++){const saved=path.join(originals,`cut${i}.png`);if(!fs.existsSync(saved))fs.copyFileSync(source['mid'+i],saved);const f=await indexed(fs.readFileSync(saved),332,196);await save('mid'+i,[f]);}
 const extra=JSON.parse(fs.readFileSync(path.join(HERE,'CompleteArtSources.json'),'utf8'));
 for(const [key,origin]of Object.entries(extra)){const saved=path.join(originals,key+'.png');if(!fs.existsSync(saved))fs.copyFileSync(origin,saved);await save(key,[await indexed(fs.readFileSync(saved),332,196)]);}
 for(const key of ['midCaptives','midRelease','midAltar'])await save(key,[await indexed(fs.readFileSync(path.join(originals,key+'.png')),332,196)]);
 const game=path.join(ROOT,'Assets/_Project/Art/Characters/Generated');
 await save('knight',await cropSprite(path.join(game,'Walk8Direction_v1/knight_idle_8dir.png'),[[0,0,128,128],[128,0,128,128]],52));
 await save('knightSmall',await cropSprite(path.join(game,'Walk8Direction_v1/knight_idle_8dir.png'),[[0,0,128,128],[128,0,128,128]],32));
 for(const [key,height] of [['mage',34],['golem',40],['assassin',32]]){const file=path.join(game,`Walk8Direction_v1/${key}_idle_8dir.png`),m=await sharp(file).metadata();await save(key+'Small',await cropSprite(file,[[0,0,m.width/4,m.height/8]],height));}
 const soul=path.join(game,'Walk8Direction_v1/soul_idle_8dir.png'),sm=await sharp(soul).metadata(),sw=sm.width/4,sh=sm.height/8;
 await save('soul',await cropSprite(soul,[[0,0,sw,sh],[sw,0,sw,sh]],23));
 await save('soulClose',await cropSprite(soul,[[0,0,sw,sh],[sw,0,sw,sh]],32));
 const warden=path.join(game,'BossLocomotion_v7/Sheets/warden_idle_8dir.png');
 const wm=await sharp(warden).metadata();
 await save('warden',await cropSprite(warden,[[0,0,wm.width/2,wm.height/8],[wm.width/2,0,wm.width/2,wm.height/8]],84));
 for(const [key,height]of [['inspector',76],['hunter',92]]){const file=path.join(game,`BossLocomotion_v7/Sheets/${key}_idle_8dir.png`),m=await sharp(file).metadata();await save(key,await cropSprite(file,[[0,0,m.width/2,m.height/8],[m.width/2,0,m.width/2,m.height/8]],height));}
 const legacy=path.join(ROOT,'Assets/_Project/Art/UI/StoryMotion_v4/StoryScenes.json');
 if(!fs.existsSync(legacy)){
  // The old atlases were retired; the checked-in native pack retains these crops.
  const cached=JSON.parse(fs.readFileSync(path.join(HERE,'Assets.json'),'utf8'));
  for(const key of ['boy','boyStanding','boySmall','armor','hunterDefeated']){
   const frames=cached.assets[key];if(!frames)throw new Error('Missing native fallback: '+key);
   await save(key,frames.map(f=>({w:f.w,h:f.h,pixels:Buffer.from(f.data,'base64')})));
  }
 }else{
 const old=JSON.parse(fs.readFileSync(path.join(ROOT,'Assets/_Project/Art/UI/StoryMotion_v4/StoryScenes.json'),'utf8'));
 const boy=path.join(OUT,'assets/boy.png'),armor=path.join(OUT,'assets/knight.png');
 await save('boy',await cropSprite(boy,[old.atlases.boy.frames[4].rect],37));
 await save('boyStanding',await cropSprite(boy,old.atlases.boy.frames.slice(0,2).map(f=>f.rect),43));
 await save('boySmall',await cropSprite(boy,old.atlases.boy.frames.slice(0,2).map(f=>f.rect),31));
 await save('armor',await cropSprite(armor,[old.atlases.knight.frames[4].rect],28));
 await save('hunterDefeated',await cropSprite(path.join(ROOT,'Assets/_Project/Art/UI/StoryMotion_v4/Sheets/hunter.png'),[old.atlases.hunter.frames[4].rect],58));
 }
 index.font=JSON.parse(fs.readFileSync(path.join(HERE,'font.json'),'utf8'));
 const payload=JSON.stringify({palette:E.PALETTE,assets:index});
 fs.writeFileSync(path.join(HERE,'Assets.json'),payload);
 fs.writeFileSync(path.join(OUT,'AssetAudit_320.json'),JSON.stringify(audit,null,2));
 const engine=fs.readFileSync(path.join(HERE,'engine.js'),'utf8'),player=fs.readFileSync(path.join(HERE,'player.js'),'utf8');
 let html=fs.readFileSync(path.join(HERE,'preview.html'),'utf8').replace('__ENGINE__',engine).replace('__PLAYER__',player).replace('__ASSETS__',payload);
 html=html.replace('__SCENE_BUTTONS__',E.SCENES.map((c,i)=>`<button data-scene="${i}" title="${c.chapter}">${String(i+1).padStart(2,'0')} ${c.title}</button>`).join(''));
 const target=path.join(OUT,'StoryPreview.html');
 const backup=path.join(OUT,'Legacy_640');fs.mkdirSync(backup,{recursive:true});
 if(fs.existsSync(target)&&!fs.existsSync(path.join(backup,'StoryPreview.html')))fs.copyFileSync(target,path.join(backup,'StoryPreview.html'));
 fs.writeFileSync(target,html);
 const packed=zlib.gzipSync(Buffer.from(payload));
 console.log(JSON.stringify({assets:audit.length,sourceBytes:payload.length,gzipBytes:packed.length,canvas:[E.W,E.H],target}));
}
main().catch(e=>{console.error(e);process.exitCode=1;});
