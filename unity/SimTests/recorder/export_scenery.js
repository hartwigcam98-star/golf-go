/* the moving and lettered scenery the web game adds round a hole, per hole (only holes that have any): hNN_scen.json =
   {wf:[{x,z,ux,uz,top,bot,S}]  waterfalls (built-things.js h._wfs: the falling sheet and the foam pool, r3Waterfalls),
    mt:[bearing, degrees, snow, ...]  mountains on the horizon (r3Mountains),
    sign:[{x,y,z,nx,nz,w,h,text,bg,fg}]  lettered signs (h._signs, r3Signs: Mystic Lake's hotel),
    reed:[x,y,base,H,s,a,t, ...]  cattail clumps (r3Reeds: RD.list, from the course's reed scan),
    proto:[...], protoF:[...]  (with reeds: the clump near and far, r3ReedProto(28,3,4270) and (10,1,4252): x,y,z, nx,ny,nz, r,g,b per vertex, triangles in order)}
   web coordinates: x across, z (the hole's y) along, y up; Unity: (x, y, -z). Usage: node export_scenery.js <site> <out dir> <course> */
const fs=require('fs'),path=require('path'),boot=require('./boot.js');
(async()=>{const OUT=process.argv[3],CID=process.argv[4]||'troy';const g=await boot(process.argv[2]);let nf=0;
  for(const i of (process.env.GGHOLES?process.env.GGHOLES.split(',').map(Number):[...Array(18).keys()])){
    const r=JSON.parse(await g.ev(`(()=>{G.mode='practice';setCourse('${CID}',false);startHole(${i});$('introM').hidden=true;const h=G.hole,R=n=>Math.round(n*100)/100;
      const wf=(h._wfs||[]).map(w=>({x:R(w.x),z:R(w.z),ux:R(w.ux*1000)/1000,uz:R(w.uz*1000)/1000,top:R(w.top),bot:R(w.bot),S:w.S||1,hill:w.hill?1:0}));
      const sign=(h._signs||[]).map(s=>({x:R(s.x),y:R(s.y),z:R(s.z),nx:s.nx,nz:s.nz,w:R(s.w),h:R(s.hgt||s.w*170/1024),text:s.text,bg:s.bg||'#1d2a36',fg:s.fg||'#ffffff',it:/italic/.test(s.font||'')?1:0}));
      try{if(typeof r3Reeds==='function'&&!RD.list)r3Reeds(h);}catch(e){}
      const reed=[];for(const t of RD.list||[])reed.push(R(t.x),R(t.y),R(t.base),R(t.H),R(t.s),R(t.a),R(t.t));
      return JSON.stringify({wf,sign,reed,mt:((CFEEL[CUR.id]||{}).mt||[]).flat(),proto:reed.length?Array.from(r3ReedProto(28,3,4270)).map(v=>Math.round(v*1e4)/1e4):null,protoF:reed.length?Array.from(r3ReedProto(10,1,4252)).map(v=>Math.round(v*1e4)/1e4):null});})()`));
    const f=path.join(OUT,'h'+String(i+1).padStart(2,'0')+'_scen.json');
    if(!r.mt.length)delete r.mt;
    if(!r.wf.length&&!r.sign.length&&!r.reed.length&&!r.mt){if(fs.existsSync(f))fs.unlinkSync(f);continue;}
    fs.writeFileSync(f,JSON.stringify(r));nf++;console.log(i+1,'waterfalls',r.wf.length,'signs',r.sign.length,'reeds',r.reed.length/7,r.mt?'mountains':'');}
  console.log(CID,'files',nf,'errs',g.errs.slice(0,3));await g.close();})();
