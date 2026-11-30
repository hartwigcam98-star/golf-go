// the driving range for Unity (hole-construction-from-the.js rangeOf, buildHole's targets): hNN_range.json beside the range's
// own hole files (the exporters run with GGHOLES=18: the range is the hole after the course's last):
//   {len, targets:[{x, y, r, col, d, pin}]}  target greens every 50 yd, swung left and right across the range; pin: the flag
// usage: node export_range.js <site> <out dir> <course>
const fs=require('fs'),path=require('path'),boot=require('./boot.js');
(async()=>{const OUT=process.argv[3],CID=process.argv[4]||'troy';const g=await boot(process.argv[2]);
  const r=JSON.parse(await g.ev(`(()=>{setCourse('${CID}',false);const R=rangeOf(CUR);if(!R||R===true)return 'null';startHole(TB.length);const h=G.hole;
    return JSON.stringify({len:h.len,targets:(h.targets||[]).map(t=>({x:Math.round(t.x*100)/100,y:Math.round(t.y*100)/100,r:t.r,col:t.col,d:t.d,pin:t.pin?1:0}))});})()`));
  if(!r){console.log(CID,'no range');await g.close();return;}
  const n=String(18+1).padStart(2,'0');fs.writeFileSync(path.join(OUT,'h'+n+'_range.json'),JSON.stringify(r));console.log(CID,'range',r.len,'yd,',r.targets.length,'targets');await g.close();})();
