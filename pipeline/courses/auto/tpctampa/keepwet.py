"""TPC Tampa Bay one-off: the 2011 scan has almost no ground returns under the dense swamp wood, so tree_all's "wet" test
(no ground within 8 m and not green) dropped ~11k real crowns. Keep those crowns unless they sit over mapped open water
(course water + surroundings water) or within 3 yd of it. Rewrites <dir>/<key>/L.json the way refilter.py does.
usage: python3 keepwet.py /tmp/td tpctampa"""
import numpy as np, json, sys, os, base64, cv2
sys.path.insert(0, '/home/claude/golf-go/pipeline/courses/treelidar')
D, k = sys.argv[1], sys.argv[2]
C = dict(np.load(os.path.join(D, k, 'crowns.npz'))); YD = 1.09361
area, top, sd, exg, L = C['area'], C['h'], C['sd'], C['exg'], C['L']
havep = L > 0
roof = havep & (exg < 0.06) & (L > 0.25) & (sd < 1.5)
flat = (sd < 0.45) & (area > 40)
wet = (C['gd'] > 8) & (exg < 0.1)
base = ~roof & ~flat & (area >= 8) & (top >= 3) & (top <= 45)
# water mask in course yards (1 yd cells)
G = '/home/claude/golf/auto/' + k + '/'
W = json.load(open(G + k + '_surr.json'))['polys']['water'] + json.load(open(G + k + '_course.json'))['polys']['water']
xy = C['xy']; x0, y0 = np.floor(xy.min(0)) - 5; x1, y1 = np.ceil(xy.max(0)) + 5
M = np.zeros((int(y1 - y0) + 1, int(x1 - x0) + 1), np.uint8)
for P in W:
    a = np.array(P, np.float64); cv2.fillPoly(M, [np.round(a - [x0, y0]).astype(np.int32)], 1)
M = cv2.dilate(M, np.ones((7, 7), np.uint8))
ix = np.clip(np.round(xy[:, 0] - x0).astype(int), 0, M.shape[1] - 1); iy = np.clip(np.round(xy[:, 1] - y0).astype(int), 0, M.shape[0] - 1)
overw = M[iy, ix] > 0
keep = base & (~wet | ~overw)
print(k, 'old keep', int((base & ~wet).sum()), 'wet', int(wet.sum()), 'wet over water', int((wet & overw).sum()), 'new keep', int(keep.sum()))
q = lambda a, t: base64.b64encode(np.ascontiguousarray(a).astype(t).tobytes()).decode()
cr = C['cr'][keep] * YD; h = C['h'][keep] * YD; cb = C['cb'][keep] * YD; cn = C['con'][keep]
old = json.load(open(os.path.join(D, k, 'L.json')))
Lj = dict(n=int(keep.sum()), xy=q(np.round(xy[keep] * 2).clip(-32767, 32767), np.int16), r=q(np.minimum(127, np.round(cr * 10)) + cn * 128, np.uint8),
          h=q(np.minimum(255, np.round(h * 4)), np.uint8), cb=q(np.minimum(255, np.round(cb * 4)), np.uint8), scan=old.get('scan'))
json.dump(Lj, open(os.path.join(D, k, 'L.json'), 'w')); print(k, old['n'], '->', Lj['n'])
