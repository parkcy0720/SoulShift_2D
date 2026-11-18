(function(){
'use strict';
const E=window.PixelStory,$=id=>document.getElementById(id),canvas=$('story'),context=canvas.getContext('2d',{alpha:false}),raster=new E.Raster(),state=E.createState(),assets={};
const decode=s=>Uint8Array.from(atob(s),c=>c.charCodeAt(0));
for(const [key,frames] of Object.entries(PACK.assets)){
 if(key==='font'){assets.font={};for(const [ch,g] of Object.entries(frames))assets.font[ch]={...g,pixels:Uint8Array.from(g.bits,b=>Number(b))};}
 else assets[key]=frames.map(f=>({w:f.w,h:f.h,pixels:decode(f.data)}));
}
context.imageSmoothingEnabled=false;
const frame=new ImageData(raster.output,E.W,E.H);let last=0,lastPaint=-1,lastSummary='',hiddenPause=false;
function fit(){const dpr=window.devicePixelRatio||1,box=$('viewport').getBoundingClientRect(),scale=E.fitViewport(Math.max(1,box.width),Math.max(180,window.innerHeight-310),dpr),offset=E.alignViewport(box,scale,dpr);canvas.style.width=scale.width+'px';canvas.style.height=scale.height+'px';canvas.style.position='relative';canvas.style.left=offset.left+'px';canvas.style.top=offset.top+'px';$('viewport').style.minHeight=scale.height+'px';canvas.dataset.physicalScale=String(scale.scale);canvas.dataset.devicePixelRatio=String(dpr);}
function summary(){const s=E.SCENES[state.scene],l=s.lines[state.line],full=state.reveal>=Array.from(l[1]).length,key=[state.scene,state.line,full,state.paused,state.ended].join('/');if(key===lastSummary)return;lastSummary=key;canvas.dataset.scene=s.id;canvas.dataset.line=String(state.line+1);canvas.dataset.textComplete=String(full);canvas.dataset.paused=String(state.paused);canvas.dataset.ended=String(state.ended);$('readout').textContent=s.chapter+' · '+String(state.scene+1).padStart(2,'0')+' / '+E.SCENES.length+' · '+s.title+' · '+(state.line+1)+' / '+s.lines.length+(state.ended?' · 끝':'');$('seek').max=String(s.duration);$('accessible').textContent=l[0]+': '+l[1];$('pause').textContent=state.paused?'재생':'일시정지';document.querySelectorAll('[data-scene]').forEach(b=>{if(b.tagName==='BUTTON')b.setAttribute('aria-pressed',String(Number(b.dataset.scene)===state.scene));});}
function paint(){E.render(raster,assets,state);raster.rgba();context.putImageData(frame,0,0);summary();}
function advance(event){E.input(state,event);paint();}
canvas.addEventListener('click',()=>{canvas.focus({preventScroll:true});advance({type:'click'});});
document.addEventListener('keydown',e=>{if(e.code==='Enter'||e.code==='Space'&&e.target===canvas){e.preventDefault();advance({type:'keydown',code:e.code,repeat:e.repeat});}});
document.querySelectorAll('button[data-scene]').forEach(b=>b.onclick=()=>{E.choose(state,Number(b.dataset.scene));paint();canvas.focus({preventScroll:true});});
$('pause').onclick=()=>{state.paused=!state.paused;paint();};
$('replay').onclick=()=>{E.choose(state,state.scene);paint();canvas.focus({preventScroll:true});};
$('skip').onclick=()=>{E.skipGroup(state);paint();canvas.focus({preventScroll:true});};
$('seek').oninput=e=>{state.time=Number(e.target.value);state.paused=true;state.reveal=999;paint();};
$('export').onclick=()=>{const a=document.createElement('a');a.download='SoulShift_'+E.SCENES[state.scene].id+'_320x180.png';a.href=canvas.toDataURL('image/png');a.click();};
$('check').onclick=()=>{const raw=context.getImageData(0,0,E.W,E.H).data,allowed=new Set(E.RGB.map(c=>c.join(',')));let alpha=true,palette=true;for(let i=0;i<raw.length;i+=4){if(raw[i+3]!==255)alpha=false;if(!allowed.has([raw[i],raw[i+1],raw[i+2]].join(',')))palette=false;}const report={canvas:[canvas.width,canvas.height],canvasCount:document.querySelectorAll('canvas').length,paletteColors:64,paletteOnly:palette,opaqueFrame:alpha,physicalScale:Number(canvas.dataset.physicalScale),smoothing:context.imageSmoothingEnabled,sourceSpriteScale:1};$('audit').textContent=JSON.stringify(report,null,2);};
document.addEventListener('visibilitychange',()=>{if(document.hidden){hiddenPause=state.paused;state.paused=true;}else{state.paused=hiddenPause;last=0;}summary();});
window.addEventListener('resize',fit);
fit();paint();$('status').textContent='320 × 180 · POINT · '+E.SCENES.length+' CUTS';
function tick(now){const dt=last?(now-last)/1000:0;last=now;E.step(state,dt);if(now-lastPaint>=33){lastPaint=now;paint();if(document.activeElement!==$('seek'))$('seek').value=String(Math.min(E.SCENES[state.scene].duration,state.time));}requestAnimationFrame(tick);}requestAnimationFrame(tick);
})();
