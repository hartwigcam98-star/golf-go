/* The far trees' picture atlas for the app: Resources/trees/imp.png (r3tImpBake: 8 x 8 cells of 224 px, 2 a species in R3T_SP order).
   Run it whenever a species is added to R3T_SP: export_far.js never replaces the file, so a new species' distant trees would be blank.
   (Dec 29 2026: The Ranch's stonepine had been missing.) It ships in the app, not in the course downloads: needs a new app build.
   node export_atlas.js <site> [a course id]   -> prints which cells changed */
const fs=require('fs'),path=require('path'),boot=require('./boot.js');
(async()=>{const SITE=path.resolve(process.argv[2]||'.'),CID=process.argv[3]||'troy';process.env.GGCOURSE=CID;const g=await boot(SITE);
const r=JSON.parse(await g.ev(`(()=>{G.mode='practice';setCourse('${CID}',false);startHole(0);r3tImpBake();const I=r3tImpInfo(),rt=I.rt,w=rt.width,h=rt.height,px=new Uint8Array(w*h*4);R3.renderer.readRenderTargetPixels(rt,0,0,w,h,px);let s='';for(let i=0;i<px.length;i+=30000)s+=String.fromCharCode.apply(null,px.subarray(i,i+30000));return JSON.stringify({w,h,n:I.cells.length,b:btoa(s)})})()`));
if(r.n>=64)console.log('WARNING: the atlas is full (64 cells)');
const out=path.join(SITE,'unity/Assets/Resources/trees/imp.raw');fs.writeFileSync(out,Buffer.from(r.b,'base64'));
// top row of the picture = the atlas's last row (GL order)
console.log(require('child_process').execFileSync('python3',['-c',`
import sys,numpy as np;from PIL import Image
f,w,h=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]);n=np.fromfile(f,np.uint8).reshape(h,w,4)[::-1];p=f[:-4]+'.png';o=np.array(Image.open(p).convert('RGBA'));c=224
print('cells changed (from the bottom left):',[k for k in range(64) if np.abs(o[h-(k//8+1)*c:h-(k//8)*c,k%8*c:(k%8+1)*c].astype(int)-n[h-(k//8+1)*c:h-(k//8)*c,k%8*c:(k%8+1)*c]).mean()>.5])
Image.fromarray(n).save(p,optimize=True)`,out,String(r.w),String(r.h)]).toString().trim());fs.unlinkSync(out);console.log('cells used',r.n,'errs',g.errs);await g.close();})().catch(e=>{console.log('ERR',e.message.slice(0,300));process.exit(1);});
