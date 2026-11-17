'use strict';
const fs=require('node:fs'),path=require('node:path'),zlib=require('node:zlib'),assert=require('node:assert/strict');
const root=path.resolve(__dirname,'../..'),source=path.join(root,'reports/StoryScene_Prototype_20261117/native');
const E=require(path.join(source,'engine.js')),pack=JSON.parse(fs.readFileSync(path.join(source,'Assets.json'))),assets={};
for(const [key,frames] of Object.entries(pack.assets)) if(key!=='font') assets[key]=frames.map(f=>({w:f.w,h:f.h,pixels:Buffer.from(f.data,'base64')}));
const out=path.join(root,'Assets/_Project/Resources/StoryCutscenes'); fs.mkdirSync(out,{recursive:true});
const font=JSON.parse(fs.readFileSync(path.join(__dirname,'font.json')));
const data={palette:E.PALETTE,glyphs:Object.entries(font).map(([character,g])=>({character,...g})),cuts:E.SCENES.map(c=>({id:c.id,label:c.label,duration:c.duration,lines:c.lines.map(([speaker,text])=>({speaker,text}))}))};
fs.writeFileSync(path.join(out,'Catalogue.json'),JSON.stringify(data));
const report={canvas:[320,180],fps:10,cuts:[],glyphs:data.glyphs.length};
for(let i=0;i<E.SCENES.length;i++){
 const cut=E.SCENES[i],count=(cut.duration+2)*10,frames=[];
 for(let n=0;n<count;n++){const r=new E.Raster();E.world(r,assets,i,n/10);frames[n]=Buffer.from(r.pixels);}
 const raw=Buffer.concat(frames);assert.equal(raw.length,count*320*180);assert.ok(raw.every(x=>x<64));
 const packed=zlib.gzipSync(raw,{level:9});assert.deepEqual(zlib.gunzipSync(packed),raw);
 fs.writeFileSync(path.join(out,cut.id+'.bytes'),packed);
 for(const line of cut.lines)for(const ch of line.join(''))assert.ok(font[ch],`Missing glyph ${ch}`);
 report.cuts.push({id:cut.id,frames:count,rawBytes:raw.length,compressedBytes:packed.length});
}
fs.writeFileSync(path.join(__dirname,'ExportVerification.json'),JSON.stringify(report,null,2));console.log(JSON.stringify(report));
