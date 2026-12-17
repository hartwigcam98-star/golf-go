"""Mature loblolly pine (Pinus taeda) prototypes for the game, in the same format as treegen.py ('gpine|v|bark/mass/leaf').

  python3 pinegen.py out.npz            (pure numpy; Blender then bakes the light into the colours: bake_trees.py)

Form, from the dendrology references (Gymnosperm Database, Virginia Tech, UF/IFAS):
  - 30-35 m tall, one straight bole that self-prunes: clear of live branches for the lower half or more
  - crown oval to domed, flattening with age, open and irregular: a few long, stout limbs, the lower ones spreading
    near-horizontal and turning up at the ends, the upper ones ascending
  - foliage in dense tufts at the ends of the limbs and branchlets (long needles, bundles of 3), sky showing between them
  - bark reddish-brown in big flat scaly plates; a few short dead stubs on the bole below the crown
Frame: the game's (x, y up, z), yards. Prototype height ~30 (the game rescales each tree to its measured height and
crown radius, and reshapes the crown base to the measured one).
"""
import sys, math, json
import numpy as np
from treegen import hexc, nrm, RECT, ico0

S = dict(H=26.0, trunkR=.4, cols=['#34532a', '#4f7334', '#789845'], bark='#6e4a36', cell=10)

def tube(out, P, R, col, sides=8):
    """a tapered tube along points P (n,3) with radii R (n): bark rows (pos nor col uv)"""
    P = np.asarray(P, float); n = len(P)
    T = [nrm(P[min(k + 1, n - 1)] - P[max(k - 1, 0)]) for k in range(n)]
    u = np.cross(T[0], [0, 1, 0]) if abs(T[0][1]) < .95 else np.cross(T[0], [1, 0, 0]); u = nrm(u)
    fr = []
    for k in range(n):
        if k: u = nrm(u - np.dot(u, T[k]) * T[k])
        fr.append((u, np.cross(T[k], u)))
    Ur = max(1, round(2 * math.pi * R[0] / .8)); v0 = 0.0
    for k in range(n - 1):
        L = np.linalg.norm(P[k + 1] - P[k]); vt = v0 + L / (2 * math.pi * max(R[0], .05) / Ur)
        for s in range(sides):
            a0, a1 = s / sides * 2 * math.pi, (s + 1) / sides * 2 * math.pi
            ring = lambda kk, a: fr[kk][0] * math.cos(a) + fr[kk][1] * math.sin(a)
            c00, c01, c10, c11 = ring(k, a0), ring(k, a1), ring(k + 1, a0), ring(k + 1, a1)
            Pq = [P[k] + c00 * R[k], P[k] + c01 * R[k], P[k + 1] + c11 * R[k + 1], P[k + 1] + c10 * R[k + 1]]
            Nq = [c00, c01, c11, c10]
            UV = [[s / sides * Ur, v0], [(s + 1) / sides * Ur, v0], [(s + 1) / sides * Ur, vt], [s / sides * Ur, vt]]
            for q in (0, 2, 1, 0, 3, 2): out.append([*Pq[q], *Nq[q], *col, *UV[q]])
        v0 = vt

def card(out, C, u, v, nn, col, cell):
    u0, vt, u1, vb = RECT[cell]
    Pq = [C - u - v, C + u - v, C + u + v, C - u + v]; UV = [[u0, vb], [u1, vb], [u1, vt], [u0, vt]]
    for q in (0, 1, 2, 0, 2, 3): out.append([*Pq[q], *nn, *col, *UV[q]])

def tuft(leaf, mass, C, d, rt, R, cols, H, core=True):
    """a needle tuft at a branch end: cards fanned round the tip, facing out and up (a pom-pom of long needles)"""
    lo, base, hi = cols
    n = int(R.integers(11, 16))
    side = nrm(np.cross(d, [0, 1, 0])) if abs(d[1]) < .95 else np.array([1., 0, 0])
    up = np.cross(side, d)
    for j in range(n):
        # a rough ball of needle sprays round the tip, fuller on the outer and upper side
        o = nrm(R.normal(0, 1, 3) + d * .9 + np.array([0, .35, 0]))
        cc = C + o * rt * R.uniform(.15, .5)
        nn = nrm(o * .7 + np.array([0, .45, 0]) + R.normal(0, .25, 3))
        t1 = np.cross(nn, [0, 1, 0]); t1 = nrm(t1) if np.linalg.norm(t1) > .1 else np.array([1., 0, 0]); t2 = np.cross(nn, t1)
        ang = R.uniform(0, 2 * math.pi)
        sz = rt * R.uniform(.42, .62)
        u = (t1 * math.cos(ang) + t2 * math.sin(ang)) * sz; v = (t1 * -math.sin(ang) + t2 * math.cos(ang)) * sz
        k = np.clip(cc[1] / H, 0, 1) * .45 + max(0, np.dot(o, [0, 1, 0])) * .35 + R.random() * .2
        col = (lo + (base - lo) * (k / .5) if k < .5 else base + (hi - base) * min(1, (k - .5) / .5)) * R.uniform(.9, 1.1)
        card(leaf, cc, u, v, nn, col, S['cell'])
    if core:
        sd = np.array([rt * .3, rt * .22, rt * .3])
        for tri in ico0():
            for vv in tri:
                P = C + vv * sd * (1 + .2 * (R.random() - .5)) + np.array([0, rt * .05, 0])
                kk = np.clip(vv[1] * .5 + .5, 0, 1)
                mass.append([*P, *nrm(vv / sd), *((lo * .75 + (base - lo * .75) * kk) * (.5 + .3 * kk))])

def build(seed, V):
    R = np.random.default_rng(seed)
    cols = [hexc(c) for c in S['cols']]; bk = hexc(S['bark'])
    H = S['H'] * R.uniform(.95, 1.05); cb = H * V.get('cb', .55)
    trunk, limbs, leaf, mass = [], [], [], []
    # the bole: straight, a little sinuous, a slight lean; root flare at the foot
    la = R.uniform(0, 2 * math.pi); lean = np.array([math.cos(la), 0, math.sin(la)]) * R.uniform(.2, .7)
    ys = np.concatenate([[0, .35, .8], np.arange(1.6, H * .97, 1.6), [H * .97]])
    wob = np.cumsum(R.normal(0, .06, (len(ys), 3)) * np.array([1, 0, 1]), axis=0) * .6
    axis = lambda y: lean * (y / H) ** 1.3 + np.interp(y, ys, wob[:, 0]) * np.array([1, 0, 0]) + np.interp(y, ys, wob[:, 2]) * np.array([0, 0, 1]) + np.array([0, y, 0])
    P = np.array([axis(y) for y in ys]); rad = S['trunkR'] * (1 - ys / H) ** .75 + .04 + .26 * np.exp(-ys / .5)
    tube(trunk, P, rad, bk, sides=9)
    # dead stubs on the bole below the crown (self-pruned branches)
    for _ in range(int(R.integers(3, 7))):
        y = R.uniform(H * .28, cb * .97); a = R.uniform(0, 2 * math.pi); d = np.array([math.cos(a), R.uniform(-.15, .15), math.sin(a)])
        b0 = axis(y); tube(limbs, [b0, b0 + d * R.uniform(.5, 1.3)], [.07, .025], bk * .82, sides=4)
    # limbs: phyllotaxis up the crown; lower ones long and spreading, turning up at the ends, upper ones short and ascending
    n = int(R.integers(13, 19)) if V.get('shape') != 'sparse' else int(R.integers(9, 12))
    Lmax = V.get('reach', 5.4)
    a = R.uniform(0, 2 * math.pi)
    tips = []
    for i in range(n):
        t = (i + R.uniform(.1, .9)) / n; y = cb + t * (H * .96 - cb)
        a += math.radians(137.5) + R.uniform(-.5, .5)
        if V.get('shape') == 'flat': L = Lmax * (.75 + .25 * (1 - t) ** .5) * R.uniform(.75, 1.1) * (.7 if t > .85 else 1)
        elif V.get('shape') == 'oval': L = Lmax * (.4 + .6 * math.sin(math.pi * (.15 + .7 * (1 - t)))) * R.uniform(.75, 1.1)
        else: L = Lmax * (.45 + .55 * (1 - t) ** .7) * R.uniform(.7, 1.15)
        if V.get('lop') is not None:   # one-sided crown (crowded or wind-shaped): longer limbs toward lop
            L *= 1 + .35 * math.cos(a - V['lop'])
        el = math.radians(R.uniform(5, 20) + 45 * t)
        d0 = np.array([math.cos(a) * math.cos(el), math.sin(el), math.sin(a) * math.cos(el)])
        b0 = axis(y); m1 = b0 + d0 * L * .45 + np.array([0, -.15 * L * (1 - t) * .3, 0])
        m2 = b0 + d0 * L * .8 + np.array([0, .08 * L, 0]); e = b0 + d0 * L + np.array([0, .22 * L * (1 - t * .5), 0]) + R.normal(0, .2, 3)
        r0 = .07 + .1 * (L / Lmax) * (1 - t * .5)
        tube(limbs, [b0, m1, m2, e], [r0, r0 * .7, r0 * .45, .035], bk, sides=5 if r0 > .1 else 4)
        tips.append((e, nrm(e - m2), 1.15 + .35 * (1 - t)))
        # branchlets near the end, each with its own tuft
        for _ in range(int(R.integers(2, 5)) if L > 2.5 else 1):
            f = R.uniform(.45, .9); s0 = b0 + (e - b0) * f + np.array([0, .1 * L * f * f, 0])
            ha = a + R.choice([-1, 1]) * R.uniform(.5, 1.2); bl = R.uniform(.9, 2.2) * (L / Lmax) ** .5
            bd = nrm(np.array([math.cos(ha), R.uniform(.15, .6), math.sin(ha)])); be = s0 + bd * bl
            tube(limbs, [s0, be], [.045, .02], bk, sides=3)
            tips.append((be, bd, R.uniform(.85, 1.2)))
    # leader tuft at the top, and a few tufts on the upper bole between limbs
    tips.append((axis(H * .99), np.array([0, 1., 0]), 1.0))
    for _ in range(3):
        y = R.uniform(H * .8, H * .95); a2 = R.uniform(0, 2 * math.pi); dd = np.array([math.cos(a2), .4, math.sin(a2)])
        tips.append((axis(y) + nrm(dd) * .6, nrm(dd), .8))
    for C, d, rt in tips: tuft(leaf, mass, C, d, rt, R, cols, H, core=rt > .95)
    bark = trunk + limbs
    trunkN = len(trunk) * 11
    return dict(bark=np.array(bark, np.float32).reshape(-1, 11), mass=np.array(mass, np.float32).reshape(-1, 9),
                leaf=np.array(leaf, np.float32).reshape(-1, 11), trunkN=trunkN)

VARIANTS = [{'shape': 'dome'}, {'shape': 'flat', 'cb': .6}, {'shape': 'oval', 'cb': .5}, {'shape': 'dome', 'lop': 1.0, 'cb': .58},
            {'shape': 'sparse', 'cb': .62, 'reach': 4.7}, {'shape': 'flat', 'lop': 3.8}]

if __name__ == '__main__':
    out, meta = {}, {}
    name = 'gpine'
    for v, VV in enumerate(VARIANTS):
        g = build(9001 + v * 131, VV)
        for k in ('bark', 'mass', 'leaf'): out['%s|%d|%s' % (name, v, k)] = g[k]
        meta['%s|%d' % (name, v)] = dict(trunkN=g['trunkN'], nodes=0, tris=(len(g['bark']) + len(g['mass']) + len(g['leaf'])) // 3, snag=False)
        print(name, v, meta['%s|%d' % (name, v)], 'bark', len(g['bark']) // 3, 'mass', len(g['mass']) // 3, 'leaf', len(g['leaf']) // 3, flush=True)
    dst = sys.argv[1] if len(sys.argv) > 1 else 'pines.npz'
    np.savez_compressed(dst, **out); json.dump(meta, open(dst.replace('.npz', '.json'), 'w'), indent=1)
