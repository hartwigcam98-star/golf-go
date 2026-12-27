#!/usr/bin/env python3
"""Dream courses for the Unity app: python3 pipeline/dream/build.py [repo]   (see README.md)

For each course in dream.json, writes
  unity/Assets/Courses/<id>/hNN*        each picked hole's own files, copied from its course and renumbered (the "hole" number in hNN.json too)
  unity/Assets/Courses/<id>/hNN_<tex>   that course's ground textures and flag, per hole (the game reads them per hole when tips.json has "mix")
  unity/Assets/Courses/<id>/h19*        the driving range of the course named "range", with its textures
  unity/Assets/Courses/<id>/light_bounds.json   each hole's baked-light rect, renumbered
  unity/Assets/Resources/<id>/tips.json  name, card (par, yards), three tee sets, per hole: tip, town, sound region, desert, cover
  unity/Assets/Resources/<id>/hero.jpg   three of its holes' course pictures side by side
and adds the course to Resources/courses.json (state "DR": the home screen's Dream courses) and Resources/pins_v3.json and pins_v4.json.
The copied hole files are the same bytes as their courses' (only hNN.json's hole number changes), so the sim parity cases of the
source courses cover them.
"""
import json, os, re, shutil, sys

REPO = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), '..', '..'))
A = os.path.join(REPO, 'unity', 'Assets')
SPEC = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'dream.json')))
COURSE_TEX = ['det_short', 'det_rough', 'det_fescue', 'det_sand', 'turf_g', 'turf_s', 'surround', 'turf_gn', 'turf_sn', 'flag']
TEE_SETS = [('Back tees', '#1b1b1b'), ('Middle tees', '#f4f4f0'), ('Forward tees', '#d9ae2f')]


def src_dir(cid):
    d = os.path.join(A, 'Courses', cid)
    return d if os.path.isdir(d) else os.path.join(A, 'Resources', cid)   # (Troy Burne ships in the app)


def tips_of(cid):
    return json.load(open(os.path.join(A, 'Resources', cid, 'tips.json')))


def copy_hole(cid, n, out, m):
    """the hole's own files (hNN*, hNN_*) and its course's textures and flag, as hole m"""
    sd, a, b = src_dir(cid), 'h%02d' % n, 'h%02d' % m
    got = 0
    for f in sorted(os.listdir(sd)):
        if f.endswith('.meta') or not (f.startswith(a + '.') or f.startswith(a + '_')):
            continue
        dst = os.path.join(out, b + f[len(a):])
        if f == a + '.json':
            s = open(os.path.join(sd, f)).read()
            s2, k = re.subn(r'^\{"course":"([^"]*)","hole":%d,' % n, lambda q: '{"course":"%s","hole":%d,' % (q.group(1), m), s, count=1)
            if k != 1:
                raise SystemExit('%s %s: unexpected start of the hole file' % (cid, f))
            open(dst, 'w').write(s2)
        else:
            shutil.copyfile(os.path.join(sd, f), dst)
        got += 1
    if not os.path.exists(os.path.join(out, b + '.json')) or not os.path.exists(os.path.join(out, b + '_sim.json')):
        raise SystemExit('%s hole %d: missing hole files' % (cid, n))
    for t in COURSE_TEX:
        hit = [f for f in os.listdir(sd) if os.path.splitext(f)[0] == t and not f.endswith('.meta')]
        if hit:
            shutil.copyfile(os.path.join(sd, hit[0]), os.path.join(out, b + '_' + t + os.path.splitext(hit[0])[1]))
    return got


def tee_triplet(T, n, k):
    """tee set k of course T at its hole n: [dx, dy, yards] (the nearest set it has)"""
    s = T.get('teeSets') or []
    if not s:
        return [0, 0, T['yards'][n - 1]]
    h = s[min(k, len(s) - 1)]['h']
    return h[(n - 1) * 3:(n - 1) * 3 + 3]


def hero(holes, out):
    from PIL import Image
    pick = []
    for cid, n, _ in holes:   # three different courses spread over the round
        if cid not in pick:
            pick.append(cid)
    pick = [pick[i] for i in (0, len(pick) // 2, len(pick) - 1)]
    W, H = 480, 270
    im = Image.new('RGB', (W, H))
    x = 0
    for i, cid in enumerate(pick):
        p = Image.open(os.path.join(A, 'Resources', cid, 'hero.jpg')).convert('RGB').resize((W, H))
        w = W // 3 if i < 2 else W - 2 * (W // 3)
        c0 = (W - w) // 2
        im.paste(p.crop((c0, 0, c0 + w, H)), (x, 0))
        x += w
    from PIL import ImageDraw
    d = ImageDraw.Draw(im)
    for xx in (W // 3, 2 * (W // 3)):
        d.rectangle([xx - 1, 0, xx, H], fill=(255, 255, 255))
    im.save(out, quality=88)
    return pick


def build(c):
    cid = c['id']
    out = os.path.join(A, 'Courses', cid)
    shutil.rmtree(out, ignore_errors=True)
    os.makedirs(out)
    lb, tips, par, yards, towns, ambs, des, covers = {}, [], [], [], [], [], [], []
    sets = [[] for _ in TEE_SETS]
    for m, (src, n, why) in enumerate(c['holes'], 1):
        copy_hole(src, n, out, m)
        T = tips_of(src)
        lbs = json.load(open(os.path.join(src_dir(src), 'light_bounds.json')))
        if str(n - 1) in lbs:
            lb[str(m - 1)] = lbs[str(n - 1)]
        par.append(T['par'][n - 1])
        yards.append(T['yards'][n - 1])
        t0 = (T.get('tips') or [''] * 18)[n - 1] or ''
        tips.append('%s, hole %d. %s %s' % (T['name'], n, why, t0))
        towns.append(T['town'])
        ambs.append(T.get('amb') or 'north')
        des.append(1 if T.get('desert') else 0)
        covers.append(int(T.get('cover') or 0))
        for k in range(len(TEE_SETS)):
            sets[k] += tee_triplet(T, n, k)
        print('  %2d  %-28s %2d  par %d  %3d yds' % (m, T['name'], n, par[-1], yards[-1]))
    # the driving range (h19)
    r = c['range']
    copy_hole(r, 19, out, 19) if os.path.exists(os.path.join(src_dir(r), 'h19.json')) else None
    json.dump(lb, open(os.path.join(out, 'light_bounds.json'), 'w'))
    RT = tips_of(r)
    tp = sum(par)
    teeSets = [{'n': nm, 'c': col, 'y': int(round(sum(sets[k][2::3]))), 'h': sets[k]} for k, (nm, col) in enumerate(TEE_SETS)]
    teeSets[0]['h'] = [v if i % 3 == 2 else 0 for i, v in enumerate(teeSets[0]['h'])]   # (the back tees are where each hole's file has them)
    tj = {
        'line': '%s · Back tees · Par %d' % (c['name'], tp), 'name': c['name'],
        'fine': 'Holes from the courses in Golf Go, each an unofficial re-creation (© OpenStreetMap contributors, USGS 3DEP elevation and published hole descriptions). Not affiliated with any of those clubs.',
        'tips': tips, 'par': par, 'town': c['town'], 'tees': 'Back tees', 'yards': yards, 'amb': ambs[0], 'cover': covers[0], 'desert': False,
        'teeSets': teeSets, 'mix': True, 'towns': towns, 'ambs': ambs, 'deserts': des, 'covers': covers, 'rtown': RT['town'],
    }
    os.makedirs(os.path.join(A, 'Resources', cid), exist_ok=True)
    json.dump(tj, open(os.path.join(A, 'Resources', cid, 'tips.json'), 'w'), ensure_ascii=False, separators=(',', ':'))
    hp = hero(c['holes'], os.path.join(A, 'Resources', cid, 'hero.jpg'))
    print('  %s: par %d, %d yds (middle %d, forward %d); picture from %s' % (c['name'], tp, sum(yards), teeSets[1]['y'], teeSets[2]['y'], ', '.join(hp)))
    return {'id': cid, 'name': c['name'], 'town': c['town'], 'state': 'DR'}


def main():
    cj = os.path.join(A, 'Resources', 'courses.json')
    CL = json.load(open(cj))
    pj = os.path.join(A, 'Resources', 'pins_v3.json')
    P = json.load(open(pj))
    p4 = os.path.join(A, 'Resources', 'pins_v4.json')
    P4 = json.load(open(p4))
    for c in SPEC['courses']:
        print(c['id'])
        e = build(c)
        CL['courses'] = [x for x in CL['courses'] if x['id'] != e['id']] + [e]
        P[c['id']] = [(P.get(src) or [[]] * 18)[n - 1] if n - 1 < len(P.get(src) or []) else [] for src, n, _ in c['holes']]
        P4[c['id']] = [(P4.get(src) or [[]] * 18)[n - 1] if n - 1 < len(P4.get(src) or []) else [] for src, n, _ in c['holes']]
    json.dump(CL, open(cj, 'w'), ensure_ascii=False, separators=(',', ':'))
    json.dump(P, open(pj, 'w'), separators=(',', ':'))
    json.dump(P4, open(p4, 'w'), separators=(',', ':'))


if __name__ == '__main__':
    main()
