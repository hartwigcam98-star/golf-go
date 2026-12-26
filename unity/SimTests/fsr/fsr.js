// Runs the app's own FSR text (Assets/Shaders/GolfGoFsr.cginc) as WebGL2 on a picture: node fsr.js small.png W H out_prefix
// Writes <prefix>_fsr.png (EASU then RCAS) and <prefix>_plain.png (bilinear, what the app did before). Needs Chrome and Playwright.
const fs=require('fs'),path=require('path');const {chromium}=require(process.env.PW||'/usr/local/lib/python3.13/site-packages/playwright/driver/package');
const core=fs.readFileSync(path.join(__dirname,'../../Assets/Shaders/GolfGoFsr.cginc'),'utf8');
(async()=>{const b=await chromium.launch({executablePath:process.env.CHROME||'/usr/bin/google-chrome',args:['--no-sandbox','--enable-unsafe-swiftshader','--use-angle=swiftshader','--ignore-gpu-blocklist']});
const p=await b.newPage();const jobs=process.argv.slice(2);for(let a=0;a+3<jobs.length;a+=4){const [f,W,H,o]=jobs.slice(a,a+4);
 const r=await p.evaluate(async({src,W,H,core})=>{const im=new Image();im.src=src;await im.decode();const c=document.createElement('canvas');c.width=W;c.height=H;const g=c.getContext('webgl2',{preserveDrawingBuffer:true,antialias:false});
  const D='#version 300 es\nprecision highp float;precision highp int;precision highp sampler2D;\n#define float2 vec2\n#define float3 vec3\n#define float4 vec4\n#define int2 ivec2\n#define lerp mix\n#define saturate(x) clamp(x,0.,1.)\nuniform sampler2D T;uniform vec2 S,O;out vec4 o;\nvec3 fsrLoad(ivec2 p){return texelFetch(T,clamp(p,ivec2(0),ivec2(S)-1),0).rgb;}\nvec3 fsrLoad2(ivec2 p){return fsrLoad(p);}\n'+core;
  const sh=(t,s)=>{const x=g.createShader(t);g.shaderSource(x,s);g.compileShader(x);if(!g.getShaderParameter(x,g.COMPILE_STATUS))throw new Error(g.getShaderInfoLog(x));return x;};
  const pr=m=>{const q=g.createProgram();g.attachShader(q,sh(g.VERTEX_SHADER,'#version 300 es\nvoid main(){gl_Position=vec4(vec2(gl_VertexID==1?3:-1,gl_VertexID==2?3:-1),0,1);}'));g.attachShader(q,sh(g.FRAGMENT_SHADER,D+'void main(){vec2 uv=gl_FragCoord.xy/O;'+m+'}'));g.linkProgram(q);return q;};
  const E=pr('o=vec4(fsrEasu(uv*S-.5),1);'),R=pr('o=vec4(saturate(fsrRcas(ivec2(floor(uv*S)),.87)),1);'),P=pr('o=vec4(texture(T,vec2(uv.x,uv.y)).rgb,1);'),F=pr('o=vec4(texelFetch(T,ivec2(gl_FragCoord.xy),0).rgb,1);');
  const tex=(w,h,d)=>{const t=g.createTexture();g.bindTexture(g.TEXTURE_2D,t);d?g.texImage2D(g.TEXTURE_2D,0,g.RGBA8,g.RGBA,g.UNSIGNED_BYTE,d):g.texImage2D(g.TEXTURE_2D,0,g.RGBA8,w,h,0,g.RGBA,g.UNSIGNED_BYTE,null);for(const k of [g.TEXTURE_MIN_FILTER,g.TEXTURE_MAG_FILTER])g.texParameteri(g.TEXTURE_2D,k,g.LINEAR);for(const k of [g.TEXTURE_WRAP_S,g.TEXTURE_WRAP_T])g.texParameteri(g.TEXTURE_2D,k,g.CLAMP_TO_EDGE);return t;};
  g.pixelStorei(g.UNPACK_FLIP_Y_WEBGL,true);const t0=tex(0,0,im),t1=tex(W,H),fb=g.createFramebuffer();g.bindFramebuffer(g.FRAMEBUFFER,fb);g.framebufferTexture2D(g.FRAMEBUFFER,g.COLOR_ATTACHMENT0,g.TEXTURE_2D,t1,0);
  const draw=(q,t,sw,sh2,f)=>{g.bindFramebuffer(g.FRAMEBUFFER,f);g.viewport(0,0,W,H);g.useProgram(q);g.bindTexture(g.TEXTURE_2D,t);g.uniform2f(g.getUniformLocation(q,'S'),sw,sh2);g.uniform2f(g.getUniformLocation(q,'O'),W,H);g.drawArrays(g.TRIANGLES,0,3);};
  draw(E,t0,im.width,im.height,fb);draw(R,t1,W,H,null);const fsr=c.toDataURL();draw(P,t0,im.width,im.height,null);return {fsr,plain:c.toDataURL(),e:g.getError()};},
  {src:'data:image/png;base64,'+fs.readFileSync(f).toString('base64'),W:+W,H:+H,core});
 for(const k of ['fsr','plain'])fs.writeFileSync(o+'_'+k+'.png',Buffer.from(r[k].split(',')[1],'base64'));console.log(f,'gl error',r.e);}
await b.close();})().catch(e=>{console.error(e);process.exit(1);});
