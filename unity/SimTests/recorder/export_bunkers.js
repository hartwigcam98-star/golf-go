/* built bunker faces for Unity (bunkers.js: BK_FACE, Tiburón's stacked sod walls), per hole that has any: hNN_bk.json =
     {b:[{p:[x,y,...] the outline, n:[nx,ny,...] outward normals, fh:[...] face heights, rim:[...] rim heights, bb:[x0,y0,x1,y1], fs}],
      wall:{fs, p:[x,y,z,...], u:[u,v,...], i:[...]} per style, strip:{p:[...], i:[...]}}   the drawn walls and the turf over their tops
   (r3BunkerFaces' own geometry, web coordinates: x, y up, z along); and once per course bk_<style>.png, the wall's picture
   (bkWallCanvas). Usage: node export_bunkers.js <site> <out dir> <course> */
const fs=require('fs'),path=require('path'),boot=require('./boot.js');
(async()=>{const OUT=process.argv[3],CID=process.argv[4]||'troy';const g=await boot(process.argv[2]);let nf=0;const styles=new Set();
  for(const i of (process.env.GGHOLES?process.env.GGHOLES.split(',').map(Number):[...Array(18).keys()])){
    const r=JSON.parse(await g.ev(`(()=>{G.mode='practice';setCourse('${CID}',false);startHole(${i});$('introM').hidden=true;const h=G.hole,R=v=>Math.round(v*1000)/1000;
      if(!h.bkF||!h.bkF.length)return 'null';
      const b=h.bkF.map(q=>({p:q.pts.flat().map(R),n:q.nrm.flat().map(R),fh:q.fh.map(R),rim:(q.rim||q.pts.map(()=>0)).map(R),bb:q.fbb.map(R),fs:q.fs||'sod'}));
      const out={b,wall:[],strip:null};
      for(const m of R3.bkM||[]){const G2=m.geometry,P=Array.from(G2.attributes.position.array).map(R),I=Array.from(G2.index.array),uv=G2.attributes.uv;
        if(uv){let fs0='sod';for(const k in R3.bkMat)if(R3.bkMat[k]===m.material)fs0=k;out.wall.push({fs:fs0,p:P,u:Array.from(uv.array).map(R),i:I});}else out.strip={p:P,i:I};}
      return JSON.stringify(out);})()`));
    const f=path.join(OUT,'h'+String(i+1).padStart(2,'0')+'_bk.json');
    if(!r){if(fs.existsSync(f))fs.unlinkSync(f);continue;}
    for(const w of r.wall)styles.add(w.fs);fs.writeFileSync(f,JSON.stringify(r));nf++;console.log(i+1,'faced bunkers',r.b.length,'walls',r.wall.map(w=>w.fs+' '+w.i.length/3).join(','),'strip',r.strip?r.strip.i.length/3:0);}
  for(const s of styles){const d=await g.ev(`bkWallCanvas('${s}').toDataURL('image/png')`);fs.writeFileSync(path.join(OUT,'bk_'+s+'.png'),Buffer.from(d.split(',')[1],'base64'));}
  console.log(CID,'files',nf,'styles',[...styles].join(','),'errs',g.errs.slice(0,3));await g.close();})();
