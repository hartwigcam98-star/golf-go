import json,re,base64,numpy as np
S='/tmp/claude-0/-home-claude-golf-go/9e6b1165-c303-5fb1-9c5a-40c6a3a935de/scratchpad/';f='/home/claude/golf-go/data/COURSE_WPG.js'
s=open(f).read();C=json.load(open(S+'wpg_new.json'))
d=json.JSONDecoder()
def rep(k,L):
    global s
    m=re.search(r'"?%s"?:\['%k,s);i=m.end()-1;old,e=d.raw_decode(s[i:]);s=s[:i]+json.dumps(L,separators=(',',':')).replace('.0]',']').replace('.0,',',')+s[i+e:]
P=C['polys'];B=P['bunker'];F=P['fairway'];R=P['rough']
bb=lambda Q:[round(g(q[i] for q in Q)) for g in(min,max) for i in(0,1)]
assert bb(B[5])==[270,30,276,34] and bb(B[19])==[-212,308,-204,312] and bb(F[16])==[329,43,363,72] and bb(F[12])==[-338,187,-159,254]
B=[q for i,q in enumerate(B) if i not in(5,19)]      # cart path ends read as sand
B+=[[[-304.5,180],[-301,177.8],[-297.5,179],[-297.2,184],[-299,191],[-301.5,196],[-304.5,196],[-306.3,192],[-305.5,185]],   # 3, right of the fairway
    [[199.5,127.5],[202.5,126.3],[204.6,128],[204.3,134],[206,140],[205.5,145],[202,146],[198.8,143],[197.8,138],[195.2,136],[196.5,132.5],[199,131]],   # 8, the second one left
    [[331,50],[335,48.5],[336.5,54],[339.5,57],[337,59.5],[332,59.5],[331,55]],   # 8, short of the green
    [[-44.3,-346.5],[-42,-348],[-39.5,-347],[-38.6,-343],[-36.6,-338.8],[-36.8,-336.5],[-41,-336],[-43,-339],[-44.5,-342.5]]]   # 18, left of the green
up=[[-181,187],[-200,184],[-235,186],[-265,189],[-292,193],[-312,198],[-323,206],[-324.5,216],[-331,223.5]]
q=F[12];F[12]=q[:5]+[[-180.5,188]]+up+q[8:]
F=[x for i,x in enumerate(F) if i!=16]
R=R+[[[304,45],[322,36],[335,29],[338,40],[331,47],[329,58],[315,60]],[[-373,262],[-355,248],[-325,250],[-318,262],[-325,280],[-345,285],[-358,278]]]   # mown, not fairway: by 8's green, before 3's
rep('bunker',B);rep('fairway',F);rep('rough',R)
for a,b in(('"line":[[-51.5,205.5],[-420.6,291.5]]','"line":[[-51.5,205.5],[-285,207],[-420.6,291.5]]'),('"line":[[-245,-9.8],[229,-34]]','"line":[[-245,-9.8],[60,-62],[229,-34]]')):
    assert s.count(a)==1,a;s=s.replace(a,b)
open(f,'w').write(s)
# the marsh inside 8's bend: cattails, as a 2-yd grid (REEDS)
M=[(282,128),(292,124),(302,116),(316,108),(335,101),(352,97),(368,97),(385,108),(394,122),(388,135),(378,148),(368,165),(356,178),(340,192),(322,206),(306,216),(296,226),(284,234),(268,232),(254,222),(250,208),(256,190),(262,168),(268,150),(276,138)]
x0,y0,nx,ny=240,90,80,76;G=np.zeros((ny,nx),int);rs=np.random.RandomState(8)
def ins(x,y):
    c=False
    for a,b in zip(M,M[1:]+M[:1]):
        if (a[1]>y)!=(b[1]>y) and x<(b[0]-a[0])*(y-a[1])/(b[1]-a[1])+a[0]:c=not c
    return c
for j in range(ny):
    for i in range(nx):
        x,y=x0+2*i+1,y0+2*j+1;n=np.sin(x*.11+1.3)*np.sin(y*.09-.4)+.6*np.sin(x*.05-y*.07)
        if ins(x,y) and rs.rand()<.62+.3*n:G[j,i]=int(np.clip(15+4*n+rs.randint(-2,3),10,22))
v=G.ravel();o=bytearray()
def vi(x):
    while True:
        b=x&127;x>>=7
        if x:o.append(b|128)
        else:o.append(b);break
i=0
while i<len(v):
    j=i
    while j<len(v) and v[j]==0:j+=1
    if j>=len(v):break
    k=j
    while k<len(v) and v[k]==v[j]:k+=1
    vi(j-i);vi(k-j);o.append(int(v[j]));i=k
t='/home/claude/golf-go/trees.js';q=open(t).read();assert '"whispering":{"x0"' not in q and q.count('const REEDS={')==1
q=q.replace('const REEDS={','const REEDS={"whispering":'+json.dumps(dict(x0=x0,y0=y0,st=2,nx=nx,ny=ny,d=base64.b64encode(bytes(o)).decode()),separators=(',',':'))+',');open(t,'w').write(q);print('reed cells',(v>0).sum())
f='/home/claude/golf-go/src/terrain-height.js';s=open(f,encoding='utf-8',newline='').read();i=s.index('const TB_WPG=');j=s.index('\n',i);L=s[i:j]
for a,b in(("A 379-yard par 4 that plays straight away.","A 394-yard par 4 that bends gently left near the green."),("A 475-yard par 5 that plays straight away.","A 481-yard par 5 that bends gently right.")):
    assert L.count(a)==1,a;L=L.replace(a,b)
open(f,'w',encoding='utf-8',newline='').write(s[:i]+L+s[j:])
f='/home/claude/golf-go/index.html';s=open(f,encoding='utf-8',newline='').read();i=s.index('{id:"2027-01-01-wpgtees"');j=s.index('\n',i)
s=s[:i]+'{id:"2027-01-01-wpgtees",date:"Jan 1, 2027",title:"Whispering Pines, closer to the real course",items:["Eight holes (2 to 8, and 15) now start from the real tee pads, measured from the survey and aerial photos. No more tree in front of you on 4 and 7.","The woods are thick now: about 2,000 more trees where the survey shows them, with leaves and dirt underneath.","Missing bunkers added on 3, 8 and 18, the marsh on 8, and the full fairway on 3."]},'+s[j:];open(f,'w',encoding='utf-8',newline='').write(s)
