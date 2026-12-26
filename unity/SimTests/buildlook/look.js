/* Building materials, shared by the preview and (ported line for line) the app: which surface is what, worked out from the mesh itself.
   mat: 0 as before, 1 siding, 2 shingles, 3 stone, 4 board and batten, 5 glass, 6 painted trim; -1 = not drawn (the old modelled siding lines) */
function classify(P,N,C,n){const T=n/3,mat=new Int8Array(T),top=new Float32Array(T),bot=new Float32Array(T);
  const alt=new Float32Array(T),up=new Uint8Array(T),sm=new Uint8Array(T),ny=new Float32Array(T),cx=new Float32Array(T),cz=new Float32Array(T),y0=new Float32Array(T),y1=new Float32Array(T),hz=new Float32Array(T),ar=new Float32Array(T),K=new Float32Array(T*3),lum=new Float32Array(T);
  for(let t=0;t<T;t++){const o=t*9,ax=P[o+3]-P[o],ay=P[o+4]-P[o+1],az=P[o+5]-P[o+2],bx=P[o+6]-P[o],by=P[o+7]-P[o+1],bz=P[o+8]-P[o+2],ex=bx-ax,ey=by-ay,ez=bz-az;
    let gx=ay*bz-az*by,gy=az*bx-ax*bz,gz=ax*by-ay*bx;const g=Math.hypot(gx,gy,gz)||1e-9;gx/=g;gy/=g;gz/=g;
    const la=Math.hypot(ax,ay,az),lb=Math.hypot(bx,by,bz),le=Math.hypot(ex,ey,ez),lm=Math.max(la,lb,le);ar[t]=g/2;alt[t]=g/Math.max(lm,1e-6);ny[t]=Math.abs(gy);
    hz[t]=Math.abs(la===lm?ay:lb===lm?by:ey)/Math.max(lm,1e-6);
    sm[t]=Math.abs(gx*N[o]+gy*N[o+1]+gz*N[o+2])>.9?1:0;up[t]=sm[t]&&ny[t]<.12?1:0;
    cx[t]=(P[o]+P[o+3]+P[o+6])/3;cz[t]=(P[o+2]+P[o+5]+P[o+8])/3;y0[t]=Math.min(P[o+1],P[o+4],P[o+7]);y1[t]=Math.max(P[o+1],P[o+4],P[o+7]);
    const r=C[o]+C[o+3]+C[o+6],gg=C[o+1]+C[o+4]+C[o+7],b=C[o+2]+C[o+5]+C[o+8],s=r+gg+b+1e-6;K[t*3]=r/s;K[t*3+1]=gg/s;K[t*3+2]=b/s;lum[t]=s/9;}
  // glass first: dark, blue, upright
  for(let t=0;t<T;t++)if(up[t]&&lum[t]<.075&&K[t*3+2]>K[t*3]*1.45&&K[t*3+2]>K[t*3+1]*1.12&&y1[t]-y0[t]<2.2)mat[t]=5;
  // walls: upright pieces of one colour standing at least 2.2 yd tall together, in 6-yd squares
  const S=6,cell=new Map(),key=(x,z)=>Math.floor(x/S)*100003+Math.floor(z/S);
  for(let t=0;t<T;t++){if(!up[t]||mat[t]||alt[t]<.7)continue;const k=key(cx[t],cz[t]);let L=cell.get(k);if(!L)cell.set(k,L=[]);
    let e=L.find(e=>Math.abs(e.r-K[t*3])<.014&&Math.abs(e.b-K[t*3+2])<.014);if(!e)L.push(e={r:K[t*3],b:K[t*3+2],lo:1e9,hi:-1e9,a:0,m:0});
    e.lo=Math.min(e.lo,y0[t]);e.hi=Math.max(e.hi,y1[t]);e.a+=ar[t];e.m=Math.max(e.m,lum[t]);}
  for(const L of cell.values())for(let i=L.length-1;i>=0;i--)if(L[i].hi-L[i].lo<2.2||L[i].a<3)L.splice(i,1);
  const near=(x,z,f,R=1)=>{const i=Math.floor(x/S),j=Math.floor(z/S);let b=null;for(let a=-R;a<=R;a++)for(let c=-R;c<=R;c++){const L=cell.get((i+a)*100003+j+c);if(L)for(const e of L)if(f(e)&&(!b||e.a>b.a))b=e;}return b;};
  // where the glass is, so a window's crossbars aren't taken for siding lines
  const gl=new Map(),gk=(x,z)=>Math.floor(x/2)*100003+Math.floor(z/2);for(let t=0;t<T;t++)if(mat[t]===5){const k=gk(cx[t],cz[t]);let L=gl.get(k);if(!L)gl.set(k,L=[]);L.push(t);}
  const byGlass=t=>{const i=Math.floor(cx[t]/2),j=Math.floor(cz[t]/2);for(let a=-1;a<2;a++)for(let c=-1;c<2;c++){const L=gl.get((i+a)*100003+j+c);if(L)for(const g of L)if(Math.hypot(cx[g]-cx[t],cz[g]-cz[t])<.8&&y0[t]>y0[g]-.2&&y1[t]<y1[g]+.2)return true;}return false;};
  const wl=new Array(T);
  for(let t=0;t<T;t++){const tol=.014+.0006/Math.max(lum[t],.01);
    if(mat[t]===5){if(!near(cx[t],cz[t],()=>true))mat[t]=0;continue;}
    if(up[t]){const e=near(cx[t],cz[t],e=>Math.abs(e.r-K[t*3])<tol&&Math.abs(e.b-K[t*3+2])<tol);
      if(e){if(alt[t]<.13){mat[t]=hz[t]<.05&&!byGlass(t)?-1:6;continue;}mat[t]=1;if(alt[t]>.3)wl[t]=e;top[t]=e.hi;bot[t]=e.lo;}
      else{const w=near(cx[t],cz[t],()=>true);if(w&&alt[t]>.25&&K[t*3]>K[t*3+2]*1.32&&K[t*3+1]<K[t*3]*.98&&y0[t]<w.lo+1.2&&lum[t]>.05){mat[t]=3;top[t]=y1[t]+2;bot[t]=w.lo;}else if(w)mat[t]=6;}}
    else if(sm[t]&&ny[t]>.2&&ny[t]<.997&&alt[t]>.25&&ar[t]>.12&&!(K[t*3+1]>K[t*3]*1.1&&K[t*3+1]>K[t*3+2]*1.25)){const w=near(cx[t],cz[t],()=>true);if(w&&y0[t]>w.lo+1.6)mat[t]=2;}}
  return {mat,top,bot,wl};}
/* the pictures: 4 tiles of 512 (siding, shingles, stone, board and batten); r g = bump direction, b = shade x2, a = how open the spot is */
const TILE=[1.76,2.56,2.4,1.92];
function textures(Z=512){const out=new Uint8Array(Z*Z*4*4);let s=1234567;const R=()=>(s=Math.imul(s^s>>>15,2246822519)+0x9e3779b9|0,((s^s>>>13)>>>0)/4294967296);
  const vn=(f,seed)=>{const G=new Float32Array(f*f);let q=seed;for(let i=0;i<f*f;i++){q=Math.imul(q^q>>>15,2246822519)+0x9e3779b9|0;G[i]=((q^q>>>13)>>>0)/4294967296;}return(u,v)=>{const x=u*f,y=v*f,i=Math.floor(x),j=Math.floor(y),a=x-i,b=y-j,k=t=>t*t*(3-2*t),g=(i,j)=>G[((j%f+f)%f)*f+((i%f+f)%f)];const A=k(a),B=k(b);return(g(i,j)*(1-A)+g(i+1,j)*A)*(1-B)+(g(i,j+1)*(1-A)+g(i+1,j+1)*A)*B;};};
  const n1=vn(8,11),n2=vn(32,22),n3=vn(128,33),n4=vn(256,44);
  const H=new Float32Array(Z*Z),A=new Float32Array(Z*Z),O=new Float32Array(Z*Z);
  const put=(l,sc)=>{for(let y=0;y<Z;y++)for(let x=0;x<Z;x++){const i=y*Z+x,dx=(H[y*Z+(x+1)%Z]-H[y*Z+(x+Z-1)%Z])*sc,dy=(H[((y+1)%Z)*Z+x]-H[((y+Z-1)%Z)*Z+x])*sc,q=1/Math.hypot(dx,dy,1),o=(l*Z*Z+i)*4;
      out[o]=Math.round((-dx*q*.5+.5)*255);out[o+1]=Math.round((-dy*q*.5+.5)*255);out[o+2]=Math.max(0,Math.min(255,Math.round(A[i]*127.5)));out[o+3]=Math.max(0,Math.min(255,Math.round(O[i]*255)));}};
  const F=f=>{for(let y=0;y<Z;y++)for(let x=0;x<Z;x++){const i=y*Z+x,r=f((x+.5)/Z,(y+.5)/Z);H[i]=r[0];A[i]=r[1];O[i]=r[2];}};
  const ss=(a,b,x)=>{x=Math.max(0,Math.min(1,(x-a)/(b-a)));return x*x*(3-2*x);};
  // lap siding: 11 boards; each leans out toward its bottom edge and throws a thin shadow on the one below
  {const B=11,jt=[...Array(B)].map(()=>R()),tn=[...Array(B*2)].map(()=>.955+R()*.09);F((u,v)=>{const b=Math.min(B-1,Math.floor(v*B)),f=v*B-b,d=Math.abs(((u-jt[b]+1.5)%1)-.5),j=ss(.0015,.0035,d),under=ss(1,.86,f),half=((u-jt[b]+1)%1)<.5?0:1;
    const gr=(n3(u*.25*4%1,v)*.5+n4(u,v)*.5-.5)*.05;return[(1-f)*3.4*j,(tn[b*2]*(1)+gr)*(.62+.38*under)*(.8+.2*j)*(half?1:1),.55+.45*under];});put(0,.42);}
  // shingles: 16 courses of tabs, each its own shade, thicker at the bottom edge
  {const B=16,cs=[];for(let b=0;b<B;b++){const e=[];let x=R()*.05;while(x<1){e.push([x,.74+R()*.5,R()]);x+=.055+R()*.075;}cs.push(e);}
    F((u,v)=>{const b=Math.min(B-1,Math.floor(v*B)),f=v*B-b,e=cs[b];let k=e.length-1;for(let i=0;i<e.length;i++)if(e[i][0]<=u)k=i;const x0=e[k][0],x1=k+1<e.length?e[k+1][0]:1+e[0][0],d=Math.min(Math.abs(u-x0),Math.abs(x1-u)),j=u<e[0][0]?1:ss(.001,.004,d),un=ss(1,.82,f),tk=e[k][2]*.5;
      const g=n4(u,v)*.6+n3(u,v)*.4;return[(1-f)*(2.6+tk*2)*(.4+.6*j)+g*.7,e[k][1]*(.86+g*.28)*(.55+.45*un)*(.72+.28*j)*(.94+.12*n1(u,v)),(.5+.5*un)*(.7+.3*j)];});put(1,.5);}
  // stone: coursed blocks of uneven length and height, rounded, light mortar
  {const hs=[];let y=0;while(y<1){let h=.075+R()*.07;if(1-y-h<.07)h=1-y;hs.push([y,h]);y+=h;}const cs=hs.map(()=>{const e=[];let x=R()*.1;while(x<1){e.push([x,.72+R()*.5,R()-.5,R()]);x+=.12+R()*.2;}if(e.length>1&&1+e[0][0]-e[e.length-1][0]<.1)e.pop();return e;});
    F((u,v)=>{let r=0;for(let i=0;i<hs.length;i++)if(hs[i][0]<=v)r=i;const e=cs[r];let k=e.length-1;for(let i=0;i<e.length;i++)if(e[i][0]<=u)k=i;let x0=e[k][0],x1=k+1<e.length?e[k+1][0]:1+e[0][0],uu=u;if(u<e[0][0]){uu=u+1;}
      const w=(n2(u,v)-.5)*.008,d=Math.min(uu-x0,x1-uu,v-hs[r][0],hs[r][0]+hs[r][1]-v)+w,m=ss(.004,.011,d),rd=ss(.004,.03,d),g=n3(u,v)*.6+n2(u,v)*.4;
      return[rd*4.5+g*2.2*m,(e[k][1]*(.82+g*.36))*m+(.98+g*.1)*(1-m),.5+.5*m];});put(2,.4);}
  // board and batten: 5 boards with a raised strip over each joint
  {const B=5,tn=[...Array(B)].map(()=>.95+R()*.1);F((u,v)=>{const b=Math.floor(u*B),f=u*B-b,d=Math.abs(f-.5),bt=ss(.085,.07,d),sh=ss(.075,.14,d);const gr=(n4(u,v)*.5+n3(u,v)*.5-.5)*.06;return[bt*3,(bt?1.03:tn[b])*(1+gr)*(bt>0?1:.78+.22*sh),bt>0?1:.6+.4*sh];});put(3,.5);}
  return out;}
/* the shading, as GLSL (the app's shader is the same in HLSL) */
const HEAD=`flat varying float vBm;varying vec2 vBw;varying vec3 vBn;uniform lowp sampler2DArray blT;uniform float blOn;vec4 blS;vec3 blTt,blBb;
  vec3 blSky(vec3 r){vec3 s=skyFull(normalize(vec3(r.x,max(r.y,.03)+.05,r.z)),0.);float tr=.045+.05*texture(noiseT,vec2(atan(r.z,r.x)*.9,.3)).r;   // the trees across the way, then sky
    vec3 g=mix(vec3(.15,.17,.10),vec3(.05,.065,.045),smoothstep(-.3,-.16,r.y));return mix(g,s,smoothstep(tr-.04,tr+.04,r.y+.17));}`;
const COLOR=`{int m=int(vBm+.5);blS=vec4(.5,.5,.5,1.);vec3 n=normalize(vBn);if(!gl_FrontFacing)n=n;blTt=normalize(vec3(n.z,0.,-n.x)+vec3(1e-5,0.,0.));blBb=normalize(cross(n,blTt));if(blBb.y<0.)blBb=-blBb;
  if(blOn>.5&&m>=1&&m<=4){float s=m==1?1.76:m==2?2.56:m==3?2.4:1.92;vec2 uv=vec2(dot(r3wp,blTt),dot(r3wp,blBb))/s;blS=texture(blT,vec3(uv,float(m-1)));
    float big=.93+.14*texture(noiseT,uv*.13).r;diffuseColor.rgb*=blS.b*2.*big;if(m==3)diffuseColor.rgb*=.74;}
  if(blOn>.5&&(m==1||m==3||m==4)){float dt=vBw.x-r3wp.y,db=r3wp.y-vBw.y;   // shade under the eave, damp and dust at the foot
    diffuseColor.rgb*=(1.-.42*exp(-max(dt,0.)/.42))*(1.-.3*exp(-max(db,0.)/.55));}
  if(blOn>.5&&m==5)diffuseColor.rgb*=.55;}`;
const NORMAL=`if(blOn>.5&&vBm>.5&&vBm<4.5){vec2 q=(blS.rg*2.-1.);vec3 n=normalize(vBn);float z=sqrt(max(1.-dot(q,q),.05));normal=normalize((viewMatrix*vec4(normalize(blTt*q.x+blBb*q.y+n*z),0.)).xyz);}`;
const ROUGH=`if(blOn>.5){roughnessFactor=vBm<.5?roughnessFactor:vBm<1.5?.62:vBm<2.5?.95:vBm<3.5?.9:vBm<4.5?.65:vBm<5.5?.9:.5;}`;
const OUT=`if(blOn>.5&&vBm>4.5&&vBm<5.5){vec3 n=normalize(vBn),v=normalize(r3wp-cameraPosition);if(dot(n,v)>0.)n=-n;
    vec2 pq=vec2(dot(r3wp,blTt),r3wp.y);vec2 w=vec2(texture(noiseT,pq*.045).r,texture(noiseT,pq*.045+.37).g)-.5;n=normalize(n+(blTt*w.x+vec3(0.,1.,0.)*w.y)*.09);   // old glass isn't perfectly flat
    vec3 r=reflect(v,n);float f=.3+.7*pow(1.-max(dot(-v,n),0.),4.);outgoingLight=mix(outgoingLight,blSky(r)*.95,f);}`;
if(typeof module!=='undefined')module.exports={classify,textures,TILE,HEAD,COLOR,NORMAL,ROUGH,OUT};
