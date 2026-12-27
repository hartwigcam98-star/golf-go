"""Wild plants from the aerial photo, for the California canyon courses (after scrub.py and the measured trees):
  <key>_surr.json  coast.lush  the green creek woods and wet thickets (willow, sycamore, cottonwood) as opposed to the dry sage scrub
  reeds_<key>.json REEDS entry for trees.js: reeds and brush in and along the creek / reservoir edge, and where the woods meet the mown ground
usage (from golf/): python3 auto/plants.py key run_key trees-data-dir [preview.jpg]"""
import sys,json,base64,numpy as np,cv2
from scipy import ndimage as ndi
k,run,TD=sys.argv[1:4];D=f'auto/{k}/';S=json.load(open(D+f'{k}_surr.json'));C=json.load(open(D+f'{k}_course.json'));Pj=C['polys']
X=np.array(json.load(open('naip/xf.json'))[k]);A=X[:2,:2];t=X[2]
im=cv2.imread(f'{run}/naip_{k}.jpg');J=json.load(open(f'{run}/naip_{k}.json'));e=J.get('ext') or J['bbox'];H,W=im.shape[:2]
allp=np.vstack([np.array(p) for q in('fairway','green','tee') for p in Pj[q]]);x0,y0=np.floor(allp.min(0)-160);x1,y1=np.ceil(allp.max(0)+160);R=1.;w=int(x1-x0);h=int(y1-y0)
gx,gy=np.meshgrid(x0+np.arange(w)+.5,y0+np.arange(h)+.5);ll=(np.stack([gx,gy],-1)-t)@np.linalg.inv(A)
P=cv2.remap(im,((ll[...,0]-e[0])/(e[2]-e[0])*W).astype(np.float32),((e[3]-ll[...,1])/(e[3]-e[1])*H).astype(np.float32),cv2.INTER_LINEAR)
px=lambda q:np.round(np.array(q,float)-[x0,y0]).astype(np.int32)
def m(L):
    z=np.zeros((h,w),np.uint8)
    for q in L or []:cv2.fillPoly(z,[px(q)],1)
    return z
ker=lambda r:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,)*2)
mown=m(Pj['rough'])|m(Pj['fairway'])|m(Pj['green'])|m(Pj['tee'])|m(Pj['bunker']);water=m(Pj['water'])
path=np.zeros((h,w),np.uint8)
for q in C['paths']:cv2.polylines(path,[px(q if not isinstance(q,dict) else q['pts'])],False,1,5)
for q in S['roads']:
    if q[0]!='stream':cv2.polylines(path,[px(q[2:])],False,1,max(4,int(q[1])+3))
bl=m([b[0] for b in S.get('bld',[])]);built=cv2.dilate(bl,ker(9))|m(S['polys'].get('res'))
f=cv2.GaussianBlur(P,(0,0),3).astype(np.float32);b,g,r=f[...,0],f[...,1],f[...,2];lum=(b+g+r)/3;gr=(g-r)/(lum+1)
GT,AMIN={'strawberryfarms':(.075,500),'ranchlaguna':(.085,300)}[k]
lush=((gr>GT)&(lum<125)&(cv2.distanceTransform(1-mown,cv2.DIST_L2,5)<150)&(mown==0)&(built==0)&(water==0)).astype(np.uint8)
lush=cv2.morphologyEx(lush,cv2.MORPH_OPEN,ker(3));lush=cv2.morphologyEx(lush,cv2.MORPH_CLOSE,ker(6))&(1-mown)&(1-built)
n,lb,st,_=cv2.connectedComponentsWithStats(lush);lush=np.isin(lb,[i for i in range(1,n) if st[i,4]>=AMIN]).astype(np.uint8)
# polygons without holes: 120-yd tiles
out=[]
for j in range(0,h,120):
    for i in range(0,w,120):
        z=np.zeros_like(lush);z[j:j+121,i:i+121]=lush[j:j+121,i:i+121]
        for c in cv2.findContours(z,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE)[0]:
            if cv2.contourArea(c)<40:continue
            c=cv2.approxPolyDP(c,1.4,True)[:,0]
            if len(c)>2:out.append([[int(x0+u),int(y0+v)] for u,v in c])
S['coast']['lush']=out
# --- reeds (2-yd cells, height in dm)
rs=np.random.default_rng(7);noise=cv2.resize(rs.random((h//9+2,w//9+2)).astype(np.float32),(w,h),interpolation=cv2.INTER_CUBIC);fine=rs.random((h,w))
dW_in=cv2.distanceTransform(water,cv2.DIST_L2,5);dW_out=cv2.distanceTransform(1-water,cv2.DIST_L2,5);dM=cv2.distanceTransform(1-mown,cv2.DIST_L2,5);dL=cv2.distanceTransform(1-lush,cv2.DIST_L2,5)
G=np.zeros((h,w),np.float32)
if k=='strawberryfarms':
    wl=lum[(water>0)&(cv2.distanceTransform(water,cv2.DIST_L2,5)>60)];wm=float(np.median(wl));sdv=cv2.blur(cv2.absdiff(cv2.cvtColor(P,6),cv2.GaussianBlur(cv2.cvtColor(P,6),(0,0),3)),(7,7));print('water tone',wm,'green',float(np.median(gr[(water>0)])),'rough',float(np.median(sdv[water>0])))
    dark=(lum<wm*1.18)&(sdv<4)                       # open water in the photo
    big=ndi.label(dark&(water>0));sz=ndi.sum(dark&(water>0),big[0],range(1,big[1]+1));openw=big[0]==1+int(np.argmax(sz))
    dO=cv2.distanceTransform(1-openw.astype(np.uint8),cv2.DIST_L2,5)
    shore=((water>0)&(dO>0)&(dO<9)|(water>0)&(dW_in<3.5)&(dO<1))|((water==0)&(dW_out<4)&(dM>2))
    G=np.where(shore&(noise>.28),14+noise*12,0)
    G[(gy<-92)&(gx>225)&(gx<600)]=0              # the dam: bare stone facing
    G=np.where((mown==0)&(water==0)&(dL<2)&(dM>2.5)&(dM<9)&(noise>.45),12+noise*12,G)
else:
    G=np.where((water>0)&((dW_in<4.5)|(noise>.62)),15+noise*11,0)          # Aliso Creek is grown over: a thread of water between banks of reeds and willow scrub
    G=np.where((water==0)&(dW_out<5)&(dM>2)&(noise>.35),13+noise*12,G)
G[(path>0)|(mown>0)|(built>0)]=0
L=json.load(open(f'{TD}/{k}/L.json'));xy=np.frombuffer(base64.b64decode(L['xy']),np.int16).reshape(-1,2).astype(float)/2
tr=np.zeros((h,w),np.uint8)
for x,y in xy:
    u,v=int(x-x0),int(y-y0)
    if 0<=u<w and 0<=v<h:cv2.circle(tr,(u,v),2,1,-1)
nx,ny=w//2,h//2;V=np.zeros((ny,nx),np.uint8);GG=G[:ny*2,:nx*2].reshape(ny,2,nx,2);TT=tr[:ny*2,:nx*2].reshape(ny,2,nx,2).max((1,3))
V=np.where((GG>0).mean((1,3))>=.75,np.clip(GG.max((1,3)),10,28),0).astype(np.uint8);V[TT>0]=0
fl=V.ravel();o=bytearray();i=0;N=len(fl)
def vi(x):
    while True:
        b_=x&127;x>>=7
        if x:o.append(b_|128)
        else:o.append(b_);break
while i<N:
    nz=np.flatnonzero(fl[i:i+400000]);
    if len(nz)==0:
        if i+400000>=N:break
    j=i
    while j<N and fl[j]==0:j+=1
    if j>=N:break
    q=j
    while q<N and fl[q]==fl[j]:q+=1
    vi(j-i);vi(q-j);o.append(int(fl[j]));i=q
json.dump({'x0':float(x0),'y0':float(y0),'st':2.,'nx':nx,'ny':ny,'d':base64.b64encode(bytes(o)).decode()},open(D+f'reeds_{k}.json','w'))
json.dump(S,open(D+f'{k}_surr.json','w'),separators=(',',':'))
print(k,'lush polys',len(out),sum(map(len,out)),'share',round(float(lush.mean()),3),'reed cells',int((V>0).sum()),'bytes',len(o),'trees',len(xy),'in lush',sum(int(lush[int(y-y0),int(x-x0)]) for x,y in xy if 0<=x-x0<w and 0<=y-y0<h),'in water',sum(int(water[int(y-y0),int(x-x0)]) for x,y in xy if 0<=x-x0<w and 0<=y-y0<h))
if len(sys.argv)>4:
    v=cv2.convertScaleAbs(P,alpha=1.25);a=v.copy();a[lush>0]=(60,230,90);a[np.kron(V,np.ones((2,2),np.uint8))[:h,:w]>0 if V.size*4==h*w else cv2.resize(V,(w,h),interpolation=0)>0]=(0,140,255);v=cv2.addWeighted(v,.6,a,.4,0)
    for q in Pj['rough']:cv2.polylines(v,[px(q)],True,(255,255,255),1)
    for x,y in xy:cv2.circle(v,(int(x-x0),int(y-y0)),1,(255,0,255),-1)
    cv2.imwrite(sys.argv[4],v)
