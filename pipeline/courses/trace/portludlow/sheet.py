import json,cv2,numpy as np,sys
from frame import *
I=cv2.imread(T+'photo.png');J=json.load(open(T+sys.argv[1]));cells=[]
for h,d in J['holes'].items():
    G=d['line'][-1];n=int(38/RES);c=[int((G[0]-x0)/RES),int((G[1]-y0)/RES)];A=I[c[1]-n:c[1]+n,c[0]-n:c[0]+n];s=5*RES
    A=cv2.resize(A,None,fx=s,fy=s,interpolation=cv2.INTER_CUBIC);A=np.clip(255*(A/255.)**.7,0,255).astype(np.uint8)
    P=lambda q:(int((q[0]-G[0]+38)*5),int((q[1]-G[1]+38)*5))
    if d.get('green'):cv2.polylines(A,[np.array([P(q) for q in d['green']],np.int32)],True,(0,255,255),1,cv2.LINE_AA)
    for b in d['bunkers']:cv2.polylines(A,[np.array([P(q) for q in b],np.int32)],True,(255,0,200),1,cv2.LINE_AA)
    for v in range(-30,31,10):
        k=int((v+38)*5);L=8 if v==0 else 5;cv2.line(A,(k,0),(k,L),(255,255,255),1);cv2.line(A,(0,k),(L,k),(255,255,255),1)
    cv2.putText(A,f"{h} ({G[0]},{G[1]})",(10,24),0,.6,(255,255,255),2);cells.append(cv2.copyMakeBorder(A,2,2,2,2,cv2.BORDER_CONSTANT))
for i in(0,1):cv2.imwrite(sys.argv[2]+f'{i}.jpg',np.vstack([np.hstack(cells[i*9+r*3:i*9+r*3+3]) for r in range(3)]),[1,90])
