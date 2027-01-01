"""auto.json + hand greens (7, 8, 18), fairways, tees, ponds -> trace.json and auto/portludlow/portludlow_edits.json"""
import runpy
g=runpy.run_path('trace.py');globals().update({k:g[k] for k in('H','I','lab','disk','near','ring','px','yd','SAND')})
import json,math,cv2,numpy as np
from frame import *
J=json.load(open(T+'auto.json'));O=J['holes']
def cell(h,ox,oy,P):G=O[h]['line'][-1];return [[round((a-ox-2)/5-38+G[0],1),round((b-oy-2)/5-38+G[1],1)] for a,b in P]
def smooth(P,n=48):
    P=np.array(P,float);d=np.r_[0,np.cumsum(np.hypot(*(np.roll(P,-1,0)-P).T))];Q=np.vstack([P,P[:1]]);t=np.linspace(0,d[-1],n,endpoint=False);X=np.stack([np.interp(t,d,Q[:,k]) for k in(0,1)],1)
    X=(np.roll(X,1,0)+2*X+np.roll(X,-1,0))/4;X=(np.roll(X,1,0)+2*X+np.roll(X,-1,0))/4;return [[round(float(a),1),round(float(b),1)] for a,b in X]
O['7']['green']=smooth(cell('7',0,768,[(235,882),(262,876),(290,885),(296,905),(278,930),(282,960),(268,985),(218,1000),(205,1035),(165,1052),(138,1025),(140,985),(132,925),(160,915),(205,920)]))
O['8']['green']=smooth(cell('8',384,768,[(553,920),(578,905),(604,920),(608,990),(606,1085),(590,1104),(562,1090),(530,1058),(490,1032),(482,1006),(502,988),(542,982),(553,950)]))
O['18']['green']=smooth(cell('18',768,768,[(836,955),(875,938),(915,946),(945,948),(968,922),(1000,908),(1030,920),(1038,955),(1018,985),(1000,1012),(960,1022),(925,1002),(880,992),(845,978)]))
M=lambda P:cv2.fillPoly(np.zeros(I.shape[:2],np.uint8),[np.array([px(p) for p in P],np.int32)],1)
e=lambda d:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(int(d/RES)|1,)*2)
GR=np.zeros(I.shape[:2],np.uint8);BK=GR.copy()
for h,d in O.items():
    GR|=M(d['green']);bs=np.zeros_like(GR)
    for b in d['bunkers']:bs|=cv2.dilate(M(b),e(2.2))
    BK|=bs;cs,_=cv2.findContours(bs,0,1);d['bunkers']=[[yd(q) for q in cv2.approxPolyDP(c,.9,True)[:,0]] for c in cs if cv2.contourArea(c)*RES**2>12]
# mown turf: green hue, not in shadow, smooth
hsv=cv2.cvtColor(cv2.GaussianBlur(I,(0,0),2),cv2.COLOR_BGR2HSV).astype(int);L=cv2.cvtColor(I,cv2.COLOR_BGR2GRAY).astype(np.float32)
sd=np.sqrt(np.maximum(0,cv2.GaussianBlur(L*L,(0,0),4)-cv2.GaussianBlur(L,(0,0),4)**2))
turf=(hsv[...,0]>36)&(hsv[...,0]<88)&(hsv[...,1]>70)&(hsv[...,2]>88)&(sd<9)
fw=np.zeros_like(GR);per={}
for h,d in O.items():
    f=H[int(h)]['f'];d['fairway']=[]
    if not f:continue
    P=np.array(d['line'],float);s=np.r_[0,np.cumsum(np.hypot(*np.diff(P,axis=0).T))];t=np.arange(f[0],s[-1]-8,2);Q=np.stack([np.interp(t,s,P[:,k]) for k in(0,1)],1)
    c=np.zeros_like(GR);core=c.copy()
    cv2.polylines(c,[np.array([px(p) for p in Q],np.int32)],False,1,int(2*f[1]/RES));cv2.polylines(core,[np.array([px(p) for p in Q],np.int32)],False,1,int(22/RES))
    m=((turf&(c>0))|(core>0)).astype(np.uint8);m=cv2.morphologyEx(m,cv2.MORPH_CLOSE,e(11));m=cv2.morphologyEx(m,cv2.MORPH_OPEN,e(15))
    keep=1-cv2.dilate(GR,e(5))-0;m=m&(keep>0)&(cv2.dilate(BK,e(4))==0);m=cv2.morphologyEx(m.astype(np.uint8),cv2.MORPH_OPEN,e(12))
    n,Lb,st,_=cv2.connectedComponentsWithStats(m)
    for i in range(1,n):
        if st[i,4]*RES**2>500:d['fairway'].append(ring(Lb==i,1.6))
def rect(cx,cy,l,w,u):v=(-u[1],u[0]);return [[round(cx+a*l/2*u[0]+b*w/2*v[0],1),round(cy+a*l/2*u[1]+b*w/2*v[1],1)] for a,b in((1,1),(1,-1),(-1,-1),(-1,1))]
for h,d in O.items():
    d['tees']=[]
    ln=d['line']
    for x,y,l,w in H[int(h)]['t']:
        a,b=ln[0],ln[1];q=math.dist(a,b);u=((b[0]-a[0])/q,(b[1]-a[1])/q)
        if h=='4':u={47:(1,.1),74:(.93,.36),93:(.35,.93)}[x]
        d['tees'].append(rect(x,y,l,w,u))
def tl(s,ox,oy,P):return [[round(a/s+ox,1),round(b/s+oy,1)] for a,b in P]
W=[tl(3,40,-1110,[(1040,132),(1075,125),(1108,148),(1122,200),(1132,240),(1155,290),(1183,325),(1178,355),(1140,385),(1132,432),(1108,440),(1080,418),(1040,400),(985,388),(978,350),(970,322),(935,285),(950,262),(1005,240),(1022,200),(1018,160)]),
[[80,-998],[95,-1006],[117,-1015],[140,-1028],[165,-1040],[177,-1021],[165,-1008],[150,-1003],[125,-993],[100,-985],[88,-988]],
tl(3.4,220,-800,[(745,238),(705,252),(660,300),(605,375),(560,425),(532,470),(522,540),(490,615),(480,680),(505,690),(530,600),(572,535),(595,450),(645,400),(690,340),(705,285),(745,258)]),
[[444,-395],[450,-398],[462,-398],[473,-400],[475,-390],[470,-379],[460,-368],[452,-355],[433,-347],[417,-341],[407,-347],[407,-357],[417,-368],[428,-372],[439,-374],[443,-385]],
tl(3,-40,-320,[(1065,322),(1100,318),(1112,365),(1145,425),(1158,490),(1162,560),(1165,625),(1140,658),(1118,645),(1112,600),(1100,560),(1092,520),(1055,478),(1042,425),(1050,375)]),
tl(3,-40,-320,[(778,880),(800,900),(840,915),(900,945),(958,962),(985,990),(1035,1010),(1045,1040),(1030,1050),(990,1020),(940,1000),(885,995),(850,970),(800,950),(780,920)]),
tl(3,-40,-320,[(870,1070),(905,1058),(948,1075),(952,1110),(945,1145),(915,1150),(905,1110),(880,1100)]),
tl(3,-40,-320,[(685,1160),(715,1158),(735,1172),(770,1150),(800,1148),(812,1190),(808,1250),(770,1255),(735,1260),(728,1288),(690,1285),(692,1240),(690,1200)]),
[[-416,-28],[-407,-24],[-394,-12],[-381,0],[-368,12],[-373,20],[-393,27],[-399,16],[-405,2],[-411,-12]],
[[-423,20],[-411,18],[-407,30],[-406,42],[-416,40],[-424,34]],
[[-121,-237],[-112,-245],[-100,-245],[-94,-222],[-103,-206],[-118,-208]]]
out={'holes':O,'water':W};json.dump(out,open(T+'trace.json','w'))
E={'newholes':{h:[[float(a),float(b)] for a,b in d['line']] for h,d in O.items()},'tees':{h:[float(v) for v in d['line'][0]] for h,d in O.items()},'add':[]}
for h,d in O.items():
    E['add'].append(['green',d['green']]);E['add']+=[['bunker',b] for b in d['bunkers']]+[['fairway',f] for f in d['fairway']]+[['tee',t] for t in d['tees']]
E['add']+=[['water_hazard',w] for w in W]
json.dump(E,open('/home/claude/golf/auto/portludlow/portludlow_edits.json','w'))
for h,d in O.items():print(h,'fairway',[round(cv2.contourArea(np.array(f,np.float32))) for f in d['fairway']],'bunkers',len(d['bunkers']),'green',round(cv2.contourArea(np.array(d['green'],np.float32))))
