// (re-run: node unity/SimTests/recorder/bake_life.js . unity/Assets/Resources/golfers ch06 ch28 ch42)
/* The golfer between shots, for Unity (arm-ik.js r3Golfer: its routines and reactions), recorded from the web game the same way as
   bake_golfer.js records the swing: the game poses him, frame by frame, and every bone's local quaternion, the hips and the club
   (in the ball frame) are written down. Per golfer <id>_life.json:
     react     every reaction (R3_REACT): after a full swing (the driver's finish) and after a putt (the putter's), 20 frames a second
               for its length: tee (collects his tee), nod, shake, thinkshake, slump, badshot, angry, rejected, strut, runman, fistpump,
               twirl, and the dances (samba, robot, uprock, freeze, break90), the putt wins (puttwin, puttwin2)
     routine   the pre-shot routines (r3RoutineBuild): tee (tee it up, then the setup walk-in), p3 (the long par 3 routine with
               rehearsal swings), preputt and preputt2 (reading the putt, then the setup); each with its segments' start times and
               camera names, so Unity cuts the camera where the web does
     breathe   the bones and local axes r3bBreathe turns (the idle breath on held poses), converted by Unity itself
   Each clip names the rig (swing + club) it was recorded on: its root placement is that rig's.                                      */
const fs = require('fs'), path = require('path'), boot = require('./boot.js');
const SITE = process.argv[2], OUT = process.argv[3], IDS = process.argv.slice(4), FPS = 20;
(async () => {
  const g = await boot(SITE);
  await g.ev(`(()=>{Math.random=rng(99);G.mode='practice';G.pinSeed=424242;setCourse('troy',false);startHole(0);$('introM').hidden=true;try{R3R.on=false;}catch(e){}prepareShot();
    window.__CL=null;const dch=drawClubHead;drawClubHead=(chead,cd,fd,toe,c,grip)=>{window.__CL=[chead,cd,fd,toe,grip];return dch(chead,cd,fd,toe,c,grip);};return 'ok';})()`);
  for (const id of IDS) {
    await g.ev(`new Promise(res=>{r3GolferSet('${id}',ok=>res(String(ok)));setTimeout(()=>res('timeout'),20000);})`);
    for (let k = 0; k < 200; k++) { if (await g.ev(`R3B.cid==='${id}'`)) break; await new Promise(r => setTimeout(r, 100)); }
    if ((await g.ev(`R3B.cid`)) !== id) { console.log('could not load', id); continue; }
    const life = await g.ev(`(()=>{
      const out={id:'${id}',fps:${FPS},react:[],routine:[]};
      const ball={x:G.ball.x,y:G.ball.y},aim=0,a=aim,f=[Math.cos(a),0,Math.sin(a)],u=[Math.sin(a),0,-Math.cos(a)];
      const o=()=>[ball.x,hAt(ball.x,ball.y),ball.y],L=p=>{const O=o(),d=[p[0]-O[0],p[1]-O[1],p[2]-O[2]];return[d[0]*f[0]+d[2]*f[2],d[1],d[0]*u[0]+d[2]*u[2]];},Ld=v=>[v[0]*f[0]+v[2]*f[2],v[1],v[0]*u[0]+v[2]*u[2]];
      const q16=new Int16Array(R3B.bones.length*4);
      const b64=a=>{const uu=new Uint8Array(a.buffer,a.byteOffset,a.byteLength);let s='';for(let i=0;i<uu.length;i+=8192)s+=String.fromCharCode.apply(null,uu.subarray(i,i+8192));return btoa(s);};
      const frame=()=>{const B=R3B.bones;for(let i=0;i<B.length;i++){const q=B[i].quaternion;q16[i*4]=Math.round(q.x*32767);q16[i*4+1]=Math.round(q.y*32767);q16[i*4+2]=Math.round(q.z*32767);q16[i*4+3]=Math.round(q.w*32767);}
        const C=window.__CL||[[0,0,0],[0,-1,0],[0,0,1],[1,0,0],[0,0,0]],h=B[0].position;
        return{q:b64(q16),h:[+h.x.toFixed(2),+h.y.toFixed(2),+h.z.toFixed(2)],c:[...L(C[4]),...L(C[0]),...Ld(C[1]),...Ld(C[2]),...Ld(C[3])].map(v=>+v.toFixed(3))};};
      const ga={x:ball.x,y:ball.y,aim};G.golferAt=ga;G.aiTurn=false;
      const pose=()=>{R3R.tPrev=T;window.__CL=null;r3Golfer(ga);return frame();};
      const setClub=(ci,type)=>{G.clubIdx=ci;G.swingClub=ci;const putt=ci===PUTTER;G.stype=putt?'full':type;G.swingType=putt?'putt':type;};
      const rigOf=ci=>(ci===PUTTER?'putt':'drive')+'|'+CLUBS[ci].id;
      // reactions: the stroke's finish held, then the reaction (R3R.post) at its own clock
      const DR=CI('1W'),PT=PUTTER;
      const after={[DR]:Object.keys(R3_REACT).filter(k=>k!=='puttwin'&&k!=='puttwin2'),[PT]:['puttwin','puttwin2','slump','thinkshake','angry','samba','robot','uprock','freeze','break90','runman','fistpump','nod']};
      for(const ci of [DR,PT]){setClub(ci,'full');
        for(const kind of after[ci]){const r=R3_REACT[kind];if(!r||!R3B.clips[r.clip])continue;
          G.state='holed';G.followT=9;G.swingBack=1;G.launchAt=ci===PT?PUTT_IMPACT:IMPACT_T;G.twirl=kind==='twirl';R3B.bsp=null;R3R.on=false;
          R3R.post={on:true,t:0,E:null,aim,r,kind};const fr=[];const n=Math.ceil(r.dur*${FPS})+1;
          for(let i=0;i<n;i++){R3R.post.on=true;R3R.post.t=i/${FPS};fr.push(pose());}
          out.react.push({kind,rig:rigOf(ci),dur:r.dur,dist:r.dist,ly:r.ly,face:!!r.face,travel:!!r.travel,cams:r.cams||null,frames:fr});}
        R3R.post={on:false,t:0,E:null};G.twirl=false;}
      // routines: built as the game builds them (r3RoutineBuild), posed at their own clock
      const S_=ci=>{const putt=ci===PT,ck=putt?'putt':'drive',Lm=putt?R3B_PUTT_L:clubLen(ci)*.9;return{ck,S:r3bClub(ck,Math.round(Lm*100/.94))};};
      const rnd=Math.random;
      for(const [kind,ci,pick] of [['tee',DR,0],['p3',CI('7I'),0],['preputt',PT,.1],['preputt2',PT,.9]]){
        setClub(ci,'full');G.state='aim';G.followT=0;R3B.bsp=null;R3R.post={on:false,t:0,E:null};
        const {ck,S}=S_(ci);Math.random=()=>pick;const B=r3RoutineBuild(kind==='preputt'||kind==='preputt2'?'putt':kind,S,ck);Math.random=rnd;
        Object.assign(R3R,B,{on:true,t:0,seg:null,aim:G.aim,key:r3RoutineKey()});
        const fr=[];const n=Math.floor(B.dur*${FPS});
        for(let i=0;i<n;i++){R3R.on=true;R3R.t=i/${FPS};R3R.aim=G.aim;R3R.key=r3RoutineKey();fr.push(pose());}
        R3R.on=false;
        out.routine.push({kind,rig:rigOf(ci),dur:B.dur,segs:B.segs.map(s=>({at:+s.at.toFixed(3),cam:s.cam,clip:s.clip})),frames:fr});}
      // the breath: which bones turn, about which local axes (r3bBreathe)
      const I=R3B.idx,ax=(k,v)=>Array.from(r3bAx(k,v));
      out.breathe={spine:I.Spine,spine1:I.Spine1,spine2:I.Spine2,neck:I.Neck,a1:ax(I.Spine1,[1,0,0]),a2:ax(I.Spine2,[1,0,0]),an:ax(I.Neck,[1,0,0]),as:ax(I.Spine,[0,1,0])};
      G.state='aim';prepareShot();
      return JSON.stringify(out);})()`);
    fs.writeFileSync(path.join(OUT, id + '_life.json'), life);
    const S = JSON.parse(life);
    console.log(id, 'reactions', S.react.length, S.react.map(r => r.kind + '/' + r.rig.split('|')[1] + ':' + r.frames.length).join(' '));
    console.log('  routines', S.routine.map(r => r.kind + ':' + r.frames.length + ' [' + r.segs.map(s => s.cam).join(',') + ']').join(' '), 'MB', (life.length / 1e6).toFixed(1));
  }
  console.log('errors', g.errs.slice(0, 5));
  await g.close();
})();
