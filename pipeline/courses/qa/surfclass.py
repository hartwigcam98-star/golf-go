"""Classify course surfaces from the state photos + survey, trained on the course's own OSM-mapped holes.
python3 qa/surfclass.py key runDir extraDir out.npz
Grid: course yards, 0.5 yd, over the course bbox. Classes: 0 rough, 1 fairway, 2 green, 3 bunker, 4 water, 5 tee, 6 trees."""
import sys,json,cv2,numpy as np
sys.path.insert(0,'/home/claude/golf/lidar2');from common import xf,SHIFT
from utm import fwd
from scipy.ndimage import uniform_filter
from sklearn.ensemble import RandomForestClassifier
key,R,X,out=sys.argv[1],sys.argv[2].rstrip('/')+'/',sys.argv[3].rstrip('/')+'/',sys.argv[4]
C=json.load(open(f'/home/claude/golf/auto/{key}/{key}_course.json'));E=json.load(open(f'/home/claude/golf/auto/{key}/{key}_edits.json'))
A,t=xf(key);Ai=np.linalg.inv(A);M=json.load(open(X+'mngeo.json'))
allp=np.concatenate([np.array(h['line']) for h in C['holes']]);x0,y0=allp.min(0)-60;x1,y1=allp.max(0)+60
res=float(__import__("os").environ.get("RES",1.0));GX,GY=np.meshgrid(np.arange(x0,x1,res),np.arange(y0,y1,res));ny,nx=GX.shape
L=np.stack([GX-t[0],GY-t[1]],-1)@Ai
feats=[];names=[]
for nm in ('fsa2023','fsa2025','fsa2021'):
    if nm not in M:continue
    im=cv2.imread(X+M[nm]['file']);W,S,Ee,N=M[nm]['ext'];h,w=im.shape[:2]
    ph=cv2.remap(im,((L[...,0]-W)/(Ee-W)*w).astype(np.float32),((N-L[...,1])/(N-S)*h).astype(np.float32),cv2.INTER_LINEAR).astype(np.float32)
    hsv=cv2.cvtColor(ph.astype(np.uint8),cv2.COLOR_BGR2HSV).astype(np.float32);lum=ph.mean(2)
    for k,arr in enumerate([ph[...,0],ph[...,1],ph[...,2],hsv[...,0],hsv[...,1]]):feats.append(uniform_filter(arr,3));names.append(f'{nm}_{k}')
    for s in (3,7):m=uniform_filter(lum,s);feats.append(np.sqrt(np.maximum(uniform_filter(lum**2,s)-m*m,0)));names.append(f'{nm}_std{s}')
    feats.append(uniform_filter(lum,15)-uniform_filter(lum,41));names.append(f'{nm}_rel')
SV=np.load(X+f'survey_{key}.npz');sx0=float(SV['x0']);sy1=float(SV['y1']);sr=float(SV['res']);dx,dy=SHIFT[key]
RS=np.array(json.load(open('/home/claude/golf/lidar2/regshift.json')).get(key,[0,0])[:2])
L2=np.stack([GX+RS[0]-t[0],GY+RS[1]-t[1]],-1)@Ai;ux,uy=fwd(L2[...,0],L2[...,1],15);ux=ux+dx;uy=uy+dy
px=((ux-sx0)/sr-.5).astype(np.float32);py=((sy1-uy)/sr-.5).astype(np.float32)
fi=cv2.remap(np.nan_to_num(SV['fint'],nan=0).astype(np.float32),px,py,cv2.INTER_LINEAR);can=cv2.remap(np.nan_to_num(SV['top']-SV['ground'],nan=0).astype(np.float32),px,py,cv2.INTER_LINEAR)
gz=SV['ground'].astype(np.float32);ok=np.isfinite(gz);wv=uniform_filter(ok.astype(float),5);gz=np.where(ok,gz,uniform_filter(np.where(ok,gz,0),5)/np.maximum(wv,1e-6)).astype(np.float32)
Z=cv2.remap(gz,px,py,cv2.INTER_LINEAR)/0.9144;zs=uniform_filter(Z,9);gyy,gxx=np.gradient(zs,res);sl=np.hypot(gxx,gyy)
rough=np.sqrt(uniform_filter((Z-uniform_filter(Z,5))**2,7))
for arr,nm in ((uniform_filter(fi,3),'fint'),(uniform_filter(fi,9),'fint9'),(np.clip(can,0,30),'canopy'),(uniform_filter(np.clip(can,0,30),7),'canopy7'),(sl,'slope'),(rough,'rough'),(Z-uniform_filter(Z,41),'relz')):feats.append(arr);names.append(nm)
F=np.stack([f.astype(np.float32) for f in feats],-1).reshape(-1,len(feats));del feats
# labels from OSM (not hand-added) polygons
added=[np.array(a[1]).mean(0) for a in E.get('add',[])]
def is_added(P):c=np.array(P).mean(0);return any(np.hypot(*(c-a))<2 for a in added)
lab=np.full((ny,nx),255,np.uint8);order=[('fairway',1),('tee',5),('green',2),('water_hazard',4),('bunker',3)]
osm=np.zeros((ny,nx),np.uint8)
for k,v in order:
    for P in C['polys'].get(k,[]):
        if is_added(P):continue
        q=np.array([[(a-x0)/res,(b-y0)/res] for a,b in P],np.int32);cv2.fillPoly(lab,[q],v)
# training region: around OSM-mapped holes (the OSM course outline's mapped holes)
added_holes=set(E.get('newholes',{}).keys())
for i,hh in enumerate(C['holes']):
    if str(i+1) in added_holes:continue
    q=np.array([[(a-x0)/res,(b-y0)/res] for a,b in hh['line']],np.int32);cv2.polylines(osm,[q],False,1,max(1,int(60/res)))
lab[(lab==255)&(osm>0)&(can>4)]=6;lab[(lab==255)&(osm>0)&(can<1)]=0
tr=(lab.reshape(-1)!=255)&(osm.reshape(-1)>0)
idx=np.where(tr)[0];rng=np.random.default_rng(0)
# balance: up to 40k per class
sel=np.concatenate([rng.choice(idx[lab.reshape(-1)[idx]==c],min(40000,(lab.reshape(-1)[idx]==c).sum()),replace=False) for c in range(7) if (lab.reshape(-1)[idx]==c).sum()>0])
rf=RandomForestClassifier(120,min_samples_leaf=5,n_jobs=-1,random_state=0).fit(F[sel],lab.reshape(-1)[sel])
print('train acc',rf.score(F[sel],lab.reshape(-1)[sel]),'classes',np.bincount(lab.reshape(-1)[sel]))
P=rf.predict_proba(F).reshape(ny,nx,-1);cls=np.array(rf.classes_)[P.argmax(-1)]
imp=sorted(zip(rf.feature_importances_,names),reverse=True)[:8];print('top features',[(n,round(v,3)) for v,n in imp])
np.savez_compressed(out,cls=cls.astype(np.uint8),prob=(P*255).astype(np.uint8),classes=rf.classes_,x0=x0,y0=y0,res=res)
