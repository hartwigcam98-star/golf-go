import sys,cv2,numpy as np;sys.path.insert(0,'/home/claude/golf/lidar2')
from cf import *
from utm import fwd
R='/home/claude/golf/run_pgc/';s=4
M={}
for n in('fsa2023','fsa2025'):
  m=np.vstack([np.hstack([cv2.imread(f'{R}{n}_{i}_{j}.jpg') for i in range(2)]) for j in range(4)]);M[n]=m
V=np.load(R+'survey_pineridge.npz');fi=np.nan_to_num(V['fint']).astype('f4');gz=V['ground'].astype('f4')
from scipy import ndimage as nd
bad=~np.isfinite(gz);idx=nd.distance_transform_edt(bad,return_distances=False,return_indices=True);gz=nd.gaussian_filter(gz[tuple(idx)],1.0)
x0,y1,rs=float(V['x0']),float(V['y1']),float(V['res'])
def views(a,b,w,h):   # top-left corner, size in yards
  X,Y=np.meshgrid(a+np.arange(w*s)/s,b+np.arange(h*s)/s);o=[]
  for n in M:o.append(cv2.remap(M[n],((X+550)*2000/550).astype('f4'),((Y+1100)*2000/550).astype('f4'),cv2.INTER_LINEAR))
  ux,uy=fwd(X/K+LON0,LAT0-Y/L,15);px=((ux-x0)/rs-.5).astype('f4');py=((y1-uy)/rs-.5).astype('f4')
  f=cv2.remap(cv2.blur(fi,(3,3)),px,py,1);lo,hi=np.percentile(f,[3,98]);o.append(cv2.cvtColor((np.clip((f-lo)/(hi-lo),0,1)*255).astype('u1'),cv2.COLOR_GRAY2BGR))
  z=cv2.remap(gz,px,py,1);gy,gx=np.gradient(z,.9144/s);o.append(cv2.cvtColor((np.clip(.55-(gx*.7+gy*.7)*3,0,1)*255).astype('u1'),cv2.COLOR_GRAY2BGR))
  return o
def sheet(a,b,w,h,out):
  o=[np.asarray(draw(Image.fromarray(v[...,::-1].copy()),a,b,s,grid=20)) for v in views(a,b,w,h)]
  raw=views(a,b,w,h)[0][...,::-1]
  o=[raw if 0 else o[0],o[1],o[2],o[3]]
  Image.fromarray(np.vstack([np.hstack(o[:2]),np.hstack(o[2:])])).save(out,quality=88)
if __name__=='__main__':
  a=list(map(int,sys.argv[1:5]));sheet(*a,sys.argv[5])
