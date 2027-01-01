import json,base64,numpy as np
S='/tmp/claude-0/-home-claude-golf-go/9e6b1165-c303-5fb1-9c5a-40c6a3a935de/scratchpad/';f='/home/claude/golf-go/trees.js'
import subprocess
s=subprocess.run(['git','-C','/home/claude/golf-go','show','87ba21cd:trees.js'],capture_output=True).stdout.decode()
L=np.load(S+'L.npz');F=json.load(open(S+'fill.json'));A=np.array(F)
con=[int(L['con'][np.argmin(np.hypot(*(L['xy']-a[:2]).T))]) for a in A]
i=s.index('"whispering":{"n":');j=s.index('"L":',i)+4;O,e=json.JSONDecoder().raw_decode(s[j:])
q=lambda a,t:base64.b64encode(np.ascontiguousarray(a).astype(t).tobytes()).decode();d=lambda k,t:np.frombuffer(base64.b64decode(O[k]),t)
W=np.array(json.load(open(S+'widen.json')));r0=np.concatenate([d('r','u1')&127,np.round(A[:,2]*10)]);c0=np.concatenate([d('r','u1')>>7,np.array(con)]);r1=np.minimum(127,np.round(r0*W))+c0*128
N=dict(n=O['n']+len(A),xy=q(np.concatenate([d('xy','<i2'),np.round(A[:,:2]*2).ravel()]),'<i2'),r=q(r1,'u1'),h=q(np.concatenate([d('h','u1'),np.round(A[:,3]*4).clip(0,255)]),'u1'),cb=q(np.concatenate([d('cb','u1'),np.round(A[:,4]*4)]),'u1'))
assert set(O)==set(N),O.keys();s=s[:j]+json.dumps(N,separators=(',',':'))+s[j+e:];open(f,'w').write(s);print(O['n'],'->',N['n'])
