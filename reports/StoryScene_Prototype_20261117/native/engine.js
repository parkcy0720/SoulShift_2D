(function(root,factory){const api=factory();if(typeof module==='object'&&module.exports)module.exports=api;else root.PixelStory=api;})(typeof window!=='undefined'?window:this,function(){
'use strict';
const W=320,H=180,TRANSPARENT=255;
const PALETTE=['#070b18','#0b1021','#10172b','#151e36','#1a2843','#20334e','#28415b','#33516b','#425f77','#56758b','#708d9d','#96abba','#bcc9ca','#e0e6d7','#132e3d','#183c4b','#20505c','#296572','#378491','#50a5af','#76cbd0','#a6e5e4','#d4f4e6','#233c38','#2a4a42','#355b4b','#46715a','#64856a','#889a79','#312b3e','#4a3349','#654155','#854e60','#a76b70','#c08b88','#3c343c','#584544','#77594d','#9c7554','#c29660','#e3bc78','#f7d99c','#271b31','#3c243b','#57304a','#76394e','#994752','#be5c5d','#563829','#805032','#ac6d3f','#d9974e','#f5bf6b','#ffe3a1','#392d46','#51435c','#6c5b76','#8d7890','#3c515d','#58707b','#798e94','#acb8b4','#66849b','#b4d8dc'];
const RGB=PALETTE.map(h=>[parseInt(h.slice(1,3),16),parseInt(h.slice(3,5),16),parseInt(h.slice(5,7),16)]);
const BAYER=[0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5];
const SCENES=[
 {id:'lost_path',title:'길을 잃다',label:'01 / LOST PATH',chapter:'도입',background:'midLost',style:0,sourceId:'Intro_01_LostPath',trigger:'before_run',duration:8,previewTime:4,previewLine:0,requiredAssets:['boySmall'],shot:{type:'wide_fork',actor:[108,119],camera:[-5,0]},lines:[['나','분명히 이 길이었는데….'],['나','조금만 더 가면 밖으로 나갈 수 있을 거야.']]},
 {id:'same_tree',title:'같은 나무',label:'02 / THE SAME TREE',chapter:'도입',background:'midTree',style:1,sourceId:'Intro_02_SameTree',trigger:'intro_next',duration:8,previewTime:4,previewLine:0,requiredAssets:['boyStanding'],shot:{type:'tree_medium',actor:[115,121],camera:[4,0]},lines:[['나','어라? 아까 봤던 나무잖아?'],['나','왜 자꾸 같은 곳으로 돌아오는 거지?']]},
 {id:'passing_nights',title:'며칠의 밤',label:'03 / PASSING NIGHTS',chapter:'도입',background:'midNights',style:2,sourceId:'Intro_03_PassingNights',trigger:'intro_next',duration:8,previewTime:5,previewLine:0,requiredAssets:['boySmall'],shot:{type:'wide_hollow',actor:[144,122],camera:[-3,3]},lines:[['나','…벌써 며칠째지?'],['나','아무리 걸어도… 여긴 그대로야.']]},
 {id:'last_sleep',title:'마지막 잠',label:'04 / THE LAST SLEEP',chapter:'도입',background:'midSleep',style:0,sourceId:'Intro_04_LastSleep',trigger:'intro_next',duration:8,previewTime:5,previewLine:1,requiredAssets:['boy'],shot:{type:'root_sleep_close',actor:[180,119],camera:[2,2]},lines:[['나','배고파… 추워… 너무 졸리다.'],['나','조금만… 쉬었다 가자….']]},
 {id:'awakening',title:'몸 밖에서 깨어나다',label:'05 / AWAKENING',chapter:'도입',background:'mid1',style:0,sourceId:'Intro_05_Awakening',trigger:'intro_next',duration:8,previewTime:5.6,previewLine:0,requiredAssets:['boy','soul'],shot:{type:'low_close',actor:[175,111],camera:[0,7]},lines:[['나','눈을 떴는데… 내 몸이 저기에 누워 있었다.'],['나','손을 뻗어도 닿지 않아. 이게… 나라고?'],['나','아직은 싫어. 이렇게 끝나고 싶지 않아.']]},
 {id:'refusal',title:'죽음의 거부',label:'06 / REFUSAL',chapter:'도입',background:'midRefusal',style:2,sourceId:'Intro_06_Refusal',trigger:'intro_end_then_run',duration:8,previewTime:4,previewLine:0,requiredAssets:['soulClose'],shot:{type:'soul_close',actor:[162,102],camera:[0,5]},lines:[['나','싫어. 이렇게 끝나고 싶지 않아.'],['나','빛이 흐려지고 있어… 몸을 찾아야 해.']]},
 {id:'possession',title:'처음 빌린 몸',label:'07 / FIRST POSSESSION',chapter:'진행',background:'mid2',style:1,sourceId:'Mid_01_FirstPossession',trigger:'first_possession_success_once',duration:9,previewTime:5.4,previewLine:2,requiredAssets:['armor','soul','knight'],shot:{type:'medium_alcove',actor:[211,120],camera:[-5,0]},lines:[['나','저 갑옷 속이라면… 다시 움직일 수 있을까.'],['나','부탁이야. 잠깐만 네 몸을 빌릴게.'],['나','움직여… 다시 땅을 밟고 있어.']]},
 {id:'collapse',title:'맞지 않는 육체',label:'08 / BODY REJECTION',chapter:'진행',background:'mid3',style:2,sourceId:'Mid_02_CollapseWarning',trigger:'first_collapse_warning_once',duration:5,previewTime:2.85,previewLine:1,requiredAssets:['knight'],shot:{type:'medium_circle',actor:[161,120],camera:[0,0]},lines:[['나','방금 전까지 움직이던 몸이… 갈라지고 있어.'],['나','내 영혼을 버티지 못하는 거야.'],['나','무너지기 전에… 다른 몸을 찾아야 해!']]},
 {id:'warden',title:'영혼 집행관',label:'09 / THE WARDEN',chapter:'진행',background:'mid4',style:3,sourceId:'Mid_03_WardenArrival',trigger:'boss_05_spawn_once',duration:8,previewTime:4.2,previewLine:1,requiredAssets:['knightSmall','warden'],shot:{type:'wide_two_shot',actor:[96,121],warden:[239,124],camera:[3,0]},lines:[['영혼 집행관','죽음을 거부하고 육체를 옮겨 다니는 영혼이여.'],['영혼 집행관','사후세계의 질서를 어긴 너를 회수하겠다.'],['나','아직… 돌아갈 수 없어.']]},
 {id:'inspector',title:'영혼 감찰관',label:'10 / THE INSPECTOR',chapter:'진행',background:'midInspector',style:1,sourceId:'Mid_04_InspectorArrival',trigger:'boss_10_spawn_once',duration:8,previewTime:4.5,previewLine:0,requiredAssets:['knightSmall','inspector'],shot:{type:'cloister_two_shot',actor:[88,123],warden:[235,122],camera:[-4,0]},lines:[['영혼 감찰관','남의 몸에 숨어도 네 영혼은 감출 수 없다.'],['영혼 감찰관','네가 어긴 질서의 대가를 치러라.'],['나','나는… 사라지고 싶지 않았을 뿐이야.']]},
 {id:'hunter',title:'영혼 사냥꾼',label:'11 / THE SOUL HUNTER',chapter:'진행',background:'midHunter',style:2,sourceId:'Mid_05_HunterArrival',trigger:'boss_15_spawn_once',duration:8,previewTime:4.5,previewLine:1,requiredAssets:['knightSmall','hunter'],shot:{type:'altar_final_wide',actor:[82,123],warden:[237,123],camera:[4,2]},lines:[['영혼 사냥꾼','죽음을 거역하고 육체를 빼앗은 영혼이여.'],['영혼 사냥꾼','관리자인 내가 직접 너를 거두겠다.'],['나','내가 택한 길이야. 아직 끝내지 않겠어.']]},
 {"id":"hunter_defeated","title":"마지막 인도자","label":"12 / THE LAST GUIDE","chapter":"엔딩","background":"midDefeat","style":3,"sourceId":"Ending_01_HunterDefeated","trigger":"final_boss_defeated_before_results","duration":9,"previewTime":5,"previewLine":1,"requiredAssets":["knightSmall","hunterDefeated","soul"],"shot":{"type":"last_guide_falls","actor":[160,112],"camera":[0,0]},"lines":[["영혼 사냥꾼","내가 사라지면… 죽은 자들을 거둘 이는 없다."],["나","이제… 날 끌고 갈 놈은 없어."],["나","드디어 끝났어."]]},
 {"id":"no_collector","title":"대답 없는 숲","label":"13 / THE SILENCE","chapter":"엔딩","background":"midDefeat","style":3,"sourceId":"Ending_02_NoCollector","trigger":"ending_next","duration":9,"previewTime":5,"previewLine":1,"requiredAssets":["knightSmall","hunterDefeated","soul"],"shot":{"type":"silence_after_keeper_falls","actor":[160,112],"camera":[0,0]},"lines":[["나","더는… 아무도 날 쫓지 않는다."],["나","영혼을 거두던 마지막 관리자도 사라졌으니까."],["나","그런데… 숲이 너무 조용해."]]},
 {"id":"afterlife_escape","title":"낯익은 기척","label":"14 / FAMILIAR SHADOWS","chapter":"엔딩","background":"midNights","style":3,"sourceId":"Ending_03_AfterlifeEscape","trigger":"ending_next","duration":10,"previewTime":5,"previewLine":1,"requiredAssets":["soul"],"shot":{"type":"victims_emerge_between_trees","actor":[160,112],"camera":[0,0]},"lines":[["나","나무 사이에서… 누군가 날 보고 있다."],["죽은 자들","이제 사후세계도 우릴 붙잡지 못해."],["죽은 자들","네가 관리자를 죽였으니까."]]},
 {"id":"victims_return","title":"돌아온 목소리","label":"15 / VOICES RETURN","chapter":"엔딩","background":"midNights","style":3,"sourceId":"Ending_04_VictimsReturn","trigger":"ending_next","duration":10,"previewTime":5,"previewLine":1,"requiredAssets":["soul"],"shot":{"type":"victims_recognize_player","actor":[160,112],"camera":[0,0]},"lines":[["나","그 목소리… 내가 죽였던…?"],["죽은 자들","너는 아직도 살고 싶어?"],["나","난… 그저 돌아가고 싶었을 뿐이야."],["죽은 자들","우리도 그랬어."]]},
 {"id":"soul_retribution","title":"끝나지 않은 밤","label":"16 / THE NIGHT GOES ON","chapter":"엔딩","background":"midLost","style":0,"sourceId":"Ending_05_SoulRetribution","trigger":"ending_end_then_clear_results","duration":11,"previewTime":7,"previewLine":2,"requiredAssets":["soul"],"shot":{"type":"flight_into_forest_unresolved","actor":[160,112],"camera":[0,0]},"lines":[["나","나는 대답하지 못한 채 숲속으로 달렸다."],["나","뒤따르는 기척은… 멀어지지 않았다."],["나","…이번엔, 빠져나갈 수 있을까."]]}
];
function fitViewport(width,height,dpr=1){const scale=Math.max(1,Math.floor(Math.min(width*dpr/W,height*dpr/H)));return{scale,width:W*scale/dpr,height:H*scale/dpr};}
function alignViewport(box,frame,dpr=1){return{left:Math.round((box.left+(box.width-frame.width)/2)*dpr)/dpr-box.left,top:Math.round(box.top*dpr)/dpr-box.top};}
function createState(){return{scene:0,line:0,reveal:0,time:0,paused:false,ended:false};}
function choose(s,i){s.scene=Math.max(0,Math.min(SCENES.length-1,i));s.line=0;s.reveal=0;s.time=0;s.ended=false;}
function skipGroup(s){if(s.scene<6)choose(s,6);else if(s.scene<11)choose(s,s.scene+1);else{choose(s,SCENES.length-1);s.line=SCENES[s.scene].lines.length-1;s.reveal=SCENES[s.scene].lines[s.line][1].length;s.ended=true;}}
function advance(s){const lines=SCENES[s.scene].lines,len=Array.from(lines[s.line][1]).length;if(s.reveal<len){s.reveal=len;return;}if(s.line+1<lines.length){s.line++;s.reveal=0;return;}if(s.scene<SCENES.length-1)choose(s,s.scene+1);else s.ended=true;}
function input(s,e){if(e.repeat)return;if(e.type==='click'||e.type==='keydown'&&(e.code==='Enter'||e.code==='Space'))advance(s);}
function step(s,dt){if(s.paused)return;dt=Math.max(0,Math.min(.1,dt));s.time+=dt;s.reveal=Math.min(Array.from(SCENES[s.scene].lines[s.line][1]).length,s.reveal+dt*25);}
function shake(time){if(time<2.7||time>=3)return[0,0];const frames=[[1,-1],[-2,1],[2,0],[-1,-2],[1,2],[-2,0]];return frames[Math.min(17,Math.floor((time-2.7)*60))%frames.length];}
function camera(scene,time){const v=SCENES[scene].shot.camera,k=Math.min(1,time/8),x=Math.round(v[0]*k),y=Math.round(v[1]*k);return{farX:Math.round(x*.2),farY:Math.round(y*.2),midX:Math.round(x*.6),midY:Math.round(y*.6),actorX:x,actorY:y,foreX:Math.round(x*1.3),foreY:Math.round(y*1.3)};}
function nearest(r,g,b){let best=0,d=Infinity;for(let i=0;i<RGB.length;i++){const c=RGB[i],dist=(r-c[0])**2*.8+(g-c[1])**2*1.2+(b-c[2])**2;if(dist<d){d=dist;best=i;}}return best;}
const DARK=[0,1,2,3].map(level=>RGB.map(c=>nearest(c[0]*(1-level*.16),c[1]*(1-level*.15),c[2]*(1-level*.13))));
class Raster{
 constructor(){this.pixels=new Uint8Array(W*H);this.output=new Uint8ClampedArray(W*H*4);}
 clear(color=0){this.pixels.fill(color);}
 dot(x,y,color){x=Math.round(x);y=Math.round(y);if(x>=0&&x<W&&y>=0&&y<H&&color!==255)this.pixels[y*W+x]=color;}
 rect(x,y,w,h,c){x=Math.round(x);y=Math.round(y);w=Math.round(w);h=Math.round(h);for(let yy=Math.max(0,y);yy<Math.min(H,y+h);yy++)for(let xx=Math.max(0,x);xx<Math.min(W,x+w);xx++)this.pixels[yy*W+xx]=c;}
 line(x0,y0,x1,y1,c){x0=Math.round(x0);y0=Math.round(y0);x1=Math.round(x1);y1=Math.round(y1);let dx=Math.abs(x1-x0),sx=x0<x1?1:-1,dy=-Math.abs(y1-y0),sy=y0<y1?1:-1,err=dx+dy;while(true){this.dot(x0,y0,c);if(x0===x1&&y0===y1)break;const e=2*err;if(e>=dy){err+=dy;x0+=sx;}if(e<=dx){err+=dx;y0+=sy;}}}
 ellipse(cx,cy,rx,ry,c,dither=false){for(let y=-ry;y<=ry;y++)for(let x=-rx;x<=rx;x++)if(x*x*ry*ry+y*y*rx*rx<=rx*rx*ry*ry&&(!dither||(x+y)%2===0))this.dot(cx+x,cy+y,c);}
 blit(image,x,y,coverage=16){if(!image)return;x=Math.round(x);y=Math.round(y);for(let yy=0;yy<image.h;yy++){const dy=yy+y;if(dy<0||dy>=H)continue;for(let xx=0;xx<image.w;xx++){const dx=x+xx;if(dx<0||dx>=W)continue;const c=image.pixels[yy*image.w+xx];if(c!==255&&BAYER[(yy&3)*4+(xx&3)]<coverage)this.pixels[dy*W+dx]=c;}}}
 darken(level){const lut=DARK[level];for(let i=0;i<this.pixels.length;i++)this.pixels[i]=lut[this.pixels[i]];}
 rgba(){for(let i=0;i<this.pixels.length;i++){const c=RGB[this.pixels[i]],j=i*4;this.output[j]=c[0];this.output[j+1]=c[1];this.output[j+2]=c[2];this.output[j+3]=255;}return this.output;}
}
function hash(n){n=Math.imul(n^0x45d9f3b,0x45d9f3b);n=Math.imul(n^(n>>>16),0x45d9f3b);return(n^(n>>>16))>>>0;}
function far(r,scene,c){r.clear(2);const style=SCENES[scene].style,h=[53,48,45,57][style];for(let y=0;y<104;y++)for(let x=0;x<W;x++){const t=y<h?3:4;r.dot(x,y,((x+y*3)%13===0)?t+1:t);}
 const mx=[258,70,248,145][style]+c.farX,my=[26,29,22,26][style]+c.farY;
 r.ellipse(mx,my,9,9,8);r.ellipse(mx,my,7,7,11);r.ellipse(mx+4,my-3,6,7,4);r.dot(mx-4,my+1,12);r.dot(mx-2,my+5,10);
 for(let i=0;i<19;i++){const x=(hash(i+scene*100)%340)-10+c.farX,y=36+hash(i+43)%25+c.farY,th=3+hash(i+71)%8;r.rect(x,y,th,102-y,scene===2?2:3);r.line(x+1,y+11,x-9,y-3,3);r.line(x+2,y+17,x+13,y-1,3);r.rect(x-7,y+3,15,5,3);}
 for(let i=0;i<23;i++){const x=hash(i+21)%320,y=hash(i+31)%35;r.dot(x+c.farX,y+c.farY,i%5===0?10:6);}
}
function shadow(r,x,y,rx){r.ellipse(x,y,rx,3,1);r.ellipse(x,y,rx+3,4,2,true);r.line(x-rx+2,y+2,x+rx-2,y+2,3);}
function actor(r,assets,key,frame,cx,foot,coverage=16){const frames=assets[key];if(!frames)return;const im=frames[frame%frames.length];r.blit(im,Math.round(cx-im.w/2),foot-im.h,coverage);}
function foreground(r,scene,c,time){const offset=Math.floor(time*.7);for(let i=0;i<24;i++){const x=(hash(i+scene*19)%336)-8+c.foreX,y=120+hash(i+50)%12+c.foreY,col=i%3===0?15:14;r.line(x,y,x-2,y-5-hash(i)%4,col);r.line(x,y,x+3,y-3,col);if(i%4===0)r.dot(x-2,y-7,16);}
 for(let i=0;i<8;i++){const x=(hash(i+66)+offset*(i%2?1:-1))%360-20,y=106+hash(i+77)%21;for(let dx=0;dx<31;dx++)for(let dy=0;dy<3;dy++)if((dx+dy*3+i)%9===0)r.dot(x+dx+c.foreX,y+dy+c.foreY,6);}
}
function particles(r,scene,time,c){const tick=Math.floor(time*6);for(let i=0;i<17;i++){const seed=hash(i+scene*71),x=(seed%352+Math.floor(tick*(i%3+1)/9))%352-16+c.foreX,y=22+(seed>>>10)%104-Math.floor(tick*(i%2+1)/13)%23+c.foreY;const bright=(tick+i)%12<3;r.dot(x,y,bright?19:8);if(i%5===0){r.dot(x+1,y,14);r.dot(x,y+1,15);}}}
function cracks(r,x,y,time){const n=Math.max(0,Math.min(6,Math.floor((time-1)*2)));const branches=[[[0,-41],[2,-36],[-1,-32],[3,-27],[0,-20]],[[7,-35],[10,-31],[8,-25],[13,-20]],[[0,-21],[-5,-17],[-4,-11],[-10,-7]],[[4,-24],[7,-18],[5,-14],[8,-7]]];branches.forEach((points,b)=>{for(let j=1;j<Math.min(points.length,n);j++){r.line(x+points[j-1][0],y+points[j-1][1],x+points[j][0],y+points[j][1],b%2?47:20);}});if(time>=2.7&&time<3.2)for(let i=0;i<22;i++){const q=hash(i+Math.floor(time*24));r.rect(x-25+q%50,y-52+(q>>>9)%49,1+q%2,1,i%2?18:46);}}
function returnPose(time){const k=Math.max(0,Math.min(1,(time-1)/2.4));return{body:time>=5.2?'boyStanding':'boy',soulX:116+Math.round(104*k),soulY:82+Math.round(2*k),coverage:time<3.2?16:Math.max(0,16-Math.floor((time-3.2)/1.2*16))};}
// Reuse the native soul sprite with a palette ramp to distinguish the victims.
function avenger(r,assets,cx,foot,frame,variant,coverage=16){
 const original=assets.soul[frame%assets.soul.length];
 const ramp=[42,43,44,45,46,47,52,53];
 const pixels=Uint8Array.from(original.pixels,c=>c===255?255:ramp[Math.min(7,Math.floor(c/8))]);
 r.blit({w:original.w,h:original.h,pixels},cx-Math.floor(original.w/2),foot-original.h,coverage);
 if(coverage>8){r.rect(cx-4,foot-15,2,1,53);r.rect(cx+2,foot-15,2,1,53);}
}
function world(r,assets,scene,time){const cut=SCENES[scene],id=cut.id,c=camera(scene,time),s=id==='collapse'?shake(time):[0,0];const offsets={...c};for(const key of Object.keys(offsets))offsets[key]+=key.endsWith('X')?s[0]:s[1];far(r,scene,offsets);r.blit(assets[cut.background]?.[0],-6+offsets.midX,-24+offsets.midY);
 const x=offsets.actorX,y=offsets.actorY,frame=Math.floor(time*2)%2;
 if(id==='awakening'){shadow(r,174+x,112+y,31);actor(r,assets,'boy',0,174+x,112+y);const rise=Math.min(15,Math.floor(time*2));actor(r,assets,'soul',frame,108+x,90-rise+y);r.ellipse(108+x,114+y,8,2,15,true);}
 if(id==='possession'){const phase=Math.min(1,Math.max(0,(time-.8)/2.6));const sx=104+Math.round(81*phase)+x,sy=76+Math.round(23*phase)+y;shadow(r,211+x,121+y,20);if(time<4.3){actor(r,assets,'armor',0,211+x,119+y);const coverage=time<3.3?16:Math.max(0,16-Math.floor((time-3.3)*16));actor(r,assets,'soul',frame,sx,sy,coverage);if(time>=3.3){const col=Math.floor(time*12)%2?21:19;r.rect(188+x,98+y,2,1,col);r.dot(191+x,97+y,col);}}else{actor(r,assets,'knight',frame,211+x,120+y);r.rect(210+x,80+y,2,1,time<4.65?22:18);}}
 if(id==='collapse'){shadow(r,161+x,122+y,17);actor(r,assets,'knight',frame,161+x,121+y);r.darken(Math.min(3,Math.floor(time*1.1)));cracks(r,161+x,121+y,time);}
 if(id==='warden'){shadow(r,96+x,122+y,10);shadow(r,239+x,125+y,31);actor(r,assets,'knightSmall',frame,96+x,122+y);actor(r,assets,'warden',frame,239+x,125+y);const lx=267+x,ly=109+y,k=Math.floor(time*8)%4;r.ellipse(lx,ly,6,5,k%2?48:49,true);r.rect(lx-1,ly-3,2,4,k===1?53:51);r.dot(lx,ly-4,k===2?52:50);r.rect(lx-1,ly+2,3,1,39);r.ellipse(lx,125+y,9,2,37,true);}
 const [ax,ay]=cut.shot.actor;
 if(id==='lost_path'||id==='same_tree'||id==='passing_nights'){const key=id==='same_tree'?'boyStanding':'boySmall';shadow(r,ax+x,ay+y,12);actor(r,assets,key,frame,ax+x,ay+y);if(id==='passing_nights')r.darken(1);}
 if(id==='last_sleep'){shadow(r,ax+x,ay+y,31);actor(r,assets,'boy',0,ax+x,ay+y);}
 if(id==='refusal'){const bob=Math.floor(time*2)%4===2?1:0;actor(r,assets,'soulClose',frame,ax+x,ay+y+bob);r.ellipse(ax+x,122+y,9,2,15,true);for(let i=0;i<7;i++){const yy=104-i*5-Math.floor(time)%3;r.dot(ax-13+i*4+x,yy+y,i%2?18:16);}}
 if(id==='inspector'){shadow(r,ax+x,ay+y,10);shadow(r,235+x,123+y,25);actor(r,assets,'knightSmall',frame,ax+x,ay+y);actor(r,assets,'inspector',frame,235+x,123+y);const glint=Math.floor(time*6)%4===0?57:55;r.rect(232+x,62+y,2,1,glint);r.dot(207+x,103+y,glint);r.dot(265+x,102+y,glint);}
 if(id==='hunter'){shadow(r,ax+x,ay+y,10);shadow(r,237+x,124+y,32);actor(r,assets,'knightSmall',frame,ax+x,ay+y);actor(r,assets,'hunter',frame,237+x,124+y);for(let i=0;i<5;i++){const xx=172+i*27+x,yy=116-i%2*7+y;r.dot(xx,yy,Math.floor(time*4+i)%5===0?56:54);}}
 if(id==='hunter_defeated'){
  shadow(r,226+x,124+y,31);actor(r,assets,'hunterDefeated',0,226+x,124+y);
  shadow(r,89+x,122+y,10);actor(r,assets,'knightSmall',frame,89+x,122+y);
  for(let i=0;i<9;i++){const xx=155+i*9+x,yy=115-i%3*3+y;r.rect(xx,yy,3,1,time>2?5:18);if(time>2)r.dot(xx+2,yy-Math.min(14,Math.floor(time*2)),8);}
 }
 // The existing forest carries the transition; no new doorway or portal.
 if(id==='no_collector'){
  r.darken(1);shadow(r,226+x,124+y,31);actor(r,assets,'hunterDefeated',0,226+x,124+y);
  const dissolve=Math.max(0,Math.min(16,Math.floor((time-1)*6)));
  actor(r,assets,'knightSmall',frame,89+x,122+y,16-dissolve);
  actor(r,assets,'soul',frame,91+x,109-Math.min(6,Math.floor(time))+y,dissolve);
 }
 if(id==='afterlife_escape'){
  r.darken(1);actor(r,assets,'soul',frame,230+x,115+y);
  // Sparse silhouettes slowly become visible among the established trees.
  const positions=[[55,92],[112,103],[159,83],[32,119],[184,109]];
  positions.forEach(([xx,yy],i)=>{
   const coverage=Math.max(0,Math.min(13,Math.floor((time-1-i*.55)*3)));
   avenger(r,assets,xx+x,yy+y+(Math.floor(time*2+i)%3===1?1:0),frame,i,coverage);
  });
 }
 if(id==='victims_return'){
  r.darken(1);actor(r,assets,'soul',frame,237+x,115+y);
  // Keep the right-hand path open. They approach, but never surround him.
  const approach=Math.min(12,Math.max(0,Math.floor(time*2)));
  [[48,101],[82,120],[112,95],[138,116],[32,79]].forEach(([xx,yy],i)=>{
   avenger(r,assets,xx+approach+x,yy+y+(Math.floor(time*3+i)%3===1?1:0),frame,i,14);
  });
 }
 if(id==='soul_retribution'){
  // Return to the opening fork. Player and pursuers stay apart through the hold.
  const progress=Math.min(1,Math.max(0,(time-.5)/8)),px=135+Math.round(progress*144);
  r.darken(time>8?2:1);
  actor(r,assets,'soul',frame,px+x,107+y+(Math.floor(time*6)%2));
  [[9,111],[37,96],[64,119],[89,101]].forEach(([xx,yy],i)=>{
   avenger(r,assets,xx+Math.round(progress*91)+x,yy+y+(Math.floor(time*5+i)%3===1?1:0),frame,i,12);
  });
  // A cold trail and rustling leaves imply pursuit; no impact or capture is shown.
  for(let i=0;i<5;i++)r.dot(px-19-i*7,106+(i%2)*3,i%2?8:15);
 }

 foreground(r,scene,offsets,time);particles(r,scene,time,offsets);
}
function glyphWidth(font,ch){return(font[ch]||font['?'])?.advance||6;}
function text(r,font,string,x,y,color=12,maxWidth=280,maxLines=1){let xx=x,yy=y,rows=1;for(const ch of Array.from(string)){if(ch==='\n'||xx+glyphWidth(font,ch)>x+maxWidth){xx=x;yy+=12;rows++;if(rows>maxLines)return;if(ch==='\n')continue;}const g=font[ch]||font['?'];if(!g)continue;for(let gy=0;gy<g.h;gy++)for(let gx=0;gx<g.w;gx++)if(g.pixels[gy*g.w+gx])r.dot(xx+gx,yy+gy,color);xx+=g.advance;}}
function nineSlice(r,x,y,w,h){for(let yy=y+2;yy<y+h-2;yy++)for(let xx=x+2;xx<x+w-2;xx++)if(BAYER[(yy&3)*4+(xx&3)]<13)r.dot(xx,yy,1);r.rect(x+3,y,w-6,1,8);r.rect(x+3,y+1,w-6,1,4);r.rect(x+3,y+h-1,w-6,1,8);r.rect(x+3,y+h-2,w-6,1,4);r.rect(x,y+3,1,h-6,8);r.rect(x+1,y+3,1,h-6,4);r.rect(x+w-1,y+3,1,h-6,8);r.rect(x+w-2,y+3,1,h-6,4);for(const [cx,cy,dx,dy] of [[x,y,1,1],[x+w-1,y,-1,1],[x,y+h-1,1,-1],[x+w-1,y+h-1,-1,-1]]){r.dot(cx+2*dx,cy,10);r.dot(cx+dx,cy+dy,10);r.dot(cx,cy+2*dy,10);r.dot(cx+2*dx,cy+2*dy,5);}}
function render(r,assets,s,{ui=true,time=s.time,completeText=false}={}){world(r,assets,s.scene,time);if(ui){const font=assets.font||{};r.rect(8,7,184,13,1);text(r,font,SCENES[s.scene].label,12,9,10,180);nineSlice(r,8,131,304,47);const line=SCENES[s.scene].lines[s.line];text(r,font,line[0],18,136,20,210);text(r,font,'ENTER / CLICK',236,136,8,70);const body=completeText?line[1]:Array.from(line[1]).slice(0,Math.floor(s.reveal)).join('');text(r,font,body,18,150,13,279,2);if(s.ended){text(r,font,'END',282,164,20,26);}else if(s.reveal>=Array.from(line[1]).length){const color=Math.floor(time*2)%2?20:10;r.rect(300,167,3,1,color);r.rect(301,168,1,2,color);}}return r;}
return{W,H,TRANSPARENT,PALETTE,RGB,SCENES,Raster,fitViewport,alignViewport,createState,choose,skipGroup,advance,input,step,shake,camera,nearest,returnPose,render,world};
});
