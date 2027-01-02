# move each bunker (after fix.py) to the hollow in the survey nearest it -> bunkers.json {id:[dx,dy,depth]}
import json,cv2
from spots import *
d=json.load(open('/home/claude/golf/run_pineridge/osm_pineridge.json'));B={}
q=5
for e in d['elements']:
  if e.get('tags',{}).get('golf')!='bunker':continue
  P=np.array([xy(g['lon'],g['lat']) for g in e['geometry']]);c=P.mean(0);a,b=c-26
  X,Y=np.meshgrid(a+np.arange(52*q)/q,b+np.arange(52*q)/q);ux,uy=fwd(X/K+LON0,LAT0-Y/L,15)
  px=((ux-x0)/rs-.5).astype('f4');py=((y1-uy)/rs-.5).astype('f4');z=cv2.remap(gz,px,py,1)/.9144
  f=cv2.remap(cv2.blur(fi,(3,3)),px,py,1);f=(f-f.min())/(np.percentile(f,98)-f.min()+1e-6)
  m=np.zeros(z.shape,'u1');cv2.fillPoly(m,[np.round((P-[a,b])*q).astype('i4')],1);r=cv2.dilate(m,np.ones((2*2*q+1,)*2,'u1'))-cv2.dilate(m,np.ones((q+1,)*2,'u1'))
  C=lambda im,k:cv2.filter2D(im.astype('f4'),-1,(k/k.sum()).astype('f4'),anchor=(-1,-1))
  s=C(z,m)-C(z,r)+.25*(C(f,m)-C(f,r));mid=26*q;best=(9,0,0)
  for i in range(-10*q,10*q+1):
    for j in range(-10*q,10*q+1):
      R=np.hypot(i,j)/q
      if R<=10:
        v=s[mid+j,mid+i]+.012*R
        if v<best[0]:best=(v,i/q,j/q)
  i,j=int(best[1]*q),int(best[2]*q);D=float((C(z,m)-C(z,r))[mid+j,mid+i]*91.44);B[str(e['id'])]=[round(best[1],1),round(best[2],1),round(D)]
json.dump(B,open('bunkers.json','w'))
print([(round(v[0]),round(v[1]),v[2]) for v in B.values()])
