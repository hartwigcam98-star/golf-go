"""mkbake.py [golf-go dir] : write b10/bake.js from b10/light/<course>/bounds.json (+ hNN.webp), b10/club/<id>.js and b10/club_ver.json"""
import json, glob, os, sys
G = (sys.argv[1] if len(sys.argv) > 1 else '/home/claude/golf-go') + '/b10'
L = ["/* Blender upgrade: per-course data (pipeline/blender/mkbake.py). courses[id].holes[index] = this hole's light baked in Cycles",
     "   (R sun, G sky) with its bounds [x0, y0, w, h]; clubs[id] = version of b10/club/<id>.js (the game's clubhouse run through Blender).",
     "   k = [sun, sky strength]; mt:1 = baked with the measured trees (the game uses a course's baked light only when it matches the trees shown). */",
     "window.B10BAKE={k:[.9,.8],", "courses:{"]
# light_ver.json {course: n}: raise a course's number when its light is baked again, so phones don't keep the old pictures
LV = json.load(open(G + '/light_ver.json')) if os.path.exists(G + '/light_ver.json') else {}
for d in sorted(glob.glob(G + '/light/*/bounds.json')):
    c = d.split('/')[-2]; B = json.load(open(d)); hs = []
    mt = os.path.exists('%s/light/%s/mt.json' % (G, c))   # baked with the measured trees (pipeline/courses/treelidar): mt.json from newcourse.sh bake
    for k in sorted(B, key=int):
        if os.path.exists('%s/light/%s/h%02d.webp' % (G, c, int(k) + 1)):
            hs.append("%s:{b:[%s],png:'b10/light/%s/h%02d.webp?v=%d'}" % (k, ','.join('%g' % v for v in B[k]), c, int(k) + 1, LV.get(c, 2 if mt else 1)))
    if hs: L.append("%s:{%sholes:{%s}}," % (c, 'mt:1,' if mt else '', ','.join(hs)))
L.append("},")
ids = sorted(os.path.basename(f)[:-3] for f in glob.glob(G + '/club/*.js'))
V = json.load(open(G + '/club_ver.json')) if os.path.exists(G + '/club_ver.json') else {}
L.append("clubs:{" + ','.join('%s:%d' % (i, V.get(i, 1)) for i in ids) + "}};")
open(G + '/bake.js', 'w').write('\n'.join(L) + '\n'); print('courses', sum(1 for l in L if l.endswith('}}},')), 'clubs', len(ids))
