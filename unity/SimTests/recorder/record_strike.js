/* Stage 1 recorder: strikes again, in the web game, every case of strike_cases.json (same spot, aim, power, timing, wind and seed;
   the neutral golfer) and writes what the ball does in the air now. Run it after a change to a club or to the strike.
   usage: node record_strike.js <site> <outDir>   (then copy strike_cases.json to SimTests)                                 */
const fs = require('fs'), path = require('path'), boot = require('./boot.js');
const SITE = process.argv[2], OUT = process.argv[3];
(async () => {
  const g = await boot(SITE);
  await g.ev(`(()=>{Math.random=rng(99);G.mode='practice';G.pinSeed=424242;G.scores=[];setCourse('troy',false);startHole(0);G.hole.pin=${JSON.stringify(require('../../Assets/Resources/troy/h01.json').pin)};$('introM').hidden=true;try{R3R.on=false;}catch(e){}
    prepareShot();const no=()=>{};for(const k of Object.keys(sfx))if(typeof sfx[k]==='function')sfx[k]=no;
    for(const n of ['toast','leafBurst','birdsFrom','splashDrops','tone','later','showShotStats','saveGame','shortPrep','r3React','queueDivot'])try{eval(n+'=no');}catch(e){}
    const one=()=>1;window.__ID={carry:one,err:one,win:one,curve:1,spin:1,wind:1,putt:1,mis:1,sgVar:1,puttD:1,misFull:1,perf:1.03};G.cm=__ID;BAGC.set(__ID,{v:BAGV,w:__ID});return 'ok';})()`);
  const cases = JSON.parse(fs.readFileSync(path.join(__dirname, '../strike_cases.json'), 'utf8')), out = [];
  for (const c of cases) {
    const o = JSON.parse(await g.ev(`(()=>{const c=${JSON.stringify({ ...c, out: undefined })};
      G.ball={x:c.bx,y:c.by};G.prev={...G.ball};G.strokes=c.onTeeBox?0:1;G.lie=c.lie;G.fromLie=undefined;G.buried=false;G.flagOut=false;G.aiTurn=c.aiTurn;G.swMax=0;G.shortP=null;G.spin=0;
      G.imp={x:c.impX,y:c.impY};G.traj=c.traj;G.pshot=c.pshot;G.wind={a:c.windA,mph:c.windMph};G.stype=c.stype;G.clubIdx=CI(c.club);G.aim=c.aim;G.followT=0;G.state='acc';G.meter.power=c.power;
      executeShot(c.power,c.e,c.seed);const f=G.flight;if(!f)return 'null';const p=flightPos(f,1);
      const r={};f.missBy=G.missBy||0;for(const k of ${JSON.stringify(Object.keys(c.out))})r[k]=k==='land'?[p[0],p[1],p[2]]:f[k];return JSON.stringify(r);})()`));
    if (!o) { console.log('no flight', c.seed); continue; }
    out.push({ ...c, out: Object.fromEntries(Object.keys(c.out).map(k => [k, o[k]])) });
  }
  let far = 0; out.forEach((c, i) => { for (const k of ['carry', 'lat', 'apex', 'T', 'rollMul', 'back', 'missBy', 'wx']) if (Math.abs((c.out[k] || 0) - (cases[i].out[k] || 0)) > .001) { far++; if (far < 12) console.log(c.club, c.lie, c.seed, k, cases[i].out[k], '->', c.out[k]); } });
  fs.mkdirSync(OUT, { recursive: true }); fs.writeFileSync(path.join(OUT, 'strike_cases.json'), JSON.stringify(out));
  console.log(out.length, 'of', cases.length, 'cases;', far, 'numbers changed; errors', g.errs.slice(0, 3)); await g.close();
})();
