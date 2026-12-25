"""Green check with every source: python3 qa/greencheck2.py key runDir extraDir out.jpg [holes]
Per hole: the green outline (white) over NAIP, each MnGeo photo, survey ground intensity, first-return intensity,
canopy height (top - ground) and slope. Extra dir = the course-data run with mngeo.json + survey_<key>.npz."""
import sys,json,cv2,numpy as np
sys.path.insert(0,'/home/claude/golf/lidar2');from common import dem_sampler,xf,SHIFT,YD
from utm import fwd
from scipy.ndimage import uniform_filter
key,R,X,out=sys.argv[1],sys.argv[2].rstrip('/')+'/',sys.argv[3].rstrip('/')+'/',sys.argv[4]
holes=[int(h) for h in sys.argv[5].split(',')] if len(sys.argv)>5 else None
C=json.load(open(f'/home/claude/golf/auto/{key}/{key}_course.json'));A,t=xf(key);Ai=np.linalg.inv(A)
def ll(GX,GY):L=np.stack([GX-t[0],GY-t[1]],-1)@Ai;return L[...,0],L[...,1]
photos=[]
nm=json.load(open(f'{R}naip_{key}.json'));photos.append(('NAIP',cv2.imread(f'{R}naip_{key}.jpg'),nm['ext']))
try:
    for name,m in json.load(open(X+'mngeo.json')).items():photos.append((name,cv2.imread(X+m['file']),m['ext']))
except Exception as e:print('no mngeo',e)
SV=np.load(X+f'survey_{key}.npz');sx0=float(SV['x0']);sy1=float(SV['y1']);sr=float(SV['res']);dx,dy=SHIFT[key];SZ=int(SV['epsg'])-26900 if 'epsg' in SV.files else 15
RS=np.array(json.load(open('/home/claude/golf/lidar2/regshift.json')).get(key,[0,0])[:2])
def survey(GX,GY,arr):
    lo,la=ll(GX+RS[0],GY+RS[1]);ux,uy=fwd(lo,la,SZ);ux=ux+dx;uy=uy+dy
    return cv2.remap(np.nan_to_num(arr.astype(np.float32),nan=np.nan),((ux-sx0)/sr-.5).astype(np.float32),((sy1-uy)/sr-.5).astype(np.float32),cv2.INTER_LINEAR)
def norm(a,lo=None,hi=None):
    v=a[np.isfinite(a)];lo=np.percentile(v,2) if lo is None else lo;hi=np.percentile(v,98) if hi is None else hi
    return cv2.cvtColor(np.clip((np.nan_to_num(a,nan=lo)-lo)/(hi-lo+1e-9)*255,0,255).astype(np.uint8),cv2.COLOR_GRAY2BGR)
ds=dem_sampler(key);greens=[np.array(P,float) for P in C['polys']['green']];rows=[]
for hi,hh in enumerate(C['holes']):
    if holes and hi+1 not in holes:continue
    end=np.array(hh['line'][-1],float);g=min(greens,key=lambda P:np.linalg.norm(P.mean(0)-end));c=g.mean(0)
    R0=float(__import__("os").environ.get("R0",40));res=R0/160;xa,ya=c-R0;n=int(2*R0/res);GX,GY=np.meshgrid(xa+np.arange(n)*res,ya+np.arange(n)*res)
    tiles=[]
    for name,im,(W,S,E,N) in photos:
        h,w=im.shape[:2];lo,la=ll(GX,GY);px=((lo-W)/(E-W)*w).astype(np.float32);py=((N-la)/(N-S)*h).astype(np.float32)
        tiles.append((name[:14],cv2.remap(im,px,py,cv2.INTER_CUBIC)))
    gi=survey(GX,GY,SV['gint']);fi=survey(GX,GY,SV['fint']);top=survey(GX,GY,SV['top']);gz=survey(GX,GY,SV['ground'])
    tiles.append(('ground int',norm(gi)));tiles.append(('1st-ret int',norm(fi)))
    can=np.clip(np.nan_to_num(top-gz,nan=0),0,15);cm=cv2.applyColorMap((can/15*255).astype(np.uint8),cv2.COLORMAP_VIRIDIS);tiles.append(('canopy 0-15m',cm))
    z=ds(GX.astype(np.float32),GY.astype(np.float32));zs=uniform_filter(z,12);gy,gx=np.gradient(zs,res);sl=np.hypot(gx,gy)*100
    sv=np.clip(sl/6,0,1);tiles.append(('slope 0-6%',np.dstack([np.zeros_like(sv),(1-sv)*200+30,sv*230+20]).astype(np.uint8)))
    poly=np.array([[(q[0]-xa)/res,(q[1]-ya)/res] for q in g],np.int32);row=[]
    for name,I in tiles:
        I=I.copy();cv2.polylines(I,[poly],True,(255,255,255),2);cv2.polylines(I,[poly],True,(0,0,0),1)
        I=cv2.resize(I,(210,210));I=cv2.copyMakeBorder(I,18,2,2,2,cv2.BORDER_CONSTANT,value=(255,255,255));cv2.putText(I,f'{hi+1} {name}',(3,13),cv2.FONT_HERSHEY_SIMPLEX,.4,(0,0,0),1);row.append(I)
    rows.append(np.hstack(row))
cv2.imwrite(out,np.vstack(rows),[cv2.IMWRITE_JPEG_QUALITY,85]);print('rows',len(rows),'cols',len(tiles))
