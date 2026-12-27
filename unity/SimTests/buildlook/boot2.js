const path=require('path');const {chromium}=require(process.env.PLAYWRIGHT_CORE||'playwright');
const {serve}=require(require('path').join(__dirname,'../../../tools/check/serve.js'));
module.exports=async(W=900,H=640)=>{const {srv,url}=await serve(path.join(__dirname,'../../..'));
 const b=await chromium.launch({executablePath:process.env.CHROME_PATH||undefined,args:['--no-sandbox','--enable-unsafe-swiftshader','--use-angle=swiftshader','--ignore-gpu-blocklist']});
 const p=await b.newPage({viewport:{width:W,height:H}});const errs=[];p.on('pageerror',e=>errs.push(e.message));p.on('console',m=>{if(m.type()==='error'&&!/ERR_FAILED/.test(m.text()))errs.push(m.text().slice(0,1500));});
 await p.route(u=>!u.href.startsWith(url),r=>r.abort());
 await p.addInitScript(()=>{window.__noPerf=1;try{localStorage.setItem('golf-news-seen','zzzz');localStorage.setItem('golf-gfx','high');}catch(e){}});
 await p.goto(url+'/index.html',{waitUntil:'domcontentloaded',timeout:240000});
 for(let k=0;k<120;k++){await p.waitForTimeout(500);if(await p.evaluate(()=>{try{return !!window.__ev('!!G.hole')}catch(e){return false}}))break;}
 await p.addStyleTag({content:'#game *{visibility:hidden!important} #game canvas{visibility:visible!important} #game #c{visibility:hidden!important} .modal{display:none!important}'});
 const ev=s=>p.evaluate(s=>window.__ev(s),s);
 await ev(`(()=>{const o=R3.U&&R3.U.r3fade;if(o)Object.defineProperty(o,'value',{get(){return 0},set(v){}});$('menuM').hidden=true;G.paused=false;return 1;})()`);
 const start=async(cid,hi)=>{await ev(`(()=>{setCourse('${cid}',false);G.mode='practice';startHole(${hi});return 1})()`);for(let t=0;t<60;t++){await p.waitForTimeout(1000);if(await ev('!!(G.hole&&G.hole.T0&&R3.trees)'))break;}await p.waitForTimeout(3000);};
 const cam=(E,L)=>ev(`(()=>{const E=${JSON.stringify(E)},Lk=${JSON.stringify(L)};$('introM').hidden=true;G.ball.x=E[0];G.ball.y=E[2];camTarget=()=>({E:[...E],L:[...Lk]});cam.E=[...E];cam.L=[...Lk];G.state='aim';return 1;})()`);
 return {p,ev,errs,start,cam,close:async()=>{await b.close();srv.close();}};};
