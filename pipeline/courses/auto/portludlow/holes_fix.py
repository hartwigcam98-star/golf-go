"""Jan 1 2027, from the 0.5 yd aerial (Cam): hole 3's pond to its real shore, 4 and 13's fairways in the two pieces they really have (rough between), and
the second, rougher outlines of 4's pond and the clubhouse pond dropped (they put water on the sand and the banks). Course yards.
Run after setting.py (or build_course.py); safe to run again.   python3 holes_fix.py"""
import json,os,math,numpy as np,cv2
R=os.path.abspath(__file__).split('/pipeline/')[0]+'/data/';J=lambda o:json.dumps(o,separators=(',',':'));K=5   # raster at 0.2 yd
def cen(p):
    m=cv2.moments(np.array(p,np.float32).reshape(-1,1,2));return m['m10']/m['m00'],m['m01']/m['m00']
c=open(R+'COURSE_PLU.js').read();a=c.index('polys:{');b=c.index('},paths:',a)+1;P=json.loads(c[a+6:b])
POND3=[[97,-997],[98,-1001],[106,-1002],[116,-1003],[118,-1008],[118,-1015],[124,-1014],[130,-1014],[133,-1019],[134,-1024],[138,-1021],[145,-1020],[150,-1023],[153,-1028],[158,-1033],[161,-1032],[164,-1027],[168,-1025],[169,-1018],[165,-1013],[159,-1010],[147,-1009],[142,-1007],[140,-1001],[128,-1000],[121,-994],[110,-993],[100,-994]]
near=lambda p,x,y,d:math.hypot(cen(p)[0]-x,cen(p)[1]-y)<d
def ponds(L,course):
    out=[]
    for p in L:
        if near(p,127,-1008,9):
            if course and POND3 not in out:out.append(POND3)
            continue
        if any(q is not p and near(q,*cen(p),16) and len(q)>len(p) for q in L) and (near(p,395,-1018,16) ):continue
        if near(p,-115,-228,3) and any(near(q,-108,-227,3) and q is not p for q in L):continue
        out.append(p)
    return out
P['water']=ponds(P['water'],True)
s=open(R+'SURR_PLU.js').read();i=s.index('{');j=s.rindex('}')+1;S=json.loads(s[i:j]);n0=S.get('bay',len(S['polys']['water']));old=S['polys']['water'][:n0]
keep=[p for p in old if not near(p,395,-1018,16) and not near(p,-115,-228,12)];S['polys']['water']=keep+S['polys']['water'][n0:];S['bay']=len(keep);open(R+'SURR_PLU.js','w').write(s[:i]+J(S)+s[j:])
ker=lambda r:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*int(r*K)+1,)*2)
def split(x,y,parts,minus=None):   # parts: (point, direction, from, to) = the stretch of the fairway between two distances along that direction
    k=[i for i,p in enumerate(P['fairway']) if near(p,x,y,14)]
    if len(k)!=1:print('already split',x,y);return
    f=np.array(P['fairway'].pop(k[0]));o=f.min(0)-10;w,h=((f.max(0)-o+10)*K).astype(int)
    def mask(p):
        m=np.zeros((h,w),np.uint8);cv2.fillPoly(m,[np.round((np.array(p,float)-o)*K).astype(np.int32)],1);return m
    def rings(m,amin,eps=.3):
        cs,_=cv2.findContours(m,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE);cs=[c for c in cs if cv2.contourArea(c)>amin*K*K]
        return [[[round(float(a/K+o[0]),1),round(float(b/K+o[1]),1)] for a,b in cv2.approxPolyDP(c,eps*K,True)[:,0]] for c in sorted(cs,key=cv2.contourArea,reverse=True)]
    f0=mask(f);m=f0&(1-mask(minus)) if minus else f0;Y,X=np.mgrid[0:h,0:w];got=np.zeros_like(f0)
    for(px,py),u,lo,hi in parts:
        s=(X/K+o[0]-px)*u[0]+(Y/K+o[1]-py)*u[1];g=cv2.morphologyEx(m&((s>lo)&(s<hi)).astype(np.uint8),cv2.MORPH_OPEN,ker(5))
        r=rings(g,100)[0];P['fairway'].append(r);got|=mask(r)
    P['rough']+=rings(cv2.dilate(f0&(1-got),ker(1.5)),12)
    print('split',x,y,round(got.sum()/K/K),'of',round(f0.sum()/K/K),'sq yd')
u4=(.86,.51);split(312,-1003,[((187,-1062),(1,0),0,126),((338,-985),u4,0,400)])
u13=(.80,.60);split(-418,941,[((-500,862),u13,0,136),((-366,978),u13,0,200)],[(-436,914),(-360,930),(-362,962),(-392,953),(-414,944)])
open(R+'COURSE_PLU.js','w').write(c[:a+6]+J(P)+c[b:]);print({k:len(v) for k,v in P.items()})
