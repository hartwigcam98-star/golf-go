"""Florida look pass (Dec 29 2026, from photos of the courses): writes the mown rough (mown.py) and, for Lake Jovita, the ponds OSM only has as
"wetland" into data/COURSE_*.js and data/SURR_*.js.   usage: python3 florida_look.py SUF rough.json [water.json]
water.json: {"drop":[indexes of course water to replace],"add":[[[x,y],..],..]}   Safe to run again: earlier rough is replaced, water only added once."""
import json,re,sys
G='/home/claude/golf-go/data/';suf=sys.argv[1];r=json.load(open(sys.argv[2]));J=lambda o:json.dumps(o,separators=(',',':'))
f=G+f'COURSE_{suf}.js';s=open(f).read();i=s.index('polys:{');j=s.index('},paths:',i)+1;p=json.loads(s[i+6:j]);p['rough']=r
if len(sys.argv)>3:
    w=json.load(open(sys.argv[3]))
    if not any(q in p['water'] for q in w['add']):
        p['water']=[q for k,q in enumerate(p['water']) if k not in w['drop']]+w['add']
        g=G+f'SURR_{suf}.js';u=open(g).read();a=u.index('"water":[');u=u[:a]+'"water":['+','.join(J([[round(x),round(y)] for x,y in q]) for q in w['add'])+','+u[a+9:];open(g,'w').write(u)
s=s[:i+6]+J(p)+s[j:];open(f,'w').write(s);print(suf,'rough',len(r),'water',len(p['water']))
