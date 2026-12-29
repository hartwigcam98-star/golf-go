"""Every pond on the aerial photo must be water in the game. Draws course water (blue), surroundings water (magenta) and OSM wetland (yellow) over
the photo; open water inside a yellow outline, or with no outline, has to be traced and added (florida_look.py). Inputs are <SUF>.json (the course)
and s_<SUF>.json (its surroundings) in the current folder.   usage: watercheck.py key SUF runDir xa ya xb yb scale out.jpg"""
import json,sys,numpy as np,cv2
k,s,D,xa,ya,xb,yb,sc=sys.argv[1],sys.argv[2],sys.argv[3],*map(float,sys.argv[4:9])
C=json.load(open(f'{s}.json'));S=json.load(open(f's_{s}.json'));X=np.array(json.load(open('/home/claude/golf-go/pipeline/courses/naip/xf.json'))[k]);A=X[:2,:2];t=X[2]
im=cv2.imread(f'{D}/naip_{k}.jpg');J=json.load(open(f'{D}/naip_{k}.json'));e=J.get('ext') or J['bbox'];H,W=im.shape[:2]
w=int((xb-xa)*sc);h=int((yb-ya)*sc);gx,gy=np.meshgrid(xa+np.arange(w)/sc,ya+np.arange(h)/sc);ll=(np.stack([gx,gy],-1)-t)@np.linalg.inv(A)
P=cv2.remap(im,((ll[...,0]-e[0])/(e[2]-e[0])*W).astype(np.float32),((e[3]-ll[...,1])/(e[3]-e[1])*H).astype(np.float32),cv2.INTER_LINEAR)
px=lambda q:np.round((np.array(q,float)-[xa,ya])*sc).astype(np.int32)
for L,c in((C['polys']['water'],(255,120,0)),(S['polys'].get('water',[]),(255,0,255)),(S['polys'].get('wetland',[]),(0,200,255)),(C['polys']['green'],(80,255,80))):
    for q in L:cv2.polylines(P,[px(q)],True,c,2)
for i,hh in enumerate(C['holes']):cv2.polylines(P,[px(hh['line'])],False,(0,0,255),1);cv2.putText(P,str(i+1),tuple(int(v) for v in px([hh['line'][0]])[0]),0,.6,(255,255,255),2)
if sc>1:
    for g in range(int(xa//50*50),int(xb),50):cv2.putText(P,str(g),(int((g-xa)*sc),12),0,.4,(0,255,255),1);cv2.line(P,(int((g-xa)*sc),0),(int((g-xa)*sc),h),(255,255,255),1)
    for g in range(int(ya//50*50),int(yb),50):cv2.putText(P,str(g),(0,int((g-ya)*sc)),0,.4,(0,255,255),1);cv2.line(P,(0,int((g-ya)*sc)),(w,int((g-ya)*sc)),(255,255,255),1)
cv2.imwrite(sys.argv[9],P)
