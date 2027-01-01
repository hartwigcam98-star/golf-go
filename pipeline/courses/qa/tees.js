// tee-eye views: node tees.js key "[[hole,back,height,aimFrac],...]" outdir [port]
const { chromium } = require('playwright');const [,,key,L,OUT,port]=process.argv;
(async()=>{const b=await chromium.launch({args:['--enable-unsafe-swiftshader','--use-angle=swiftshader','--ignore-gpu-blocklist']});
 const p=await b.newPage({viewport:{width:640,height:900}});const errs=[];p.on('pageerror',e=>errs.push(e.message));await p.route(u=>!u.href.startsWith('http://localhost'),r=>r.abort());
 await p.addInitScript(()=>{window.__noPerf=1;try{localStorage.setItem('golf-news-seen','zzzz');localStorage.setItem('golf-gfx','high');}catch(e){}});
 await p.goto(`http://localhost:${port||8766}/index.html`,{waitUntil:'domcontentloaded',timeout:240000});await p.waitForTimeout(8000);
 await p.addStyleTag({content:'#game *{visibility:hidden!important} #game canvas{visibility:visible!important} #game #c{visibility:hidden!important} .modal{display:none!important}'});
 for(const [n,back,ht,fr,name] of JSON.parse(L)){
  const i=await p.evaluate(([c,n,back,ht,fr])=>window.__ev(`(()=>{document.getElementById('menuM').hidden=true;G.paused=false;if(CUR.id!=='${c}')setCourse('${c}',false);startHole(${n-1});const tb=document.getElementById('teeBtn');if(tb)tb.click();
   const h=G.hole,T=h.line[0],P=h.line.length>2?h.line[1]:h.pin,l=Math.hypot(P[0]-T[0],P[1]-T[1]),ux=(P[0]-T[0])/l,uy=(P[1]-T[1])/l,ex=T[0]-ux*${back},ey=T[1]-uy*${back},f=${fr};
   window.__camOv={E:[ex,Math.max(hAt(ex,ey),hAt(T[0],T[1]))+${ht},ey],L:[T[0]+ux*l*f,hAt(T[0]+ux*l*f,T[1]+uy*l*f)+3,T[1]+uy*l*f]};
   const s={};for(const t of h.allTrees||[])s[t.sp]=(s[t.sp]||0)+1;return JSON.stringify({n:${n},near:(h.allTrees||[]).length,far:(h.farTrees||[]).length,s});})()`),[key,n,back,ht,fr]);console.log(i);
  await p.waitForTimeout(9000);const cy=await p.evaluate(()=>window.__ev('V.cy'));await p.screenshot({path:`${OUT}/tee_${name||n}.png`,clip:{x:0,y:Math.max(0,cy-200),width:640,height:400},timeout:400000});}
 console.log('errors',JSON.stringify(errs.slice(0,5)));await b.close();})();
