"""Port Ludlow's own ground colour: the native grass greener and darker (forest edge, not prairie). Run after inject_auto."""
import json
p='/home/claude/golf/work/index.html';s=open(p).read();i=s.index('const TURF=');j=s.index('\n',i);T=json.loads(s[i+11:j].rstrip(';'));T['portludlow'].update(fe=[16,1.0,.76],k=[1.0,1.0,1.0,.5]);open(p,'w').write(s[:i]+'const TURF='+json.dumps(T,separators=(',',':'))+';'+s[j:]);print('turf ok')
