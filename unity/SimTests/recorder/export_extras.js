// small per-course facts for Unity, added to each Resources/<id>/tips.json: node export_extras.js <site>
//   yards  each hole's length from the tees Unity plays (holeLen: the pause scorecard's Yds row, the hole picker)
//   amb    the course's sound region (sound.js ambReg): north (chickadee, robin, loon), south (mockingbird, cicadas), desert (quail, wren)
//   cover  the woods' floor (terrain-texture.js coverRegion): 0 desert, 1 pine straw, 2 leaves, 3 barrens, 4 bare dirt (the dirt lie's name)
//   desert the native area is desert, not fescue (lieNm)
const fs=require('fs'),path=require('path'),boot=require('./boot.js');
(async()=>{const SITE=process.argv[2],R=path.join(SITE,'unity/Assets/Resources');
  const ids=JSON.parse(fs.readFileSync(path.join(R,'courses.json'),'utf8')).courses.map(c=>c.id);
  const g=await boot(SITE);let n=0;
  for(const id of ids){
    const j=JSON.parse(await g.ev(`(()=>{setCourse('${id}',false);return JSON.stringify({id:CUR.id,yards:TB.map((_,i)=>holeLen(i)),amb:ambReg(),cover:coverRegion(),desert:CUR.scen==='desert'});})()`));
    if(j.id!==id||!j.yards.every(v=>v>0)){console.log('skipped',id,JSON.stringify(j).slice(0,120));continue;}
    const f=path.join(R,id,'tips.json'),t=JSON.parse(fs.readFileSync(f,'utf8'));Object.assign(t,{yards:j.yards,amb:j.amb,cover:j.cover,desert:j.desert});fs.writeFileSync(f,JSON.stringify(t));n++;
    if(n<4||j.amb!=='north')console.log(id,j.amb,j.cover,j.desert,j.yards.slice(0,4).join(' '));}
  console.log(n,'of',ids.length);await g.close();})();
