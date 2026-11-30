// the three sets of tees for Unity, added to each Resources/<id>/tips.json as "teeSets": node export_tees.js <site>
//   [{n: the set's name (teeNameOf), c: its marker colour (TEE_MK), y: the course's yards from it (teeYards),
//     h: per hole dx, dy, yards (flat): where its tee is, from the back tee Unity's hole is built round (the hole's own yards and
//        frame: teeSpotsOf, holeLineOf), and the hole's length from it}], back set first
const fs=require('fs'),path=require('path'),boot=require('./boot.js');
(async()=>{const SITE=process.argv[2],R=path.join(SITE,'unity/Assets/Resources');
  const ids=JSON.parse(fs.readFileSync(path.join(R,'courses.json'),'utf8')).courses.map(c=>c.id);
  const g=await boot(SITE);let n=0;
  for(const id of ids){
    const j=JSON.parse(await g.ev(`(()=>{setCourse('${id}',false);const K=CUR,out=[];
      for(const t of[0,1,2]){const h=[];for(let i=0;i<K.course.holes.length;i++){const L0=holeLineOf(K,i,0),L=holeLineOf(K,i,t);let s=0;for(let k=1;k<L.length;k++)s+=hyp(L[k][0]-L[k-1][0],L[k][1]-L[k-1][1]);
          h.push(Math.round((L[0][0]-L0[0][0])*100)/100,Math.round((L[0][1]-L0[0][1])*100)/100,Math.round(s));}
        out.push({n:teeNameOf(K,t),c:TEE_MK(t,K),y:teeYards(K,t),h});}
      return JSON.stringify({id:CUR.id,tees:out});})()`));
    if(j.id!==id){console.log('skipped',id);continue;}
    const f=path.join(R,id,'tips.json');if(!fs.existsSync(f)){console.log('no tips',id);continue;}const t=JSON.parse(fs.readFileSync(f,'utf8'));t.teeSets=j.tees;fs.writeFileSync(f,JSON.stringify(t));n++;
    if(n<4)console.log(id,j.tees.map(x=>x.n+' '+x.y).join(' | '),JSON.stringify(j.tees[2].h.slice(0,6)));}
  console.log(n,'of',ids.length);await g.close();})();
