import json,numpy as np,cv2
f='/home/claude/golf/auto/lakejovitasouth/lakejovitasouth_surr.json';S=json.load(open(f));C=json.load(open(f.replace('_surr','_course')))
M=[np.array(p,float) for p in json.load(open('/tmp/ljs_rough.json'))]+[np.array(p,float) for q in('fairway','green','tee') for p in C['polys'][q]]
A=np.vstack(M);x0,y0=np.floor(A.min(0)-20);x1,y1=np.ceil(A.max(0)+20)
out=[];n=0
def cut(w):
    P=np.array(w,float);a=np.floor(P.min(0))-3;b=np.ceil(P.max(0))+3;W,H=(b-a).astype(int)
    m=np.zeros((H,W),np.uint8);cv2.fillPoly(m,[np.round(P-a).astype(np.int32)],1);z=np.zeros_like(m)
    for q in M:cv2.fillPoly(z,[np.round(q-a).astype(np.int32)],1)
    z=cv2.dilate(z,np.ones((3,3),np.uint8))
    if (m&z).sum()<60:return None
    m=cv2.morphologyEx(m&(1-z),cv2.MORPH_OPEN,np.ones((5,5),np.uint8));o=[]
    def rec(x,y,ww,hh):
        s=m[y:y+hh,x:x+ww]
        if not s.any():return
        cs,hr=cv2.findContours(s.copy(),cv2.RETR_CCOMP,cv2.CHAIN_APPROX_NONE)
        if any(q[3]>=0 and cv2.contourArea(c)>60 for c,q in zip(cs,hr[0])) and max(ww,hh)>24:
            if ww>hh:rec(x,y,ww//2,hh);rec(x+ww//2,y,ww-ww//2,hh)
            else:rec(x,y,ww,hh//2);rec(x,y+hh//2,ww,hh-hh//2)
            return
        for c,q in zip(cs,hr[0]):
            if q[3]>=0 or cv2.contourArea(c)<120:continue
            c=cv2.approxPolyDP(c,1.5,True)[:,0]
            if len(c)>2:o.append([[int(a[0]+x+u),int(a[1]+y+v)] for u,v in c])
    rec(0,0,W,H);return o
for w in S['polys']['wood']:
    o=cut(w)
    if o is None:out.append(w)
    else:n+=1;out+=o
print('woods cut',n,len(S['polys']['wood']),'->',len(out));S['polys']['wood']=out;json.dump(S,open(f,'w'),separators=(',',':'))
