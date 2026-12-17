// The app's v3 hole locations (Dec 2026): every course's pin spots from the web's placePinV3, in one file the app ships with,
// so the course downloads (which keep v2's three spots) don't all need rebuilding. Re-run after adding a course or changing pins:
//   node unity/SimTests/recorder/export_pins3.js <repo> [course,course...]
// writes unity/Assets/Resources/pins_v3.json: {"<course>":[[[x,y],...] per hole]} (merged into the file when courses are named).
const fs = require('fs'), path = require('path'), boot = require('./boot.js');
(async () => {
  const SITE = path.resolve(process.argv[2] || '.'), OUT = path.join(__dirname, '../../Assets/Resources/pins_v3.json');
  const g = await boot(SITE);
  const ids = process.argv[3] ? process.argv[3].split(',') : JSON.parse(await g.ev('JSON.stringify(Object.keys(COURSES))'));
  let res = {}; if (process.argv[3] && fs.existsSync(OUT)) res = JSON.parse(fs.readFileSync(OUT, 'utf8'));
  for (const id of ids) {
    const t0 = Date.now();
    for (let k = 0; k < 150; k++) { if (await g.ev(`(()=>{try{return b10ClubReady('${id}')}catch(e){return true}})()`)) break; await new Promise(r => setTimeout(r, 200)); }
    const r = JSON.parse(await g.ev(`(()=>{try{G.mode='practice';setCourse('${id}',false);const o=[];for(let i=0;i<TB.length;i++){startHole(i);const h=G.hole;
      if(!h||!h.pins||h.pinVer!==3)throw new Error('hole '+(i+1)+': no v3 pins');o.push(h.pins.map(p=>[+p[0].toFixed(3),+p[1].toFixed(3)]));}return JSON.stringify(o);}catch(e){return JSON.stringify({err:String(e)})}})()`));
    if (r.err) { console.error(id, r.err); process.exitCode = 1; continue; }
    res[id] = r; console.error(id, r.length + ' holes', ((Date.now() - t0) / 1000).toFixed(1) + 's');
  }
  const keys = Object.keys(res).sort(), o = {}; for (const k of keys) o[k] = res[k];
  fs.writeFileSync(OUT, JSON.stringify(o)); if (g.errs.length) console.error('page errors:', g.errs.slice(0, 5)); await g.close();
})();
