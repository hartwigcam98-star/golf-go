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
(async()=>{const want=(process.argv[2]||'a,b,c,h1').split(','),mode=process.argv[3]||'after';const g=await boot();if(mode==='after')await g.ev('window.GG_HOUSE2=1');
 const V={};await g.start('troy',17);const c={x:357.273,y:-475.42,g:4.104};const u=[-.79,.61];
 V.a=[[c.x-49,c.g+9,c.y+38],[c.x,c.g+2.5,c.y]];V.b=[[c.x-27,c.g+3.4,c.y+21],[c.x+4,c.g+2.6,c.y+6]];V.c=[[c.x-34,c.g+3,c.y-22],[c.x+2,c.g+3,c.y+2]];
 const done={};
 const go=async(hole,names)=>{if(!names.some(n=>want.includes(n)))return;if(hole!==17)await g.start('troy',hole);if(mode==='after')console.log('hole',hole+1,JSON.stringify(await g.ev(APPLY)));
   for(const n of names)if(want.includes(n)){const v=V[n]();await g.cam(v[0],v[1]);await g.p.waitForTimeout(9000);await g.p.screenshot({path:'out/'+mode+'_'+n+'.png',timeout:300000});}};
 for(const k of ['a','b','c']){const v=V[k];V[k]=()=>v;}
 V.h3=()=>[[22,5,-60],[43,3,-72]];V.d=()=>[[c.x+52,c.g+6,c.y+30],[c.x+8,c.g+3,c.y]];V.h4=()=>[[33,2.4,-52],[44,2.2,-71]];V.h1=()=>[[60,6,-46],[43,3.2,-72]];V.h2=()=>[[20,8,-20],[45,3,-80]];
 if(mode==='before'&&!process.env.HOUSES);if(mode==='after')await g.ev('1');
 await go(17,['a','b','c','d']);await go(0,['h1','h2','h3','h4']);
 console.log('errs',g.errs.slice(0,2));await g.close();})();
