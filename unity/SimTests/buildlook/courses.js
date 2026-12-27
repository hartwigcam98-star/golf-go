const boot=require('./boot2.js'),fs=require('fs');const src=fs.readFileSync('look.js','utf8').replace(/if\(typeof module[^\n]*\n?/,'');
const APPLY=`(()=>{${src}
 const m=R3.trees,g=m.geometry,a=g.attributes,n=a.position.count,P=new Float32Array(n*3),N=new Float32Array(n*3),C=new Float32Array(n*3);
 for(let k=0;k<n;k++){P[k*3]=a.position.getX(k);P[k*3+1]=a.position.getY(k);P[k*3+2]=a.position.getZ(k);N[k*3]=a.normal.getX(k);N[k*3+1]=a.normal.getY(k);N[k*3+2]=a.normal.getZ(k);C[k*3]=a.color.getX(k);C[k*3+1]=a.color.getY(k);C[k*3+2]=a.color.getZ(k);}
 const t0=performance.now(),R=classify(P,N,C,n),ms=performance.now()-t0,T=n/3,cnt={};
 const p=[],q=[],c=[],b=[],w=[];for(let t=0;t<T;t++){const mt=R.mat[t];cnt[mt]=(cnt[mt]||0)+1;if(mt<0)continue;const e=R.wl[t];
   for(let k=t*3;k<t*3+3;k++){p.push(P[k*3],P[k*3+1],P[k*3+2]);q.push(N[k*3],N[k*3+1],N[k*3+2]);let s=1;
     if(e){const l=(C[k*3]+C[k*3+1]+C[k*3+2])/3;s=(e.m*.84*.72+l*.28*.9)/Math.max(l,1e-4);s=Math.min(s,8);}   // the wall's own colour, most of the blotchy old baked shade taken out
     c.push(C[k*3]*s,C[k*3+1]*s,C[k*3+2]*s);b.push(mt);w.push(R.top[t],R.bot[t]);}}
 const G2=new THREE.BufferGeometry();G2.setAttribute('position',new THREE.Float32BufferAttribute(p,3));G2.setAttribute('normal',new THREE.Float32BufferAttribute(q,3));G2.setAttribute('color',new THREE.Float32BufferAttribute(c,3));G2.setAttribute('bm',new THREE.Float32BufferAttribute(b,1));G2.setAttribute('bw',new THREE.Float32BufferAttribute(w,2));
 const tx=new THREE.DataArrayTexture(textures(512),512,512,4);tx.format=THREE.RGBAFormat;tx.type=THREE.UnsignedByteType;tx.wrapS=tx.wrapT=THREE.RepeatWrapping;tx.minFilter=THREE.LinearMipmapLinearFilter;tx.magFilter=THREE.LinearFilter;tx.generateMipmaps=true;tx.anisotropy=8;tx.needsUpdate=true;
 const mt=r3Patch(new THREE.MeshStandardMaterial({vertexColors:true,roughness:.85,metalness:0}),{fade:true}),old=mt.onBeforeCompile;
 mt.customProgramCacheKey=()=>'bl'+${Date.now()};mt.onBeforeCompile=sh=>{old(sh);sh.uniforms.blT={value:tx};sh.uniforms.blOn={value:1};
   sh.vertexShader=sh.vertexShader.replace('#include <common>','#include <common>\\nattribute float bm;attribute vec2 bw;flat varying float vBm;varying vec2 vBw;varying vec3 vBn;').replace('#include <begin_vertex>','#include <begin_vertex>\\nvBm=bm;vBw=bw;vBn=normal;');
   let f=sh.fragmentShader;const i=f.indexOf('void main()');f=f.slice(0,i)+HEAD+'\\n'+f.slice(i);
   f=f.replace('#include <color_fragment>','#include <color_fragment>\\n'+COLOR).replace('#include <roughnessmap_fragment>','#include <roughnessmap_fragment>\\n'+ROUGH).replace('#include <normal_fragment_maps>','#include <normal_fragment_maps>\\n'+NORMAL).replace('#include <opaque_fragment>',OUT+'\\n#include <opaque_fragment>');sh.fragmentShader=f;};
 window.__old=window.__old||{g:m.geometry,m:m.material};m.geometry=G2;m.material=mt;R3.shcKey=null;return {ms:Math.round(ms),n,after:p.length/3,cnt,sky:/skyFull/.test(R3_FRAG_HEAD),noise:/noiseT/.test(R3_FRAG_HEAD)};})()`;
// before / after pictures of any courses' clubhouses: node courses.js <course,course...> <out folder>
(async()=>{const ids=process.argv[2].split(','),out=process.argv[3];fs.mkdirSync(out,{recursive:true});const g=await boot(760,560);
 for(const cid of ids){try{const r=await g.ev(`(()=>{try{$('menuM').hidden=true;}catch(e){}G.paused=false;setCourse('${cid}',false);
    let best=null;for(let i=0;i<TB.length;i++){const h=buildHole(TB[i],i);for(const q of (h.buildings||[]))if(q.club){
      const L=h.line||[];let md=1e9,mp=null;for(let k=0;k+1<L.length;k++){const a=L[k],b=L[k+1],dx=b[0]-a[0],dy=b[1]-a[1],l2=dx*dx+dy*dy||1;let t=((q.x-a[0])*dx+(q.y-a[1])*dy)/l2;t=Math.max(0,Math.min(1,t));const px=a[0]+dx*t,py=a[1]+dy*t,d=Math.hypot(q.x-px,q.y-py);if(d<md){md=d;mp=[px,py];}}
      if(!best||q.area>best.area*1.3||(q.area>best.area*.77&&md<best.md))best={i,area:q.area,md,mp,x:q.x+h.T0[0],y:q.y+h.T0[1]};}}
    if(!best)return {none:true};window.__best=best;startHole(best.i);return best;})()`);
   if(r.none){console.log(cid,'no clubhouse');continue;}await g.start(cid,r.i);const c=await g.ev(`(()=>{const h=G.hole,B=window.__best,T0=h.T0;const q=(h.buildings||[]).filter(q=>q.club).sort((a,b)=>Math.hypot(a.x+T0[0]-B.x,a.y+T0[1]-B.y)-Math.hypot(b.x+T0[0]-B.x,b.y+T0[1]-B.y))[0];
    let ux=B.mp[0]-T0[0]-q.x,uy=B.mp[1]-T0[1]-q.y;const ul=Math.hypot(ux,uy)||1;ux/=ul;uy/=ul;
    const bb=q.bb,sz=Math.max(bb[2]-bb[0],bb[3]-bb[1]),a0=Math.atan2(uy,ux),TR=(h.trees||[]),BS=(h.buildings||[]);let best=null;
    for(const da of [0,20,-20,40,-40,60,-60,90,-90,135,-135,180])for(const dm of [1,1.25,.8,1.5]){const d=Math.max(36,Math.min(100,sz*dm*.95)),a=a0+da*Math.PI/180,ex=q.x+Math.cos(a)*d,ey=q.y+Math.sin(a)*d;
      if(BS.some(b=>inPoly(b,ex,ey)))continue;let pen=0;const sx=q.x-ex,sy=q.y-ey,sl=Math.hypot(sx,sy);
      for(const t of TR){const tx=t.x-ex,ty=t.y-ey,pr=(tx*sx+ty*sy)/sl;if(pr<-3||pr>sl-sz*.35)continue;const pd=Math.abs(tx*sy-ty*sx)/sl;const rr=(t.r||3)+1.2;if(pd<rr)pen+=pr<15?3:1;}
      for(let k=1;k<12;k++){const f=k/12*.7,px=ex+sx*f,py=ey+sy*f;if(BS.some(b=>b!==q&&inPoly(b,px,py)))pen+=3;}
      if(h.water&&h.water.some(w=>inPoly(w,ex,ey)))pen+=.5;const sc=pen*10+Math.abs(da)/30+Math.abs(dm-1)*2;if(!best||sc<best.sc)best={sc,ex,ey,d,pen,da};}
    const d=best.d,ex=best.ex,ey=best.ey,g0=hAt(q.x,q.y),ge=hAt(ex,ey);const eave=(q.rec&&q.rec[0])||4;
    return {E:[ex,Math.max(ge+1.7,g0+eave*.55)+d*.05,ey],L:[q.x,g0+eave*.6,q.y]};})()`);await g.cam(c.E,c.L);
   await g.p.waitForTimeout(5000);await g.p.screenshot({path:out+'/'+cid+'_0.jpg',type:'jpeg',quality:88,timeout:300000});
   const a=await g.ev(APPLY);console.log(cid,r.i+1,JSON.stringify(a));await g.cam(c.E,c.L);await g.p.waitForTimeout(5000);await g.p.screenshot({path:out+'/'+cid+'_1.jpg',type:'jpeg',quality:88,timeout:300000});
   await g.ev('(()=>{window.__old=null;return 1})()');}catch(e){console.log(cid,'ERR',String(e).slice(0,300));}}
 console.log('errs',g.errs.slice(0,3));await g.close();})();
