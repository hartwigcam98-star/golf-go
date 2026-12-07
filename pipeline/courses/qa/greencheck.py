"""Green check: every hole's green outline over the aerial photo and over the survey's slope.
python3 qa/greencheck.py key runDir out.jpg
Per green: median slope inside the outline (1 m DEM, 3 yd smoothing), and the offset (within 12 yd) that would put the
outline on flatter ground. FLAG when the median is over 3.2% or the best offset lowers it by 0.6% or more with a shift
of 4 yd or more (the outline sits off its pad). Look at the sheet: the photo decides where the green really is."""
import sys,json,cv2,numpy as np
sys.path.insert(0,'/home/claude/golf/lidar2');from common import dem_sampler
from scipy.ndimage import uniform_filter,shift as nshift
key,R,out=sys.argv[1],sys.argv[2].rstrip('/')+'/',sys.argv[3]
C=json.load(open(f'/home/claude/golf/auto/{key}/{key}_course.json'));X=np.array(json.load(open('/home/claude/golf/naip/xf.json'))[key]);A=X[:2,:2];t=X[2]
meta=json.load(open(f'{R}naip_{key}.json'));W,S,E,N=meta['ext'];im=cv2.imread(f'{R}naip_{key}.jpg');h,w=im.shape[:2]
ds=dem_sampler(key);greens=[np.array(P,float) for P in C['polys']['green']]
tiles=[];rows=[]
for hi,hh in enumerate(C['holes']):
    end=np.array(hh['line'][-1],float)
    g=min(greens,key=lambda P:np.linalg.norm(P.mean(0)-end));c=g.mean(0);R0=32;res=.25
    xa,ya=c-R0;n=int(2*R0/res);GX,GY=np.meshgrid(xa+np.arange(n)*res,ya+np.arange(n)*res)
    LL=np.stack([GX-t[0],GY-t[1]],-1)@np.linalg.inv(A);px=((LL[...,0]-W)/(E-W)*w).astype(np.float32);py=((N-LL[...,1])/(N-S)*h).astype(np.float32)
    ph=cv2.remap(im,px,py,cv2.INTER_LINEAR)
    z=ds(GX.astype(np.float32),GY.astype(np.float32));zs=uniform_filter(z,int(3/res));gy,gx=np.gradient(zs,res);sl=np.hypot(gx,gy)*100
    poly=np.array([[(q[0]-xa)/res,(q[1]-ya)/res] for q in g],np.int32);m=np.zeros((n,n),np.uint8);cv2.fillPoly(m,[poly],1)
    med=float(np.median(sl[m>0]));best=(med,0,0)
    for dx in range(-48,49,4):
        for dy in range(-48,49,4):
            mm=nshift(m,(dy,dx),order=0)
            if mm.sum()<m.sum()*.95:continue
            v=float(np.median(sl[mm>0]))
            if v<best[0]:best=(v,dx*res,dy*res)
    off=np.hypot(best[1],best[2]);flag=med>3.2 or (med-best[0]>=.6 and off>=4)
    rows.append((hi+1,round(med,2),round(best[0],2),best[1],best[2],'FLAG' if flag else ''))
    sv=np.clip(sl/6,0,1);sm=np.dstack([np.zeros_like(sv),(1-sv)*200+30,sv*230+20]).astype(np.uint8)
    hs=np.clip(128+(-gx+gy)*900,0,255).astype(np.uint8);sm=(sm*.65+cv2.cvtColor(hs,cv2.COLOR_GRAY2BGR)*.35).astype(np.uint8)
    for I in (ph,sm):
        cv2.polylines(I,[poly],True,(255,255,255),2)
        if best[1] or best[2]:cv2.polylines(I,[poly+np.array([int(best[1]/res),int(best[2]/res)],np.int32)],True,(255,0,255),1)
    tile=np.hstack([cv2.resize(ph,(200,200)),cv2.resize(sm,(200,200))]);can=np.full((222,404,3),255,np.uint8);can[20:220,2:402]=tile
    cv2.putText(can,f"{hi+1}: {med:.1f}%  best {best[0]:.1f}% @({best[1]:+.0f},{best[2]:+.0f}) {'FLAG' if flag else ''}",(4,14),cv2.FONT_HERSHEY_SIMPLEX,.42,(0,0,200) if flag else (0,0,0),1)
    tiles.append(can)
while len(tiles)%3:tiles.append(np.full_like(tiles[0],255))
cv2.imwrite(out,np.vstack([np.hstack(tiles[i:i+3]) for i in range(0,len(tiles),3)]),[cv2.IMWRITE_JPEG_QUALITY,88])
print('hole median best dx dy');[print(*r) for r in rows]
