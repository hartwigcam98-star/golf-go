"""tile: python3 tv.py out xa ya xb yb scale(px/yd) [photo|shade|both] [overlay 1]"""
import sys,cv2,json,os,numpy as np
from frame import *
out=sys.argv[1];xa,ya,xb,yb,s=map(float,sys.argv[2:7]);m=sys.argv[7] if len(sys.argv)>7 else 'photo';ov=len(sys.argv)>8
def tile(name):
    I=cv2.imread(T+name+'.png');c=lambda v,o:int(round((v-o)/RES))
    a=I[max(0,c(ya,y0)):c(yb,y0),max(0,c(xa,x0)):c(xb,x0)];A=cv2.resize(a,(int((xb-xa)*s),int((yb-ya)*s)),interpolation=cv2.INTER_CUBIC)
    if name=='photo':A=np.clip(255*(A/255.)**.75,0,255).astype(np.uint8)
    P=lambda q:(int((q[0]-xa)*s),int((q[1]-ya)*s))
    if ov:
        J=json.load(open(T+'trace.json'));col={'fairway':(80,220,80),'green':(60,255,255),'tees':(255,160,60),'bunkers':(200,120,255),'line':(0,0,255)}
        for r,h in J['holes'].items():
            for k in('fairway','bunkers','tees'):
                for g in h.get(k,[]):cv2.polylines(A,[np.array([P(q) for q in g],np.int32)],True,col[k],1,cv2.LINE_AA)
            if h.get('green'):cv2.polylines(A,[np.array([P(q) for q in h['green']],np.int32)],True,col['green'],1,cv2.LINE_AA)
            cv2.polylines(A,[np.array([P(q) for q in h['line']],np.int32)],False,col['line'],1,cv2.LINE_AA);cv2.putText(A,r,P(h['line'][0]),0,.8,(0,0,255),2)
        for g in J.get('water',[]):cv2.polylines(A,[np.array([P(q) for q in g],np.int32)],True,(255,80,40),1,cv2.LINE_AA)
    g=50 if s<4 else 20
    for v in range(int(np.ceil(xa/g))*g,int(xb),g):
        for u in range(int(np.ceil(ya/g))*g,int(yb),g):
            q=P((v,u));cv2.drawMarker(A,q,(255,255,255),cv2.MARKER_CROSS,6,1)
            if (v//g+u//g)%2==0:cv2.putText(A,f'{v},{u}',(q[0]+3,q[1]-3),0,.33,(0,0,0),2);cv2.putText(A,f'{v},{u}',(q[0]+3,q[1]-3),0,.33,(255,255,0),1)
    return A
A=np.hstack([tile('photo'),tile('shade')]) if m=='both' else tile(m)
cv2.imwrite(out,A,[1,90]);print(A.shape)
