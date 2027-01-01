"""Port Ludlow traced from NAIP + 3DEP 1 m tee pads; hole numbers from the 2017 Port Ludlow Associates trail map. Course yards. -> trace.json"""
import json,math,cv2,numpy as np
from frame import *
I=cv2.imread(T+'photo.png');lab=cv2.cvtColor(cv2.GaussianBlur(I,(0,0),1.2),cv2.COLOR_BGR2LAB).astype(np.float32)
hsv=cv2.cvtColor(cv2.GaussianBlur(I,(0,0),1.2),cv2.COLOR_BGR2HSV)
C=json.load(open('/home/claude/golf/auto/portludlow/scorecard.json'))['card']
px=lambda p:(int(round((p[0]-x0)/RES)),int(round((p[1]-y0)/RES)));yd=lambda q:[round(float(q[0])*RES+x0,1),round(float(q[1])*RES+y0,1)]
# line tee->green, green seed(s), bunker seeds [x,y,r], tee pads [x,y,len,wid], fairway [from yd, halfwidth]
H={1:dict(l=[(-128,-325),(-60,-460),(20,-580),(65,-696)],b=[(48,-711),(79,-676)],t=[(-128,-325,9,8),(-131,-359,13,12),(-110,-368,18,12),(-104,-395,13,10)],f=(110,34)),
2:dict(l=[(-8,-743),(150,-830),(215,-890),(247,-953)],b=[(240,-973),(229,-939)],t=[(3,-751,40,16),(48,-768,20,14)],f=(110,38)),
3:dict(l=[(172,-951),(45,-1068)],b=[(31,-1083)],t=[(167,-957,22,12)],f=None),
4:dict(l=[(47,-1126),(150,-1078),(240,-1060),(345,-985),(400,-938),(488,-917)],b=[(468,-930)],t=[(47,-1126,16,8),(74,-1119,16,8),(93,-1099,14,8)],f=(130,34)),
5:dict(l=[(416,-839),(405,-740),(355,-650),(350,-570),(385,-466)],b=[(365,-468),(406,-469)],t=[(416,-839,11,9),(419,-803,34,15)],f=(125,30)),
6:dict(l=[(383,-352),(514,-391)],b=[(505,-401),(504,-376)],t=[(383,-354,14,12),(405,-373,16,12),(428,-388,18,14)],f=None),
7:dict(l=[(590,-359),(566,-230),(530,-110),(428,16)],b=[],t=[(588,-355,20,9),(577,-330,16,9),(570,-307,13,12),(566,-292,10,8)],f=(125,28)),
8:dict(l=[(367,137),(335,-20),(290,-150),(270,-300),(279,-453)],b=[(292,-429)],t=[(367,137,14,8),(360,118,14,9),(353,90,22,9),(343,62,20,14)],f=(190,30)),
9:dict(l=[(222,-505),(200,-425),(125,-360),(40,-322),(-75,-313)],b=[(-69,-332),(-80,-295)],t=[(221,-497,26,20),(214,-440,16,12)],f=(110,36)),
10:dict(l=[(-88,-247),(-95,-190),(-145,-105),(-205,-30),(-310,9)],b=[(-330,15)],t=[(-87,-243,14,10),(-78,-218,20,14)],f=(125,28)),
11:dict(l=[(-430,-9),(-330,110),(-262,205),(-234,332)],b=[(-230,287),(-220,303),(-244,349)],t=[(-425,-3,24,14),(-396,66,26,12)],f=(150,28)),
12:dict(l=[(-298,315),(-284,450),(-294,555),(-388,670),(-519,727)],b=[(-536,723),(-499,713),(-522,756)],t=[(-298,315,11,9),(-303,344,20,16),(-287,408,18,12)],f=(150,32)),
13:dict(l=[(-596,767),(-450,922),(-350,988),(-277,1010)],b=[(-309,991),(-302,998)],t=[(-582,778,34,16),(-554,812,18,14),(-525,842,16,12)],f=(130,28)),
14:dict(l=[(-229,945),(-312,729)],b=[(-298,719),(-289,745),(-315,760)],t=[(-229,945,18,9),(-243,933,18,10),(-222,913,18,7),(-271,823,22,14)],f=None),
15:dict(l=[(-382,692),(-265,655),(-140,605),(-100,540),(-88,448)],b=[(-80,470),(-65,455)],t=[(-368,688,30,8),(-312,672,22,12),(-265,660,16,10)],f=(150,34)),
16:dict(l=[(-133,387),(-90,365),(30,325),(110,255),(150,146)],b=[(122,160),(153,166),(158,179),(123,300)],t=[(-133,387,8,7),(-105,370,34,11),(-77,370,26,10),(-40,349,16,9)],f=(140,34)),
17:dict(l=[(72,78),(272,103)],b=[(283,122)],t=[(73,78,14,12),(99,76,15,12),(123,73,20,12),(147,76,14,9)],f=None),
18:dict(l=[(330,96),(215,5),(110,-85),(60,-215),(3,-266)],b=[(0,-277),(32,-275),(20,-253)],t=[(332,95,12,8),(326,30,16,9)],f=(150,34))}
def ring(m,eps=.8):
    cs,_=cv2.findContours(m.astype(np.uint8),cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE);c=max(cs,key=cv2.contourArea);P=c[:,0].astype(float)
    if len(P)>30:
        k=5;P=np.stack([sum(np.roll(P[:,j],s) for s in range(-k,k+1))/(2*k+1) for j in(0,1)],1)
    a=cv2.approxPolyDP(P.astype(np.float32)[:,None],eps,True)[:,0];return [yd(q) for q in a]
def disk(p,r):
    M=np.zeros(I.shape[:2],np.uint8);cv2.circle(M,px(p),int(r/RES),1,-1);return M>0
def near(M,p,mx=9):   # component nearest to p
    n,L,st,_=cv2.connectedComponentsWithStats(M.astype(np.uint8),connectivity=4);q=px(p);w=int(mx/RES);A=L[q[1]-w:q[1]+w+1,q[0]-w:q[0]+w+1];ys,xs=np.nonzero(A)
    if len(ys)==0:return None
    i=np.argmin((ys-w)**2+(xs-w)**2);return L==A[ys[i],xs[i]]
b,g,r=[cv2.GaussianBlur(I[...,k].astype(np.float32),(0,0),.8) for k in range(3)];s=b+g+r
SAND=(s>430)&(r>=g-8)&(r-b<75)&(r>135)
out={}
for h,d in H.items():
    G=d['l'][-1];K0=np.zeros(I.shape[:2],bool)
    bk=[]
    for p in d['b']:
        m=near(SAND&disk(p,20),p)
        if m is None or m.sum()*RES**2<12:print('no sand',h,p);continue
        m=cv2.morphologyEx(m.astype(np.uint8),cv2.MORPH_CLOSE,np.ones((5,5)))>0;K0|=m
        R=ring(m,.6)
        if not any(abs(R[0][0]-q[0][0])<1 and abs(R[0][1]-q[0][1])<1 for q in bk):bk.append(R)
    out[h]=dict(par=C[h-1][0],line=[list(p) for p in d['l']],bunkers=bk,t=d['t'],f=d['f'])
    # green: flood from the seed on colour (L,a,b), limited to 26 yd
    q=px(G);sd=lab[q[1]-5:q[1]+6,q[0]-5:q[0]+6].reshape(-1,3);mu=np.median(sd,0)
    best=None
    for tol in(7,9,11,13,15,18,21):
        D=np.sqrt(((lab-mu)*[.8,1.4,1.4])**2).sum(2);M=(D<tol)&disk(G,27)&~K0;M=cv2.morphologyEx(M.astype(np.uint8),cv2.MORPH_OPEN,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(11,11)))
        m=near(M,G)
        if m is None:continue
        a=m.sum()*RES**2
        cs,_=cv2.findContours(m.astype(np.uint8),0,1);c=max(cs,key=cv2.contourArea);sol=cv2.contourArea(c)/max(1,cv2.contourArea(cv2.convexHull(c)))
        if 250<a<900 and sol>.86:best=(tol,a,sol,m)
        if a>900:break
    if best:
        m=cv2.morphologyEx(best[3].astype(np.uint8),cv2.MORPH_CLOSE,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(17,17)));out[h]['green']=ring(m);print(h,'green tol',best[0],'area',round(best[1]),'sol',round(best[2],2),'bunkers',len(bk),'len',round(sum(math.dist(a,b) for a,b in zip(d['l'],d['l'][1:]))),'card',C[h-1][2])
    else:print(h,'NO GREEN',[round(v) for v in mu],'bunkers',len(bk),'len',round(sum(math.dist(a,b) for a,b in zip(d['l'],d['l'][1:]))),'card',C[h-1][2])
json.dump({'holes':out,'water':[]},open(T+'auto.json','w'))
