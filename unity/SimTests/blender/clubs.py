# Golf Go club heads, modelled in Blender (Dec 2 2026, Cam: "use blender to make better shaped clubs").
#   blender -b --factory-startup -P clubs.py -- <out dir>
# Writes <out>/clubs/<name>.json (the game's head meshes) and <out>/preview_*.png (a sheet of the heads, Cycles).
#
# Head frame (what the game uses): X toward the toe along the sole, Y up, Z toward the target; the origin is the point the
# swing data calls the head (the ball's side of the face, on the ground). The face's centre sits near X 0, the sole on Y 0.
# The game turns this frame to the shaft by each club's own lie at address, and runs the hosel and shaft up from "hosel".
# Blender works Z-up: a point (X, Y, Z) of the head frame is built at Blender (X, Z, Y); the swap also turns Blender's
# counter-clockwise faces into the clockwise ones Unity draws, so triangles are written as they come.
import bpy, bmesh, math, json, os, sys, base64, struct
from mathutils import Vector

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "/tmp/clubs_out"
os.makedirs(OUT + "/clubs", exist_ok=True)
SLOTS = ["body", "face", "crown", "sole", "accent", "line", "groove"]
SI = {s: i for i, s in enumerate(SLOTS)}

def clamp(v, a, b): return max(a, min(b, v))
def mix(a, b, t): return a + (b - a) * t
def smooth(a, b, x): t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def B(x, y, z): return (x, z, y)   # head frame -> Blender

# ---------------------------------------------------------------- lofted heads (irons, wedges, putters)
# a head as cross-sections along X (heel to toe): each section is K points in (Y, Z) going round the profile, with the
# material of each segment; ends closed with a fan to the centre.
def loft_mesh(name, sections, cap_mat="body"):
    bm = bmesh.new(); rows = []
    for x, pts, mats in sections:
        rows.append([bm.verts.new(B(x, y, z)) for (y, z) in pts])
    K = len(sections[0][1])
    for i in range(len(rows) - 1):
        mats = sections[i][2]
        for k in range(K):
            a, b = rows[i][k], rows[i][(k + 1) % K]; c, d = rows[i + 1][(k + 1) % K], rows[i + 1][k]
            f = bm.faces.new((a, d, c, b)); f.material_index = SI[mats[k]]
    for end, rev in ((0, False), (len(rows) - 1, True)):
        r = rows[end]; cx = sum((v.co for v in r), Vector()) / K
        c = bm.verts.new(cx)
        for k in range(K):
            a, b = r[k], r[(k + 1) % K]
            f = bm.faces.new((c, b, a) if not rev else (c, a, b)); f.material_index = SI[cap_mat]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    return me

def face_frame(L):   # along the face (up and back by the loft) and out through it
    return (math.cos(L), -math.sin(L)), (math.sin(L), math.cos(L))

def iron(name, loft, style, bounce=3.0, wedge=False):
    L = math.radians(loft); fu, fn = face_frame(L)
    # style: heel-toe length, face length at heel / toe (along the face), topline, sole width, back
    S = {"blade": (.074, .036, .047, .0052, .016, "muscle", .010),
         "forged": (.075, .037, .049, .0060, .018, "muscle", .012),
         "std": (.076, .037, .050, .0064, .019, "cavity", .011),
         "cav": (.080, .039, .053, .0085, .024, "cavity", .015),
         "di": (.078, .038, .050, .0090, .030, "hollow", .020)}[style]
    Ln, Fh, Ft, T, D, back, bulge = S
    if wedge: Ln, Fh, Ft, T, D, back, bulge = .074, .042, .057, .0066, .021 + .006 * (bounce / 12), "muscle", .009
    D = max(D, .012)
    u0, u1 = -Ln * .44, Ln * .56; N = 30
    yle = D * math.tan(math.radians(bounce)) * .5   # the leading edge sits up off the ground by the bounce
    secs = []
    for i in range(N):
        s = .5 - .5 * math.cos(math.pi * i / (N - 1)); x = mix(u0, u1, s)
        F = mix(Fh, Ft, s ** .85)
        lo, hi = 0.0, F; dep = 1.0
        if s > .74:   # the rounded toe
            k = (s - .74) / .26; r = math.sqrt(max(0.0, 1 - k * k)); r = max(r, .16)
            c = F * .48; lo = c - (c - lo) * r; hi = c + (hi - c) * r; dep = .35 + .65 * r
        if s < .14:   # the heel, rising into the hosel's neck
            k = (.14 - s) / .14; r = math.sqrt(max(0.0, 1 - k * k)); r = max(r, .22)
            c = F * .62; lo = c - (c - lo) * r; hi = c + (hi - c) * r * .9; dep = .3 + .7 * r
        cw = smooth(.2, .34, s) * (1 - smooth(.7, .84, s))   # the cavity: only away from heel and toe (the perimeter weighting)
        def P(a, n): return (yle + a * fu[0] + n * fn[0], a * fu[1] + n * fn[1])
        pts, mats = [], []
        def add(p, m): pts.append(p); mats.append(m)
        add(P(lo + .0012, 0), "face"); add(P(lo + .33 * (hi - lo), 0), "face"); add(P(lo + .66 * (hi - lo), 0), "face")
        add(P(hi - .0012, 0), "body"); add(P(hi, -.0012), "body"); add(P(hi, -(T - .0012)), "body"); top = P(hi - .0012, -T); add(top, "body")
        # the back: from the topline down to the sole's trailing edge, bulging back (muscle); the cavity pulls its middle
        # in toward the face, leaving a rim at the top and a flange low
        lift = max(0.0, lo) * fu[0] * .92   # (heel and toe: the sole rounds up with the face)
        Dd = D * dep; ys = .0045 + (.004 if back == "hollow" else 0) + lift
        sb = (ys, -Dd)
        bul = bulge * dep * (1.25 if back == "hollow" else 1)
        ctrl = ((top[0] + sb[0]) / 2 - .002, min(top[1], sb[1]) - bul)
        def bez(t): return ((1 - t) ** 2 * top[0] + 2 * t * (1 - t) * ctrl[0] + t * t * sb[0], (1 - t) ** 2 * top[1] + 2 * t * (1 - t) * ctrl[1] + t * t * sb[1])
        for j, t in enumerate((.12, .3, .5, .7, .88)):
            y, z = bez(t); m = "body"
            if back == "cavity" and .2 < t < .62 and cw > 0:
                zf = -(y - yle) * math.tan(L) - (.0048 if style == "cav" else .0042) / max(.3, math.cos(L))
                z = mix(z, max(z, zf), cw)
                if style == "cav" and t == .5 and cw > .9: m = "accent"
            add((max(y, .0025), z), m)
        add((ys, -Dd), "body"); add((.0008 + lift, -Dd * .55), "body"); add((yle * .6 + .0004 + lift, -.0022), "body")
        secs.append((x, pts, mats))
    me = loft_mesh(name, secs)
    # hosel: up from the heel end
    hx, hp, _ = secs[0]; cy = sum(p[0] for p in hp) / len(hp); cz = sum(p[1] for p in hp) / len(hp)
    grooves = []
    if style != "di" or True:
        a0, a1 = .006, Fh * .85
        a = a0
        while a < a1:
            grooves.append(a); a += .0034 if not wedge else .0031
    return me, (hx + .002, cy + .006, cz), dict(L=L, yle=yle, grooves=grooves, gx=(u0 + .012, u1 - .016), fu=fu, fn=fn)

def putter(name, style):
    N = 28; secs = []
    if style == "blade":   # an Anser: heel and toe weights, a low flange behind, a sightline
        u0, u1, Hh, dep = -.05, .052, .021, .046
    elif style == "mallet":
        u0, u1, Hh, dep = -.048, .05, .023, .088
    else:   # std: a compact mid-mallet
        u0, u1, Hh, dep = -.05, .05, .025, .052
    L = math.radians(3.5); fu, fn = face_frame(L)
    for i in range(N):
        s = .5 - .5 * math.cos(math.pi * i / (N - 1)); x = mix(u0, u1, s); e = abs(s - .5) * 2
        rnd = math.sqrt(max(0.0, 1 - max(0.0, (e - .82) / .18) ** 2)); rnd = max(rnd, .2)
        H = Hh * (.55 + .45 * rnd); d = dep
        if style == "mallet": d = dep * math.sqrt(max(.04, 1 - (abs(x - .001) / (u1 - .001 if x > 0 else -u0)) ** 2.4))
        d *= (.5 + .5 * rnd) if style != "mallet" else 1
        def P(a, n): return (a * fu[0] + n * fn[0], a * fu[1] + n * fn[1])
        pts, mats = [], []
        def add(p, m): pts.append(p); mats.append(m)
        insert = "accent" if style == "mallet" else "face"
        add(P(.0012, 0), insert); add(P(H * .4, 0), insert); add(P(H * .7, 0), insert); add(P(H - .001, 0), "body"); add(P(H, -.0012), "body")
        if style == "blade":
            wt = 1 - smooth(.62, .8, 1 - e)  # heel/toe: full depth; the middle: face wall and flange
            tw = mix(.0075, d - .003, wt)
            add(P(H, -tw + .0012), "body"); add(P(H - .0012, -tw), "body")
            fl = mix(.0085, H - .0015, wt)
            add((fl + .0012, -tw - .0004), "body"); add((fl, -tw - .0016), "line" if abs(x) < .0022 else "body")
            add((fl, -(d - .0016)), "body"); add((fl - .0012, -d), "body"); add((fl * .5, -d - .0004), "body")
            add((.0012, -d + .0006), "body"); add((0.0, -d * .7), "body"); add((0.0, -d * .3), "body"); add((.0005, -.0015), "body")
        else:
            add(P(H, -.006), "body"); add(P(H - .0004, -d * .3), "line" if abs(x) < .0022 else "body"); add(P(H - .0015, -d * .6), "body")
            add((H * .9 - .0015, -d + .002), "body"); add((H * .8, -d), "body"); add((H * .45, -d - .0006), "body")
            add((.0012, -d + .0008), "body"); add((0.0, -d * .7), "body"); add((0.0, -d * .3), "body"); add((.0005, -.0015), "body")
        secs.append((x, pts, mats))
    me = loft_mesh(name, secs)
    return me, (u0 + .008, Hh + .002, -.006), None

# ---------------------------------------------------------------- woods and hybrids (a pear-shaped shell)
def wood(name, A, Bd, H, loft, hybrid=False):
    L = math.radians(loft); NP, prof = 72, []
    P0 = [(0, 0), (.45, 0), (.75, .004), (.9, .03), (.97, .1), (1, .22), (.995, .36), (.96, .5), (.88, .65), (.74, .79), (.55, .9), (.32, .97), (.12, .995), (0, 1)]
    if hybrid: P0 = [(0, 0), (.5, 0), (.8, .006), (.93, .05), (.99, .15), (1, .3), (.98, .48), (.92, .62), (.8, .76), (.6, .88), (.36, .96), (.14, .995), (0, 1)]
    # resample the profile (Catmull-Rom) into rings
    def cr(p0, p1, p2, p3, t):
        return tuple(.5 * ((2 * p1[i]) + (-p0[i] + p2[i]) * t + (2 * p0[i] - 5 * p1[i] + 4 * p2[i] - p3[i]) * t * t + (-p0[i] + 3 * p1[i] - 3 * p2[i] + p3[i]) * t ** 3) for i in range(2))
    for i in range(len(P0) - 1):
        for t in (0, .5):
            p = cr(P0[max(0, i - 1)], P0[i], P0[i + 1], P0[min(len(P0) - 1, i + 2)], t)
            if i == 0 and t == 0: continue
            prof.append(p)
    zf0 = .008; zc = zf0 - Bd * .78; yc = H * (.46 if not hybrid else .44)
    n = 2.5 if not hybrid else 2.9
    bm = bmesh.new(); rings = []; faceV = set(); clampXY = []
    for (r, yn) in prof:
        ring = []
        for j in range(NP):
            ph = 2 * math.pi * j / NP; c, s = math.cos(ph), math.sin(ph)
            ox = A * math.copysign(abs(c) ** (2 / n), c); oz = Bd * math.copysign(abs(s) ** (2 / n), s)
            if c < 0: ox *= .9; oz *= 1 - .16 * (-c) ** 1.5   # the heel side: narrower (the pear)
            x = ox * r; z = zc + oz * r
            fall = clamp((zf0 - z) / (2 * Bd), 0, 1); w = smooth(.12, .45, yn)
            y = yn * H * (1 - (.4 if not hybrid else .3) * fall ** 1.25 * w)
            zf = zf0 - (y - yc) * math.tan(L) - .006 * (x / A) ** 2 - .003 * ((y - yc) / H) ** 2
            fz = z > zf
            if fz: z = zf
            v = bm.verts.new(B(x, y, z)); ring.append(v)
            if fz: faceV.add(v); clampXY.append((x, y))
        rings.append(ring)
    bot = bm.verts.new(B(0, 0, zc)); top = bm.verts.new(B(0, H * (1 - (.4 if not hybrid else .3) * .5 ** 1.25), zc))
    for i in range(len(rings) - 1):
        for j in range(NP):
            a, b = rings[i][j], rings[i][(j + 1) % NP]; c, d = rings[i + 1][(j + 1) % NP], rings[i + 1][j]
            bm.faces.new((a, b, c, d))
    for j in range(NP):
        bm.faces.new((bot, rings[0][(j + 1) % NP], rings[0][j])); bm.faces.new((top, rings[-1][j], rings[-1][(j + 1) % NP]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        nY = f.normal.z  # Blender Z = up
        if all(v in faceV for v in f.verts): f.material_index = SI["body"]
        elif nY > .3: f.material_index = SI["crown"]
        elif nY < -.55: f.material_index = SI["sole"]
        else: f.material_index = SI["body"]
    # the face: a rounded plate on the flat of the face (the flattened part reaches past it all round)
    NA = 72; aw, ah = A * (.64 if not hybrid else .7), H * .35
    def zfa(x, y): return zf0 - (y - yc) * math.tan(L) - .006 * (x / A) ** 2 - .003 * ((y - yc) / H) ** 2 + .00035
    cv = bm.verts.new(B(0, yc, zfa(0, yc))); rings_p = []
    for k in range(1, 7):   # rings, so the plate follows the face's bulge and roll
        sc = k / 6; ring = []
        for i in range(NA):
            al = 2 * math.pi * i / NA; c, sn = math.cos(al), math.sin(al)
            x = sc * aw * math.copysign(abs(c) ** (2 / 3.2), c); y = yc + sc * ah * math.copysign(abs(sn) ** (2 / 3.2), sn) * (1 + .12 * x / aw)
            ring.append(bm.verts.new(B(x, y, zfa(x, y))))
        rings_p.append(ring)
    pf = []
    for i in range(NA): pf.append(bm.faces.new((cv, rings_p[0][i], rings_p[0][(i + 1) % NA])))
    for k in range(5):
        a, b = rings_p[k], rings_p[k + 1]
        for i in range(NA): pf.append(bm.faces.new((a[i], b[i], b[(i + 1) % NA], a[(i + 1) % NA])))
    for f in pf:
        f.material_index = SI["face"]; f.normal_update()
        if f.normal.y < 0: f.normal_flip()
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    return me, (-A * .8, H * .6, zf0 - .014), None

# ---------------------------------------------------------------- export
def finish(name, me, hosel, extra, subsurf=1, sharp=38):
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)
    for s in SLOTS:
        m = bpy.data.materials.get("m_" + s) or bpy.data.materials.new("m_" + s); me.materials.append(m)
    if subsurf:
        md = ob.modifiers.new("s", "SUBSURF"); md.levels = subsurf; md.render_levels = subsurf; md.boundary_smooth = "PRESERVE_CORNERS"
        bpy.context.view_layer.objects.active = ob; ob.select_set(True); bpy.ops.object.modifier_apply(modifier="s"); ob.select_set(False)
    me = ob.data
    if extra and extra.get("grooves"):   # face grooves: thin strips just off the face
        bm = bmesh.new(); bm.from_mesh(me); fu, fn = extra["fu"], extra["fn"]; g0, g1 = extra["gx"]
        for a in extra["grooves"]:
            vs = []
            for (x, da) in ((g0, 0), (g1, 0), (g1, .0008), (g0, .0008)):
                aa = a + da; y = extra["yle"] + aa * fu[0] + .00025 * fn[0]; z = aa * fu[1] + .00025 * fn[1]
                vs.append(bm.verts.new(B(x, y, z)))
            f = bm.faces.new(vs); f.material_index = SI["groove"]
            f.normal_update()
            if f.normal.y < 0: f.normal_flip()   # (facing the target: Blender +Y)
        bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    try: me.set_sharp_from_angle(angle=math.radians(sharp))
    except Exception as e: print("[clubs] sharp", e)
    # material borders sharp too (the face's edge, the crown line)
    try:
        attr = me.attributes.get("sharp_edge") or me.attributes.new("sharp_edge", "BOOLEAN", "EDGE")
        ef = {}
        for p in me.polygons:
            for ek in p.edge_keys: ef.setdefault(ek, []).append(p.material_index)
        idx = {tuple(sorted(e.vertices)): e.index for e in me.edges}
        for ek, ms in ef.items():
            if len(set(ms)) > 1: attr.data[idx[tuple(sorted(ek))]].value = True
    except Exception as e: print("[clubs] matsharp", e)
    me.update(); me.calc_loop_triangles()
    cn = me.corner_normals
    key, P, Nn, tris = {}, [], [], [[] for _ in SLOTS]
    for lt in me.loop_triangles:
        ids = []
        for li in lt.loops:
            vi = me.loops[li].vertex_index; co = me.vertices[vi].co; nv = cn[li].vector
            k = (vi, round(nv.x, 2), round(nv.y, 2), round(nv.z, 2))
            if k not in key:
                key[k] = len(P); P.append((co.x, co.z, co.y)); Nn.append((nv.x, nv.z, nv.y))
            ids.append(key[k])
        tris[lt.material_index].extend(ids)
    pb = b"".join(struct.pack("<hhh", *(int(round(c * 1e5)) for c in p)) for p in P)
    nb = b"".join(struct.pack("<bbb", *(int(round(clamp(c, -1, 1) * 127)) for c in n)) for n in Nn)
    js = {"slots": SLOTS, "n": len(P), "p": base64.b64encode(pb).decode(), "nm": base64.b64encode(nb).decode(),
          "t": [base64.b64encode(struct.pack("<%dH" % len(t), *t)).decode() if t else "" for t in tris],
          "hosel": [round(hosel[0], 5), round(hosel[1], 5), round(hosel[2], 5)]}
    xs = [p[0] for p in P]; ys = [p[1] for p in P]; zs = [p[2] for p in P]
    print("[clubs] %-14s verts %5d tris %5d  x %.3f..%.3f y %.3f..%.3f z %.3f..%.3f" % (name, len(P), sum(len(t) for t in tris) // 3, min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)))
    json.dump(js, open(OUT + "/clubs/%s.json" % name, "w"), separators=(",", ":"))
    return ob

bpy.ops.wm.read_factory_settings(use_empty=True)
made = {}
LOFT = {"1W": 10.5, "MD": 13, "3W": 15, "4W": 16.5, "5W": 18, "7W": 21, "3H": 19, "4H": 22, "5H": 25,
        "4I": 23, "5I": 26, "6I": 29, "7I": 33, "8I": 37, "9I": 41, "PW": 45, "DI": 20,
        "GW": 50, "52": 52, "54": 54, "SW": 56, "58": 58, "LW": 60, "64": 64}
WOOD = {"1W": (.062, .057, .062), "MD": (.057, .052, .052), "3W": (.051, .044, .039), "4W": (.05, .043, .038), "5W": (.048, .041, .036), "7W": (.046, .039, .035)}
for c, (a, b, h) in WOOD.items():
    me, hs, ex = wood("w_" + c, a, b, h, LOFT[c]); made["w_" + c] = finish("w_" + c, me, hs, ex, subsurf=0, sharp=55)
for c in ("3H", "4H", "5H"):
    me, hs, ex = wood("h_" + c, .047, .031, .036, LOFT[c], hybrid=True); made["h_" + c] = finish("h_" + c, me, hs, ex, subsurf=0, sharp=55)
for st in ("std", "cav", "forged", "blade"):
    for c in ("4I", "5I", "6I", "7I", "8I", "9I", "PW"):
        me, hs, ex = iron("i_%s_%s" % (st, c), LOFT[c], st); made["i_%s_%s" % (st, c)] = finish("i_%s_%s" % (st, c), me, hs, ex)
me, hs, ex = iron("i_di", LOFT["DI"], "di"); made["i_di"] = finish("i_di", me, hs, ex)
BNC = {"std": 10, "high": 13, "low": 5, "milled": 8}
for st, bn in BNC.items():
    for c in ("GW", "52", "54", "SW", "58", "LW", "64"):
        nm = "g_%s_%s" % (st, c); me, hs, ex = iron(nm, LOFT[c], "forged", bounce=bn, wedge=True); made[nm] = finish(nm, me, hs, ex)
for st in ("std", "blade", "mallet"):
    me, hs, ex = putter("p_" + st, st); made["p_" + st] = finish("p_" + st, me, hs, ex)

# ---------------------------------------------------------------- preview sheet (Cycles)
COL = {"body": (.55, .58, .6, .85, .25), "face": (.45, .47, .49, .8, .45), "crown": (.03, .035, .04, .2, .2), "sole": (.55, .6, .63, .85, .3),
       "accent": (.2, .4, .65, .3, .35), "line": (.95, .95, .95, 0, .4), "groove": (.08, .09, .1, .5, .5)}
for s, (r, g, b, met, rough) in COL.items():
    m = bpy.data.materials["m_" + s]; m.use_nodes = True; bs = m.node_tree.nodes["Principled BSDF"]
    bs.inputs["Base Color"].default_value = (r, g, b, 1); bs.inputs["Metallic"].default_value = met; bs.inputs["Roughness"].default_value = rough
show = ["w_1W", "w_3W", "h_4H", "i_di", "i_cav_7I", "i_std_7I", "i_forged_7I", "i_blade_7I", "i_std_4I", "i_std_PW", "g_std_SW", "g_high_LW", "p_std", "p_blade", "p_mallet"]
for nm, ob in made.items(): ob.hide_render = nm not in show
for i, nm in enumerate(show):
    ob = made[nm]; ob.location = ((i % 5) * .16, 0, -(i // 5) * .12)
sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = 48; sc.cycles.device = "CPU"
sc.render.resolution_x, sc.render.resolution_y = 1800, 1100; sc.render.film_transparent = False
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.75, .8, .86, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .9
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sc.collection.objects.link(sun); sun.data.energy = 3.5; sun.rotation_euler = (math.radians(50), 0, math.radians(30))
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = "ORTHO"; cam.data.ortho_scale = .86
for tag, rot, loc in (("front", (math.radians(80), 0, math.radians(180)), (.32, .9, -.08)), ("address", (math.radians(38), 0, math.radians(-90)), (-.9, 0, .5))):
    if tag == "address":   # the player's view: from the heel side, above
        for i, nm in enumerate(show): made[nm].location = ((i % 5) * .16, -(i // 5) * .16, 0)
        cam.location = (.32, -.16 - .75 * math.tan(math.radians(25)), .75); cam.rotation_euler = (math.radians(25), 0, 0); cam.data.ortho_scale = .9
    else:
        cam.location = (.32, .9, -.08); cam.rotation_euler = (math.radians(88), 0, math.radians(180))
    sc.render.filepath = OUT + "/preview_%s.png" % tag; bpy.ops.render.render(write_still=True); print("[clubs] rendered", tag)
print("[clubs] done", len(made))
