// The app's v4 hole locations (Dec 2026): every course's pin spots from the web's placePinV4 (four well apart),
// in one file the app ships with. Dream courses take theirs
// from pipeline/dream/build.py. Re-run after adding a course or changing pins (a course at a time keeps the memory down):
//   node unity/SimTests/recorder/export_pins4.js <repo> [course,course...] [checks.json]
// writes unity/Assets/Resources/pins_v4.json: {"<course>":[[[x,y],...] per hole]} (merged into the file when courses are named).
// checks.json also gets, per course, v3's spots and each green's outline.
const fs = require('fs'), path = require('path'), boot = require('./boot.js');
(async () => {
  const SITE = path.resolve(process.argv[2] || '.'), OUT = path.join(__dirname, '../../Assets/Resources/pins_v4.json'), CHK = process.argv[4];
  const g = await boot(SITE), got = {}, chk = {};
  const ids = process.argv[3] ? process.argv[3].split(',') : JSON.parse(await g.ev('JSON.stringify(Object.keys(COURSES))'));
  for (const id of ids) {
    const t0 = Date.now();
    for (let k = 0; k < 150; k++) { if (await g.ev(`(()=>{try{return b10ClubReady('${id}')}catch(e){return true}})()`)) break; await new Promise(r => setTimeout(r, 200)); }
    const r = JSON.parse(await g.ev(`(()=>{try{G.mode='practice';setCourse('${id}',false);const o=[],f=v=>+v.toFixed(3);for(let i=0;i<TB.length;i++){startHole(i);const h=G.hole;
      if(!h||!h.pins||h.pinVer!==4)throw new Error('hole '+(i+1)+': no v4 pins');
      o.push({p:h.pins.map(p=>[f(p[0]),f(p[1])]),s:h.pinSet.map(q=>+q.s.toFixed(4)),e:h.pins.map(p=>+(-polyDist(h.green,p[0],p[1],40)).toFixed(1)),v3:h.pinsV3.map(p=>[f(p[0]),f(p[1])]),g:h.green.pts.map(p=>[f(p[0]),f(p[1])]),ax:h.line});}return JSON.stringify(o);}catch(e){return JSON.stringify({err:String(e)})}})()`));
    if (r.err) { console.error(id, r.err); process.exitCode = 1; continue; }
    got[id] = r.map(h => h.p); chk[id] = r; console.error(id, r.length + ' holes', ((Date.now() - t0) / 1000).toFixed(1) + 's');
  }
  const res = Object.assign(fs.existsSync(OUT) && process.argv[3] ? JSON.parse(fs.readFileSync(OUT, 'utf8')) : {}, got), o = {}; for (const k of Object.keys(res).sort()) o[k] = res[k];
  fs.writeFileSync(OUT, JSON.stringify(o)); if (CHK) fs.writeFileSync(CHK, JSON.stringify(Object.assign(fs.existsSync(CHK) ? JSON.parse(fs.readFileSync(CHK, 'utf8')) : {}, chk)));
  if (g.errs.length) console.error('page errors:', g.errs.slice(0, 5)); await g.close();
})();
