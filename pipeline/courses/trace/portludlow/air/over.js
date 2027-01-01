// straight-down pictures of each hole, tee at the bottom, with where known points land on the picture
process.env.GGCOURSE='portludlow';const fs=require('fs');const boot=require('/home/claude/golf-go/unity/SimTests/recorder/boot.js');
const S=process.argv[2],HS=process.argv[3].split(',').map(Number),W=+(process.env.VW||560),Hh=+(process.env.VH||1000);
(async()=>{const B=await boot(process.env.SITE||'/home/claude/golf-go');await B.page.setViewportSize({width:W,height:Hh});
await B.ev(`(()=>{setCourse('portludlow',false);0})()`);await new Promise(r=>setTimeout(r,2500));
await B.page.addStyleTag({content:'body *{visibility:hidden!important}#gl{visibility:visible!important}'});
for(const h of HS){const info=await B.ev(`(()=>{startHole(${h-1});$('introM').hidden=true;try{R3R.on=false}catch(e){}prepareShot();try{R3R.on=false}catch(e){}
 const h=G.hole,L=h.line,a=L[0],z=h.pin,l=hyp(z[0]-a[0],z[1]-a[1]),u=[(z[0]-a[0])/l,(z[1]-a[1])/l],r=[-u[1],u[0]];
 let s0=1e9,s1=-1e9,t0=1e9,t1=-1e9;const add=p=>{const x=p[0]-a[0],y=p[1]-a[1],s=x*u[0]+y*u[1],t=x*r[0]+y*r[1];s0=Math.min(s0,s);s1=Math.max(s1,s);t0=Math.min(t0,t);t1=Math.max(t1,t)};for(const p of L)add(p);for(const p of h.green.pts)add(p);
 const need=Math.max((s1-s0)+80,((t1-t0)+90)*${Hh}/${W}),c=[a[0]+u[0]*(s0+s1)/2+r[0]*(t0+t1)/2,a[1]+u[1]*(s0+s1)/2+r[1]*(t0+t1)/2];
 const Y=need*2.2,g=hAt(c[0],c[1]);window.__ct=window.__ct||camTarget;window.__z=window.__z||1;window.__mk=(zm)=>{camTarget=()=>({E:[c[0]-u[0]*.5,g+Y,c[1]-u[1]*.5],L:[c[0],g,c[1]],cut:true,zoom:zm})};__mk(1);
 stepCam(0);render();const sh=(V.cy-${Hh}/2)*-1*need/${Hh};c[0]+=u[0]*sh;c[1]+=u[1]*sh;const q=V.f;const want=${Hh}/need*Y;__mk(want/q);stepCam(0);render();
 const pts=[];for(let i=-4;i<=4;i++)for(let j=-4;j<=4;j++){const x=c[0]+u[0]*need*i/9+r[0]*need*j/16,y=c[1]+u[1]*need*i/9+r[1]*need*j/16,p=proj(x,hAt(x,y),y);pts.push([x+h.T0[0],y+h.T0[1],p[0],p[1]])}
 return {h:${h},need,vf:V.f,want,pts,len:0,W,H}})()`);
 await B.page.clock.runFor(120);await new Promise(r=>setTimeout(r,300));await B.page.clock.runFor(60);await B.page.screenshot({path:S+'/over_'+h+'.png',timeout:200000});
 info.pts2=await B.ev(`(()=>{const h=G.hole;return [h.pin,h.line[0]].map(p=>[p[0]+h.T0[0],p[1]+h.T0[1],...proj(p[0],hAt(p[0],p[1]),p[1])])})()`);fs.writeFileSync(S+'/over_'+h+'.json',JSON.stringify(info));console.log('ok',h,Math.round(info.need),info.vf,info.want,JSON.stringify(info.pts2));}
console.log(B.errs.slice(0,3));await B.close();})().catch(e=>{console.error(e);process.exit(1)});
