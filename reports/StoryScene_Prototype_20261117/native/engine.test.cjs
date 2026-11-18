const test=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const enginePath=path.join(__dirname,'engine.js');
test('320x180 renderer and story engine exist',()=>assert.ok(fs.existsSync(enginePath),'Native pixel renderer is missing'));
if(fs.existsSync(enginePath)){
 const E=require('./engine.js');
 test('skip ends only the current intro, interstitial, boss or ending group',()=>{
  const s=E.createState();E.skipGroup(s);assert.equal(s.scene,6);assert.equal(s.line,0);
  E.skipGroup(s);assert.equal(s.scene,7);E.skipGroup(s);assert.equal(s.scene,8);
  E.skipGroup(s);assert.equal(s.scene,9);E.choose(s,11);E.skipGroup(s);assert.equal(s.scene,E.SCENES.length-1);assert.equal(s.ended,true);
 });
 test('one fixed 320x180 frame, physical integer pixel scale including 125% display',()=>{
  assert.equal(E.W,320);assert.equal(E.H,180);
  for(const dpr of [1,1.25,1.5,2]){
   const r=E.fitViewport(1021,633,dpr);
   assert.ok(Number.isInteger(r.scale));assert.equal(r.width*dpr,320*r.scale);assert.equal(r.height*dpr,180*r.scale);
  }
 });
 test('centering on odd-width viewports preserves the physical pixel origin',()=>{
  for(const dpr of [1,1.25,1.5,2]){const box={left:15.5,top:92.25,width:1231},frame=E.fitViewport(1231,471,dpr),p=E.alignViewport(box,frame,dpr);assert.ok(Math.abs((box.left+p.left)*dpr-Math.round((box.left+p.left)*dpr))<1e-8);assert.ok(Math.abs((box.top+p.top)*dpr-Math.round((box.top+p.top)*dpr))<1e-8);}
 });
 test('Enter/click completes text before advancing; final scene holds; repeat is ignored',()=>{
  const s=E.createState();
  E.advance(s);assert.equal(s.line,0);assert.equal(s.reveal,E.SCENES[0].lines[0][1].length);
  E.advance(s);assert.equal(s.line,1);assert.equal(s.reveal,0);
  const before=JSON.stringify(s);E.input(s,{type:'keydown',code:'Enter',repeat:true});assert.equal(JSON.stringify(s),before);
  for(let i=0;i<2*E.SCENES.reduce((n,c)=>n+c.lines.length,0)+2;i++)E.advance(s);
  assert.equal(s.scene,E.SCENES.length-1);assert.equal(s.ended,true);
  E.choose(s,1);assert.equal(s.ended,false);assert.equal(s.time,0);
 });
 test('pause freezes camera, particles and typewriter; large frame gaps do not jump the scene',()=>{
  const s=E.createState();s.paused=true;E.step(s,1);assert.equal(s.time,0);assert.equal(s.reveal,0);
  s.paused=false;E.step(s,10);assert.ok(s.time<=.1);assert.ok(s.reveal<=3);
 });
 test('camera and layer offsets use integer dots for every shot',()=>{
  for(let scene=0;scene<E.SCENES.length;scene++)for(let n=0;n<150;n++){
   const p=E.camera(scene,n/17);
   for(const a of Object.values(p))assert.ok(Number.isInteger(a));
  }
 });
 test('revised five-cut ending reveals trapped owners, liberation, altar and home',()=>{
  assert.deepEqual(E.SCENES.map(c=>c.id),['lost_path','same_tree','passing_nights','last_sleep','awakening','refusal','possession','collapse','warden','inspector','hunter','hunter_defeated','borrowed_voices','souls_released','found_body','return_body']);
  assert.equal(E.SCENES.filter(c=>c.chapter==='도입').length,6);assert.equal(E.SCENES.filter(c=>c.chapter==='진행').length,5);assert.equal(E.SCENES.filter(c=>c.chapter==='엔딩').length,5);
  assert.equal(new Set(E.SCENES.map(c=>c.sourceId)).size,16);
  const ending=E.SCENES.slice(11).flatMap(c=>c.lines.map(l=>l[1])).join(' ');
  for(const word of ['갇혀','함께','고마워','제물대','심장','집으로'])assert.ok(ending.includes(word),word);
  assert.equal(E.SCENES.find(c=>c.id==='found_body').background,'midAltar');
 });
 test('first eleven cuts retain their exact metadata and dialogue',()=>{
  const old=JSON.parse(fs.readFileSync(path.join(__dirname,'../Legacy_Ending_v1/StoryScenes.json'),'utf8'));
  assert.deepEqual(E.SCENES.slice(0,11),old.scenes.slice(0,11));
 });
 test('the old fourth cut no longer ends the story; forward input reaches every cut exactly once',()=>{
  const s=E.createState(),visited=[E.SCENES[0].id];
  for(let i=0;i<200&&!s.ended;i++){const before=s.scene;E.advance(s);if(s.scene!==before)visited.push(E.SCENES[s.scene].id);}
  assert.equal(visited.length,16);assert.deepEqual(visited,E.SCENES.map(c=>c.id));assert.equal(s.ended,true);assert.equal(E.SCENES[s.scene].id,'return_body');
  const last={...s};E.advance(s);assert.deepEqual(s,last);
 });
 test('return sequence keeps full-size soul, uses dot dissolve and holds the revived boy',()=>{
  assert.equal(typeof E.returnPose,'function');
  const before=E.returnPose(0),merging=E.returnPose(3.8),after=E.returnPose(9);
  assert.equal(before.body,'boy');assert.equal(before.coverage,16);assert.equal(after.body,'boyStanding');assert.equal(after.coverage,0);assert.ok(merging.coverage<16);
  for(const t of [0,.3,1.4,3.8,5,8,12])for(const [key,value]of Object.entries(E.returnPose(t)))if(typeof value==='number')assert.ok(Number.isInteger(value),key);
 });
 test('collapse shake lasts exactly .3 seconds, max2 dots and never affects dialogue',()=>{
  assert.deepEqual(E.shake(2.69),[0,0]);assert.deepEqual(E.shake(3),[0,0]);
  let active=0;for(let n=270;n<300;n++){const [x,y]=E.shake(n/100);assert.ok(Math.abs(x)<=2&&Math.abs(y)<=2);if(x||y)active++;}
  assert.ok(active>20);assert.deepEqual(E.shake(30),[0,0]);
 });
 test('native raster clipping and indexed output cannot produce antialias or intermediate alpha',()=>{
  const r=new E.Raster();r.clear(2);r.rect(-2,-2,4,4,4);r.line(0,5,7,8,8);r.ellipse(15,15,8,3,3);
  const rgba=r.rgba();assert.equal(rgba.length,320*180*4);
  for(let i=3;i<rgba.length;i+=4)assert.equal(rgba[i],255);
  assert.ok(r.pixels.every(p=>p<E.PALETTE.length));
 });
 if(fs.existsSync(path.join(__dirname,'Assets.json')))test('soul frame contains one connected soul rather than a cropped group of sprites',()=>{
  const f=JSON.parse(fs.readFileSync(path.join(__dirname,'Assets.json'),'utf8')).assets.soul[0];
  const pixels=Buffer.from(f.data,'base64'),seen=new Set(),components=[];
  for(let p=0;p<pixels.length;p++)if(pixels[p]!==255&&!seen.has(p)){
   const stack=[p];seen.add(p);let size=0;
   while(stack.length){const q=stack.pop();size++;const x=q%f.w,y=Math.floor(q/f.w);for(const [dx,dy]of [[-1,0],[1,0],[0,-1],[0,1]]){const xx=x+dx,yy=y+dy,n=yy*f.w+xx;if(xx>=0&&yy>=0&&xx<f.w&&yy<f.h&&pixels[n]!==255&&!seen.has(n)){seen.add(n);stack.push(n);}}}
   components.push(size);
  }
  assert.ok(Math.max(...components)/seen.size>.75,'one complete soul must occupy most nontransparent pixels');
 });
}
