"""Port Ludlow tracing frame: course yards (x east, y south, origin = box centre, as build_course.py). frame.py -> photo.png + shade.png at 0.5 yd/px"""
import json,math,cv2,numpy as np
R='/home/claude/golf/run_portludlow/';T='/home/claude/golf/trace/portludlow/'
bb=json.load(open(R+'summary.json'))['courses']['portludlow']['bbox'];lat0=(bb[1]+bb[3])/2;lon0=(bb[0]+bb[2])/2
K=math.cos(math.radians(lat0))*111320*1.0936;L=110574*1.0936;RES=.5
x0,x1=(bb[0]-lon0)*K,(bb[2]-lon0)*K;y0,y1=-(bb[3]-lat0)*L,-(bb[1]-lat0)*L
if __name__=='__main__':
    m=json.load(open(R+'naip_portludlow.json'));W,S,E,N=m['ext'];im=cv2.imread(R+'naip_portludlow.jpg');h,w=im.shape[:2]
    nx=int((x1-x0)/RES);ny=int((y1-y0)/RES);X,Y=np.meshgrid(x0+np.arange(nx)*RES,y0+np.arange(ny)*RES)
    lon=X/K+lon0;lat=lat0-Y/L
    I=cv2.remap(im,((lon-W)/(E-W)*w-.5).astype(np.float32),((N-lat)/(N-S)*h-.5).astype(np.float32),cv2.INTER_CUBIC);cv2.imwrite(T+'photo.png',I)
    d=np.load(R+'dem_portludlow.npz');Z=d['z'];c=json.load(open(R+'summary.json'))['courses']['portludlow']['dem']['ctrl'];c=np.array(c)
    f=lambda lo,la:np.stack([np.ones_like(lo),lo,la,lo*la,lo*lo,la*la],-1)
    A=f(c[:,0]-lon0,c[:,1]-lat0);cx=np.linalg.lstsq(A,c[:,2],rcond=None)[0];cy=np.linalg.lstsq(A,c[:,3],rcond=None)[0]
    P=f(lon-lon0,lat-lat0);u=P@cx;v=P@cy
    Zr=cv2.remap(Z,(u-float(d['x0'])-.5).astype(np.float32),(float(d['y1'])-v-.5).astype(np.float32),cv2.INTER_LINEAR)*1.0936
    np.save(T+'z.npy',Zr.astype(np.float32))
    gy,gx=np.gradient(cv2.GaussianBlur(Zr,(0,0),1.5),RES);sl=np.hypot(gx,gy)
    n=1/np.sqrt(1+(2*gx)**2+(2*gy)**2);sh=(-2*gx*-.6+-2*gy*-.6+.55)*n;cv2.imwrite(T+'shade.png',np.clip(sh*200,0,255).astype(np.uint8))
    np.save(T+'slope.npy',sl.astype(np.float32));print(I.shape,x0,x1,y0,y1,im.shape,Zr.min(),Zr.max())
