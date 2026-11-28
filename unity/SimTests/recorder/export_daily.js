// the daily round's schedule for Unity, from the web game's own dailyCourse (daily-round.js): node export_daily.js <site> [days ahead]
//   Resources/daily.json  {from, days:[course id per day from DAILY_START], made}: the same course for everyone each day, web or app.
// The web's rotation only changes future days when a course is added (DAILY_POOL's "first day" rule), so the file is remade by
// .github/workflows/daily-schedule.yml whenever the web's daily code or course list changes; the app also fetches the newest copy.
const fs=require('fs'),path=require('path'),boot=require('./boot.js');
(async()=>{const SITE=process.argv[2],AHEAD=+(process.argv[3]||500);
  const g=await boot(SITE);
  const out=JSON.parse(await g.ev(`(()=>{const from=DAILY_START,n0=dailyNum(from),n1=${Math.round(Date.now()/864e5)}+${AHEAD};const days=[];
    for(let n=n0;n<=n1;n++)days.push(dailyCourse(new Date(n*864e5).toISOString().slice(0,10)));
    return JSON.stringify({from,days});})()`));
  out.made=new Date().toISOString().slice(0,10);
  const f=path.join(SITE,'unity/Assets/Resources/daily.json');fs.writeFileSync(f,JSON.stringify(out));
  console.log(out.days.length,'days from',out.from,'· today (UTC)',out.days[Math.floor(Date.now()/864e5)-Math.round(Date.parse(out.from)/864e5)]);await g.close();})();
