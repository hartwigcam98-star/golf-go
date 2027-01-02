using System.Collections.Generic;
using UnityEngine;

/* The look test's new tree crowns (Dec 28 2026, Cam: "I want to see a few examples of what we could do and how it would run").
   Each broadleaf model the game already has is regrown as it loads: the same trunk and the same outline (so what the ball hits doesn't
   change), but the crown is about 24 lobes of many small leaf cards, lit as round shapes, darker inside and underneath. Pines and spruces
   have their own (Pine, Spruce below); pond cypresses, palms and the rest keep their shape and only take the new light. Nothing extra to download: works on every course.
   Tuned on the web's Troy Burne 1 first; the numbers are carried over as they were. */
public static class NewCrown
{
    struct V { public Vector3 p, n; public Color32 c; public Vector2 uv; }
    // which picture in leaves2.png each species uses (4 x 4 cells); species not here keep their old crowns
    static readonly Dictionary<string, int> Cell = new Dictionary<string, int> { { "buroak", 0 }, { "oak", 1 }, { "maple", 2 }, { "cottonwood", 4 }, { "aspen", 8 }, { "birch", 8 }, { "willow", 5 },
        { "liveoak", 0 }, { "wateroak", 1 }, { "sweetgum", 2 }, { "tulip", 4 },
        { "redcedar", 10 }, { "baldcypress", 10 }, { "eucalyptus", 5 } };   // (these three were drawn with pictures the new atlas changed: Georgia Pines 10's cedars showed their bare middles, build 168)

    public static void Build(string key, byte[] b, Mesh[] m)
    {
        var P = new V[6][]; int o = 0;
        for (int k = 0; k < 6; k++)
        {
            int n = System.BitConverter.ToInt32(b, o); o += 4; var a = P[k] = new V[n];
            for (int i = 0; i < n; i++, o += 28)
            {   // (the web's world: z south; turned over at the end)
                a[i].p = new Vector3(System.BitConverter.ToSingle(b, o), System.BitConverter.ToSingle(b, o + 4), System.BitConverter.ToSingle(b, o + 8));
                a[i].n = new Vector3((sbyte)b[o + 12] / 127f, (sbyte)b[o + 13] / 127f, (sbyte)b[o + 14] / 127f); a[i].c = new Color32(b[o + 16], b[o + 17], b[o + 18], 128);
                a[i].uv = new Vector2(System.BitConverter.ToSingle(b, o + 20), System.BitConverter.ToSingle(b, o + 24));
            }
        }
        int bar = key.IndexOf('|'); string sp = bar > 0 ? key.Substring(0, bar) : key;
        // (a dead tree has hardly any leaves: leave it be)
        if (Cell.TryGetValue(sp, out int cell) && P[2].Length >= 6 * (cell == 10 ? 12 : 25))
        {
            int seed = 7; foreach (char ch in key) seed = seed * 31 + ch; var R = new System.Random(seed & 0x7fffffff);
            bool small = sp == "birch" || sp == "aspen" || sp == "eucalyptus", cone = cell == 10; int n = cone ? (sp == "redcedar" ? 100 : 140) : small ? 155 : 360; float s = cone ? .85f : small ? .63f : .97f;   // (Jan 1 2027, lighter than today's trees: Troy Burne counts 25% fewer triangles and 21% less leaf than the old ones)
            var near = Grow(P[2], cell, R, n, s); var far = Grow(P[2], cell, R, cone ? 30 : small ? 39 : 78, s * 1.62f);
            if (near != null && far != null) { if (cone) P[1] = P[4] = SpruceCore(P); else { P[1] = Core(P[1]); P[4] = new V[0]; } P[2] = near; P[5] = far; Trunks(P); }
        }
        else if (P[2].Length >= 150 && (sp == "spruce" || Pines.ContainsKey(sp)))
        {   // pines: flat clumps of needles on the old limbs; spruces: rings of drooping boughs inside the old outline
            int seed = 7; foreach (char ch in key) seed = seed * 31 + ch; var R = new System.Random(seed & 0x7fffffff);
            if (sp == "spruce") { var s = Spruce(P, R, false); var f = Spruce(P, R, true); P[1] = P[4] = SpruceCore(P); P[2] = s; P[5] = f; Trunks(P); }
            else { var s = Pine(P[2], sp, R, false); var f = Pine(P[2], sp, R, true); P[1] = P[4] = new V[0]; P[2] = s; P[5] = f; Trunks(P); }
        }
        for (int k = 0; k < 6; k++) if (P[k].Length > 0) m[k] = ToMesh(key + "/new" + k, P[k], k % 3 == 0);
    }

    static Mesh ToMesh(string name, V[] a, bool tan)
    {
        int n = a.Length; var v = new Vector3[n]; var nr = new Vector3[n]; var c = new Color32[n]; var uv = new Vector2[n]; var t = new int[n];
        for (int k = 0; k < n; k++) { v[k] = new Vector3(a[k].p.x, a[k].p.y, -a[k].p.z); nr[k] = new Vector3(a[k].n.x, a[k].n.y, -a[k].n.z); c[k] = a[k].c; uv[k] = a[k].uv; }
        // the same corner is stored once (a leaf card is 4 corners, not 6): a third less work for the graphics chip
        var at = new Dictionary<(Vector3, Vector3, int, Vector2), int>(n); var ix = new int[n]; int u = 0;
        for (int k = 0; k < n; k++)
        {
            var key = (v[k], nr[k], c[k].r | c[k].g << 8 | c[k].b << 16 | c[k].a << 24, uv[k]);
            if (!at.TryGetValue(key, out int j)) { j = u++; at[key] = j; v[j] = v[k]; nr[j] = nr[k]; c[j] = c[k]; uv[j] = uv[k]; }
            ix[k] = j;
        }
        System.Array.Resize(ref v, u); System.Array.Resize(ref nr, u); System.Array.Resize(ref c, u); System.Array.Resize(ref uv, u);
        // mirroring z turns triangles over, so each is rewound; but the trunks are wound inside out in the files (today's trees show the far
        // inner wall, black on the sunny side), so for them that's already right
        for (int k = 0; k + 2 < n; k += 3) { t[k] = ix[k]; t[k + 1] = ix[tan ? k + 1 : k + 2]; t[k + 2] = ix[tan ? k + 2 : k + 1]; }
        n = u; var me = new Mesh { name = name, indexFormat = n > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        me.vertices = v; me.normals = nr; me.colors32 = c; me.uv = uv; me.triangles = t; if (tan) me.RecalculateTangents(); me.RecalculateBounds(); me.UploadMeshData(true); return me;
    }

    // the old inner mass, pulled in and darkened: it only stops the sky showing through the middle (blobs are runs of 60 points)
    static V[] Core(V[] a)
    {
        var o = (V[])a.Clone();
        for (int i = 0; i < o.Length; i += 60)
        {
            int e = Mathf.Min(o.Length, i + 60); var c = Vector3.zero; for (int k = i; k < e; k++) c += o[k].p; c /= e - i;
            for (int k = i; k < e; k++) { o[k].p = c + (o[k].p - c) * .74f; var q = o[k].c; o[k].c = new Color32((byte)(q.r * .62f), (byte)(q.g * .62f), (byte)(q.b * .62f), 128); }
        }
        return o;
    }

    static float Pct(List<float> l, float p) { if (l.Count == 0) return 0; l.Sort(); float x = p * (l.Count - 1); int i = (int)x; return i + 1 < l.Count ? Mathf.Lerp(l[i], l[i + 1], x - i) : l[i]; }
    static float U(System.Random R) => (float)R.NextDouble();
    static Vector3 Ball(System.Random R) { for (; ; ) { var v = new Vector3(U(R) * 2 - 1, U(R) * 2 - 1, U(R) * 2 - 1); float q = v.sqrMagnitude; if (q > .01f && q <= 1) return v / Mathf.Sqrt(q); } }
    static Vector3 Div(Vector3 a, Vector3 b) => new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);

    // ---- trunks and limbs, as light as they'll go (Cam, Jan 1 2027: "We should also make them as light as possible") ----
    // The old models draw every twig inside the crown, and hundreds of triangles a tree in the distance. Here each limb becomes a plain
    // tapering tube, the biggest first and only if it joins one already kept (build 168 kept the biggest wherever they were, which left
    // Troy Burne 1's cottonwood a bare stump under its leaves), up to 150 triangles near and 80 far; then the trunk runs on into the crown.
    class Limb { public List<int> t; public float area; public bool root, own; public int n; public Vector3[] c; public float[] r; }
    static void Trunks(V[][] P)
    {
        var src = P[3].Length > 900 && P[3].Length < P[0].Length ? P[3] : P[0];
        var near = Trim(src, P[2], 150, 6, 4, 4); P[3] = Trim(P[3].Length > 0 && P[3].Length <= 80 * 3 ? P[3] : src, P[5], 80, 5, 3, 3); P[0] = near;
    }
    static V[] Trim(V[] a, V[] leaf, int budget, int tSides, int tSegs, int sides)
    {
        int n = a.Length / 3; if (n == 0) return a;
        var id = new Dictionary<Vector3Int, int>(); var ix = new int[a.Length]; var par = new List<int>();
        for (int i = 0; i < a.Length; i++) { var k = Vector3Int.RoundToInt(a[i].p * 1000); if (!id.TryGetValue(k, out int j)) { j = par.Count; par.Add(j); id[k] = j; } ix[i] = j; }
        int Find(int x) { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; }
        for (int t = 0; t < n; t++) { int r = Find(ix[t * 3]); par[Find(ix[t * 3 + 1])] = r; r = Find(r); par[Find(ix[t * 3 + 2])] = r; }
        var by = new Dictionary<int, Limb>();
        for (int t = 0; t < n; t++)
        {
            int r = Find(ix[t * 3]); if (!by.TryGetValue(r, out var l)) by[r] = l = new Limb { t = new List<int>() };
            l.t.Add(t); l.area += Vector3.Cross(a[t * 3 + 1].p - a[t * 3].p, a[t * 3 + 2].p - a[t * 3].p).magnitude;
        }
        var left = new List<Limb>(by.Values); foreach (var l in left) Shape(a, l, tSides, tSegs, sides, n <= budget);
        left.Sort((x, y) => x.root != y.root ? (x.root ? -1 : 1) : y.area.CompareTo(x.area));
        var kept = new List<Limb>(); int used = 0;
        for (int i = 0; i < left.Count; i++)
        {
            var l = left[i]; if (used + l.n > budget && kept.Count > 0) continue;
            if (n > budget && !l.root && !Joins(l, kept)) continue;
            kept.Add(l); used += l.n; left.RemoveAt(i); i = -1;   // (one more to join on to: look again from the biggest)
        }
        var o = new List<V>(budget * 3 + 30);
        foreach (var l in kept) if (l.own) foreach (int t in l.t) for (int k = 0; k < 3; k++) o.Add(a[t * 3 + k]); else Tube(l.c, l.r, l.root ? tSides : sides, Bark(a, l), o);
        // the trunk runs on up to the middle of the leaves, as one last tapering piece
        if (leaf.Length > 0 && kept.Count > 0 && kept[0].root)
        {
            var ys = new List<float>(); var mid = Vector3.zero; foreach (var q in leaf) { ys.Add(q.p.y); mid += q.p / leaf.Length; } mid.y = Pct(ys, .5f);
            float top = -1e9f; foreach (var l in kept) foreach (var c in l.c) top = Mathf.Max(top, c.y);
            var T = kept[0]; int e = T.c.Length - 1; var foot = T.c[e]; float r = T.r[e];
            if (top < mid.y - .2f && foot.y < mid.y - .4f)
            {
                var tip = new Vector3(Mathf.Lerp(foot.x, mid.x, .5f), mid.y + .4f, Mathf.Lerp(foot.z, mid.z, .5f)); foot = Vector3.Lerp(T.c[e - 1], foot, .8f);
                Tube(new[] { foot, tip }, new[] { Mathf.Max(.05f, r * .85f), Mathf.Max(.03f, r * .3f) }, 5, Bark(a, T), o);
            }
        }
        return o.ToArray();
    }
    static Color32 Bark(V[] a, Limb l)
    {
        var c = Vector3.zero; foreach (int t in l.t) for (int k = 0; k < 3; k++) { var q = a[t * 3 + k].c; c += new Vector3(q.r, q.g, q.b); }
        c /= l.t.Count * 3; return new Color32((byte)c.x, (byte)c.y, (byte)c.z, 128);
    }
    // one limb as a line through its middle and how thick it is along the way
    static void Shape(V[] a, Limb l, int tSides, int tSegs, int sides, bool asIs)
    {
        var v = new List<Vector3>(); foreach (int t in l.t) for (int k = 0; k < 3; k++) v.Add(a[t * 3 + k].p);
        Vector3 lo = v[0], hi = v[0], m = Vector3.zero; foreach (var q in v) { lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q); m += q / v.Count; }
        l.root = lo.y < .35f; var d = Vector3.up;
        if (!l.root)
        {   // (its two farthest corners)
            Vector3 A = m, B; foreach (var q in v) if ((q - m).sqrMagnitude > (A - m).sqrMagnitude) A = q; B = A; foreach (var q in v) if ((q - A).sqrMagnitude > (B - A).sqrMagnitude) B = q;
            d = (B - A).normalized; if (d.sqrMagnitude < .5f) d = Vector3.up; if (d.y < 0) d = -d;
        }
        int S = l.root ? tSegs : (hi - lo).magnitude > 2.5f ? 2 : 1, sd = l.root ? tSides : sides; l.n = 2 * sd * S;
        l.own = asIs || l.t.Count <= l.n * (l.root ? 1.6f : 1); if (l.own) l.n = l.t.Count;
        float t0 = 1e9f, t1 = -1e9f; foreach (var q in v) { float x = Vector3.Dot(q, d); t0 = Mathf.Min(t0, x); t1 = Mathf.Max(t1, x); }
        l.c = new Vector3[S + 1]; l.r = new float[S + 1]; var ok = new bool[S + 1]; float w = (t1 - t0) / S * .5f;
        for (int i = 0; i <= S; i++)
        {
            float x = Mathf.Lerp(t0, t1, i / (float)S); Vector3 p0 = Vector3.one * 1e9f, p1 = -p0; var at = new HashSet<Vector3Int>(); var ring = new List<Vector3>();
            foreach (var q in v) if (Mathf.Abs(Vector3.Dot(q, d) - x) <= w && at.Add(Vector3Int.RoundToInt(q * 1000))) { ring.Add(q); p0 = Vector3.Min(p0, q); p1 = Vector3.Max(p1, q); }
            if (ring.Count < 3) continue; var c = (p0 + p1) / 2; c += d * (x - Vector3.Dot(c, d)); var ds = new List<float>(); foreach (var q in ring) { var e = q - c; ds.Add((e - d * Vector3.Dot(e, d)).magnitude); }
            l.c[i] = c; l.r[i] = Pct(ds, .5f); ok[i] = true;
        }
        for (int i = 0; i <= S; i++) if (!ok[i])
        {   // too few corners there: between its neighbours
            int p = i - 1, q = i + 1; while (p >= 0 && !ok[p]) p--; while (q <= S && !ok[q]) q++; float x = Mathf.Lerp(t0, t1, i / (float)S);
            if (p < 0 && q > S) { l.c[i] = m + d * (x - Vector3.Dot(m, d)); l.r[i] = .05f; continue; }
            if (p < 0 || q > S) { int g = p < 0 ? q : p; l.c[i] = l.c[g] + d * (x - Vector3.Dot(l.c[g], d)); l.r[i] = l.r[g]; continue; }
            float f = (i - p) / (float)(q - p); l.c[i] = Vector3.Lerp(l.c[p], l.c[q], f); l.r[i] = Mathf.Lerp(l.r[p], l.r[q], f);
        }
    }
    static bool Joins(Limb l, List<Limb> kept)
    {
        for (int e = 0; e < 2; e++)
        {
            var p = l.c[e == 0 ? 0 : l.c.Length - 1];
            foreach (var k in kept) for (int i = 0; i + 1 < k.c.Length; i++)
            {
                var ab = k.c[i + 1] - k.c[i]; float t = Mathf.Clamp01(Vector3.Dot(p - k.c[i], ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                if ((p - k.c[i] - ab * t).magnitude < Mathf.Lerp(k.r[i], k.r[i + 1], t) + .45f) return true;
            }
        }
        return false;
    }
    // (wound inside out, as the files' bark is: ToMesh expects that)
    static void Tube(Vector3[] c, float[] r, int sides, Color32 col, List<V> o)
    {
        int S = c.Length - 1; var d = (c[S] - c[0]).normalized; if (d.sqrMagnitude < .5f) return;
        var u = Vector3.Cross(d, Mathf.Abs(d.z) < .9f ? Vector3.forward : Vector3.right).normalized; var w = Vector3.Cross(u, d); var len = new float[S + 1]; for (int i = 1; i <= S; i++) len[i] = len[i - 1] + (c[i] - c[i - 1]).magnitude;
        V At(int i, int s) { float an = s / (float)sides * 6.28318f; var g = u * Mathf.Cos(an) + w * Mathf.Sin(an); return new V { p = c[i] + g * r[i], n = g, c = col, uv = new Vector2(s / (float)sides * 2, (c[0].y + len[i]) * .35f) }; }
        for (int i = 0; i < S; i++) for (int s = 0; s < sides; s++) { o.Add(At(i, s)); o.Add(At(i + 1, s + 1)); o.Add(At(i + 1, s)); o.Add(At(i, s)); o.Add(At(i, s + 1)); o.Add(At(i + 1, s + 1)); }
    }

    // ---- pines and spruces (Jan 1 2027, Cam: "Can we start building it for my courses") ----
    // cards, their size, how flat a clump is, clumps
    static readonly Dictionary<string, (int n, float size, float flat, int k)> Pines = new Dictionary<string, (int, float, float, int)> {
        { "pine", (360, .92f, .30f, 22) }, { "lpine", (210, 1.16f, .48f, 18) }, { "gpine", (360, 1f, .42f, 24) }, { "stonepine", (330, 1f, .4f, 24) } };
    static readonly float[] QX = { -1, 1, 1, -1, 1, -1 }, QY = { -1, -1, 1, -1, 1, 1 };
    static byte B8(float a) => (byte)Mathf.Clamp(Mathf.RoundToInt(a), 0, 255);
    static float Gauss(System.Random R) => Mathf.Sqrt(-2 * Mathf.Log(1 - U(R) * .9999f)) * Mathf.Cos(6.2832f * U(R));
    static Vector3 Col(V[] a) { var c = Vector3.zero; foreach (var q in a) c += new Vector3(q.c.r, q.c.g, q.c.b); return c / (127.5f * Mathf.Max(1, a.Length)); }

    static V[] Pine(V[] L, string sp, System.Random R, bool far)
    {
        var S = Pines[sp]; int n = far ? S.n / 5 : S.n; float size = S.size * (far ? 1.7f : 1); var old = Col(L);
        int nc = L.Length / 6; var cc = new Vector3[nc]; float top = 0; for (int i = 0; i < nc; i++) { for (int k = 0; k < 6; k++) { cc[i] += L[i * 6 + k].p / 6; top = Mathf.Max(top, L[i * 6 + k].p.y); } }
        Vector3 lo = cc[0], hi = cc[0]; foreach (var c in cc) { lo = Vector3.Min(lo, c); hi = Vector3.Max(hi, c); } var ext = Vector3.Max(hi - lo, Vector3.one);
        int K = Mathf.Min(S.k, nc); var ctr = new Vector3[K]; var dm = new float[nc]; int st = 0; for (int i = 1; i < nc; i++) if (cc[i].y > cc[st].y) st = i; ctr[0] = cc[st];
        for (int i = 0; i < nc; i++) dm[i] = Div(cc[i] - ctr[0], ext).sqrMagnitude;
        for (int j = 1; j < K; j++) { int f = 0; for (int i = 1; i < nc; i++) if (dm[i] > dm[f]) f = i; ctr[j] = cc[f]; for (int i = 0; i < nc; i++) dm[i] = Mathf.Min(dm[i], Div(cc[i] - ctr[j], ext).sqrMagnitude); }
        var own = new int[nc];
        for (int it = 0; it < 5; it++)
        {
            for (int i = 0; i < nc; i++) { float bd = 1e9f; for (int j = 0; j < K; j++) { float d = Div(cc[i] - ctr[j], ext).sqrMagnitude; if (d < bd) { bd = d; own[i] = j; } } }
            if (it == 4) break; var sum = new Vector3[K]; var cnt = new int[K]; for (int i = 0; i < nc; i++) { sum[own[i]] += cc[i]; cnt[own[i]]++; }
            for (int j = 0; j < K; j++) if (cnt[j] > 0) ctr[j] = sum[j] / cnt[j];
        }
        var rad = new float[K]; var lob = new float[K]; float ws = 0;
        for (int i = 0; i < nc; i++) rad[own[i]] = Mathf.Max(rad[own[i]], (cc[i] - ctr[own[i]]).magnitude);
        for (int j = 0; j < K; j++) { rad[j] = Mathf.Clamp(rad[j], 1.3f, 3.4f); ws += rad[j] * rad[j]; lob[j] = 1 + (U(R) - .5f) * .2f; }
        var pos = new Vector3[n]; var dir = new Vector3[n]; var ao = new float[n]; var jn = new int[n]; float aoSum = 0;
        for (int i = 0; i < n; i++)
        {
            float w = U(R) * ws; int j = 0; while (j < K - 1 && (w -= rad[j] * rad[j]) > 0) j++;
            var d = Ball(R); if (d.y < -.25f) { d.y *= -.5f; d.Normalize(); } float q = .25f + .85f * Mathf.Pow(U(R), .6f);
            pos[i] = ctr[j] + Vector3.Scale(d, new Vector3(1, S.flat, 1)) * (rad[j] * q); dir[i] = d; jn[i] = j;
            ao[i] = Mathf.Clamp(.52f + .34f * d.y + .22f * (pos[i].y - lo.y) / Mathf.Max(.1f, hi.y - lo.y) + .20f * (q - .6f), .28f, 1.25f); aoSum += ao[i];
        }
        var bas = Vector3.Scale(old, sp == "pine" ? new Vector3(1, .95f, 1.08f) : new Vector3(1.06f, 1, .95f)) * (1.12f / (aoSum / n));
        float x0 = 2 / 4f + .003f, y0 = 2 / 4f + .003f, x1 = x0 + .244f, y1 = y0 + .244f; var o = new V[n * 6];   // (cell 10: a clump of needles)
        for (int i = 0; i < n; i++)
        {
            var N = (dir[i] * .7f + new Vector3(0, .45f, 0) + new Vector3(pos[i].x, 0, pos[i].z).normalized * .35f).normalized;
            var t = (Vector3.Scale(dir[i], new Vector3(.8f, 1.2f, .8f)) + Ball(R) * .8f).normalized; var u = Vector3.Cross(t, Ball(R)); if (u.sqrMagnitude < 1e-4f) u = Vector3.Cross(t, new Vector3(.3f, .5f, .8f)); u.Normalize(); var v = Vector3.Cross(t, u);
            float s = size * (.72f + .5f * U(R)), hue = (U(R) - .5f) * .1f; var p = pos[i]; p.y = Mathf.Min(p.y, top - .55f * s);
            var c = bas * (ao[i] * lob[jn[i]] * 127.5f); c = new Vector3(c.x * (1 + hue * 1.5f), c.y * (1 + hue * .3f), c.z * (1 - hue));
            for (int q = 0; q < 6; q++)
            {
                var off = (u * QX[q] + v * QY[q]) * s;
                o[i * 6 + q] = new V { p = p + off, n = (N + off.normalized * .35f).normalized, c = new Color32(B8(c.x), B8(c.y), B8(c.z), B8(128 + off.y / 8 * 255)), uv = new Vector2(QX[q] < 0 ? x0 : x1, QY[q] < 0 ? y1 : y0) };
            }
        }
        return o;
    }

    static V[] SpruceCore(V[][] P)
    {
        var o = (V[])(P[4].Length > 0 && P[4].Length <= P[1].Length ? P[4] : P[1]).Clone();
        for (int i = 0; i < o.Length; i++) { o[i].p.x *= .62f; o[i].p.z *= .62f; var c = o[i].c; o[i].c = new Color32((byte)(c.r * .4f), (byte)(c.g * .4f), (byte)(c.b * .4f), 128); }
        return o;
    }

    static V[] Spruce(V[][] P, System.Random R, bool far)
    {
        var old = Col(P[2]); float H = 0, yb = 1e9f; foreach (var q in P[2]) yb = Mathf.Min(yb, q.p.y); yb += .3f; for (int k = 1; k < 3; k++) foreach (var q in P[k]) H = Mathf.Max(H, q.p.y);
        // the old outline: how far out it reaches, in eight steps up the tree, never wider above than below
        var env = new float[8]; for (int b = 0; b < 8; b++) { float a0 = Mathf.Lerp(yb, H, b / 8f), a1 = Mathf.Lerp(yb, H, (b + 1) / 8f); var l = new List<float>(); for (int k = 1; k < 3; k++) foreach (var q in P[k]) if (q.p.y >= a0 && q.p.y <= a1) l.Add(new Vector2(q.p.x, q.p.z).magnitude); env[b] = l.Count > 3 ? Pct(l, .96f) : .4f; }
        for (int b = 6; b >= 0; b--) env[b] = Mathf.Max(env[b], env[b + 1]);
        float Env(float y) { float t = Mathf.Clamp((y - yb) / Mathf.Max(.1f, H - yb) * 8 - .5f, 0, 7); int i = Mathf.Min(6, (int)t); return Mathf.Lerp(env[i], env[i + 1], t - i); }
        int NL = far ? 9 : 17, per = far ? 4 : 9; float ang = U(R) * 6.28f; var o = new List<V>(1200); var bas = Vector3.Scale(old, new Vector3(.98f, .95f, 1.14f)) * (1.25f * 127.5f);
        float x0 = 3 / 4f + .003f, y0 = 2 / 4f + .003f, x1 = x0 + .244f, y1 = y0 + .244f;   // (cell 11: a bough, its foot at the right)
        void Add(Vector3 p, Vector3 n, Vector3 c, bool foot, float side) => o.Add(new V { p = p, n = n.normalized, c = new Color32(B8(c.x), B8(c.y), B8(c.z), 128), uv = new Vector2(foot ? x1 : x0, side < 0 ? y1 : y0) });
        for (int l = 0; l < NL; l++)
        {
            float f = Mathf.Pow(l / (NL - 1f), .92f), y = yb + (H - yb) * f * .965f, rad = Mathf.Max(.35f, Env(y) * (f > .96f ? .75f : 1)) * (1 + .05f * U(R)); int m = Mathf.Max(3, Mathf.RoundToInt(per * (1 - .58f * f))); ang += .9f;
            for (int i = 0; i < m; i++)
            {
                float ra = rad * (.82f + .28f * U(R)), a = ang + 6.283f * i / m + Gauss(R) * .12f; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var sd = new Vector3(-d.z, 0, d.x);
                float drop = ra * (.42f - .30f * f), w = ra * (far ? .85f : .5f) * (1 + .25f * f), roll = Gauss(R) * .22f, hue = (U(R) - .5f) * .1f, lum = .86f + .28f * U(R);
                var foot = new Vector3(0, y + ra * .10f, 0); var tip = d * ra + new Vector3(0, y - drop, 0); var sv = sd * Mathf.Cos(roll) + new Vector3(0, Mathf.Sin(roll), 0); var c0 = new Vector3(bas.x * (1 + hue * 1.5f), bas.y * (1 + hue * .3f), bas.z * (1 - hue)) * lum;
                for (int q = 0; q < 6; q++)
                {
                    bool ft = QX[q] < 0; var p = (ft ? foot : tip) + sv * (QY[q] * w * (ft ? .8f : 1)) - new Vector3(0, .16f * w, 0);
                    Add(p, new Vector3(d.x * .75f, .62f, d.z * .75f) + sd * (QY[q] * .35f), c0 * (ft ? .34f + .10f * f : .86f + .30f * f), ft, QY[q]);
                }
            }
        }
        for (int j = 0; j < (far ? 1 : 2); j++)
        {   // the leader: upright sprigs
            var d = new Vector3(Mathf.Cos(j * 1.57f), 0, Mathf.Sin(j * 1.57f)); float hh = (H - yb) * .13f;
            for (int q = 0; q < 6; q++) { bool ft = QX[q] < 0; Add(new Vector3(0, ft ? H - hh : H, 0) + d * (QY[q] * hh * .26f), new Vector3(d.x * QY[q], .8f, d.z * QY[q]), bas * (ft ? .8f : 1.1f), ft, QY[q]); }
        }
        return o.ToArray();
    }

    static V[] Grow(V[] L, int cell, System.Random R, int n, float size)
    {
        // the old crown as a cloud of its cards' middles; hanging moss and willow strands stay as they are
        var cc = new List<Vector3>(); var keep = new List<V>(); var old = Vector3.zero; float top = 0; var reach = new List<float>();
        for (int i = 0; i + 5 < L.Length; i += 6)
        {
            float u0 = 9, u1 = -9, v0 = 9; var c = Vector3.zero;
            for (int k = 0; k < 6; k++) { var q = L[i + k]; c += q.p / 6; u0 = Mathf.Min(u0, q.uv.x); u1 = Mathf.Max(u1, q.uv.x); v0 = Mathf.Min(v0, q.uv.y); old += new Vector3(q.c.r, q.c.g, q.c.b) / 127.5f; top = Mathf.Max(top, q.p.y); reach.Add(new Vector2(q.p.x, q.p.z).magnitude); }
            if (v0 > .74f && u0 > .49f && u1 < .76f) for (int k = 0; k < 6; k++) keep.Add(L[i + k]); else cc.Add(c);
        }
        if (cc.Count < 12) return null; old /= L.Length; float re = Pct(reach, .99f);
        Vector3 lo = cc[0], hi = cc[0]; foreach (var c in cc) { lo = Vector3.Min(lo, c); hi = Vector3.Max(hi, c); }
        List<float> Ax(System.Func<Vector3, float> f) { var l = new List<float>(cc.Count); foreach (var c in cc) l.Add(f(c)); return l; }
        var mid = new Vector3(Pct(Ax(c => c.x), .5f), lo.y + (hi.y - lo.y) * .42f, Pct(Ax(c => c.z), .5f));
        var ext = new Vector3(Mathf.Max(.6f, Pct(Ax(c => Mathf.Abs(c.x - mid.x)), .92f)), Mathf.Max(.6f, Pct(Ax(c => Mathf.Abs(c.y - mid.y)), .92f)), Mathf.Max(.6f, Pct(Ax(c => Mathf.Abs(c.z - mid.z)), .92f)));
        // the lobes: the cards farthest from each other, then settled where the crown is thick
        int K = Mathf.Min(cc.Count, 24); var ctr = new Vector3[K]; var dm = new float[cc.Count]; ctr[0] = cc[R.Next(cc.Count)]; for (int i = 0; i < cc.Count; i++) dm[i] = Div(cc[i] - ctr[0], ext).sqrMagnitude;
        for (int j = 1; j < K; j++) { int f = 0; for (int i = 1; i < cc.Count; i++) if (dm[i] > dm[f]) f = i; ctr[j] = cc[f]; for (int i = 0; i < cc.Count; i++) dm[i] = Mathf.Min(dm[i], Div(cc[i] - ctr[j], ext).sqrMagnitude); }
        var own = new int[cc.Count];
        for (int it = 0; it < 5; it++)
        {
            for (int i = 0; i < cc.Count; i++) { float bd = 1e9f; for (int j = 0; j < K; j++) { float d = Div(cc[i] - ctr[j], ext).sqrMagnitude; if (d < bd) { bd = d; own[i] = j; } } }
            if (it == 4) break; var sum = new Vector3[K]; var cnt = new int[K]; for (int i = 0; i < cc.Count; i++) { sum[own[i]] += cc[i]; cnt[own[i]]++; }
            for (int j = 0; j < K; j++) if (cnt[j] > 0) ctr[j] = sum[j] / cnt[j];
        }
        var rad = new float[K]; float wsum = 0; var lob = new float[K]; var lhue = new float[K];
        for (int j = 0; j < K; j++)
        {
            var ds = new List<float>(); for (int i = 0; i < cc.Count; i++) if (own[i] == j) ds.Add((cc[i] - ctr[j]).magnitude);
            rad[j] = Mathf.Clamp(ds.Count > 1 ? Pct(ds, .8f) : 1.2f, 1.2f, 2.6f) * 1.05f; wsum += rad[j] * rad[j]; lob[j] = 1 + (U(R) - .5f) * .16f; lhue[j] = (U(R) - .5f) * .10f;
        }
        var pos = new Vector3[n]; var ln = new Vector3[n]; var jn = new int[n]; var ao = new float[n]; float aoSum = 0; var sq = new Vector3(1, .8f, 1);
        for (int i = 0, tries = 0; i < n; tries++)
        {   // a card on a lobe's shell, seldom deep inside another lobe
            float w = U(R) * wsum; int j = 0; while (j < K - 1 && (w -= rad[j] * rad[j]) > 0) j++;
            var d = Ball(R); if (d.y <= -.45f) d.y *= -.6f; d.Normalize(); float r = rad[j] * (.70f + .42f * Mathf.Pow(U(R), .8f)); var p = ctr[j] + Vector3.Scale(d, sq) * r;
            float ins = 1; for (int q = 0; q < K; q++) if (q != j) ins = Mathf.Min(ins, Div(p - ctr[q], sq).magnitude / rad[q]);
            if (ins < .72f && U(R) < .88f && tries < n * 40) continue;
            float e = Div(p - mid, ext).magnitude, h = (p.y - lo.y) / Mathf.Max(.1f, hi.y - lo.y);
            ao[i] = Mathf.Clamp(.40f + .26f * Mathf.Clamp(e, 0, 1.1f) + .30f * Mathf.Clamp01(h) + .26f * d.y - (ins < .95f ? .10f : 0), .30f, 1.3f); aoSum += ao[i]; pos[i] = p; ln[i] = d; jn[i] = j; i++;
        }
        // the old crown's own colour, lifted and a touch warmer
        var bas = new Vector3(old.x * 1.17f, old.y, old.z * .95f) * (1.52f / (aoSum / n));
        float x0 = (cell % 4) / 4f + .003f, y0 = (cell / 4) / 4f + .003f, x1 = x0 + .244f, y1 = y0 + .244f;
        var o = new V[n * 6 + keep.Count]; float[] sx = { -1, 1, 1, -1, 1, -1 }, sy = { -1, -1, 1, -1, 1, 1 };
        for (int i = 0; i < n; i++)
        {
            var N = (ln[i] * .70f + Div(pos[i] - mid, ext).normalized * .50f + new Vector3(0, .28f, 0)).normalized;
            var t = (ln[i] + Ball(R) * .85f).normalized; var u = Vector3.Cross(t, Ball(R)); if (u.sqrMagnitude < 1e-4f) u = Vector3.Cross(t, new Vector3(.3f, .5f, .8f)); u.Normalize(); var v = Vector3.Cross(t, u);
            bool stray = U(R) < .12f; var p = pos[i]; if (stray) p += ln[i] * .45f; float s = size * (.72f + .5f * U(R)) * (stray ? .75f : 1);
            p.y = Mathf.Min(p.y, top - .75f * s); float rr = new Vector2(p.x, p.z).magnitude, f = Mathf.Min(1, Mathf.Max(0, re - .55f * s) / Mathf.Max(rr, .01f)); p.x *= f; p.z *= f;   // (inside the old outline)
            float hue = (U(R) - .5f) * .10f + lhue[jn[i]]; var c = bas * (ao[i] * lob[jn[i]]); c = new Vector3(c.x * (1 + hue * 1.5f), c.y * (1 + hue * .3f), c.z * (1 - hue)) * 127.5f;
            byte B(float a) => (byte)Mathf.Clamp(Mathf.RoundToInt(a), 0, 255);
            for (int q = 0; q < 6; q++)
            {
                var off = (u * sx[q] + v * sy[q]) * s; ref var w = ref o[i * 6 + q];
                w.p = p + off; w.n = (N + off.normalized * .38f).normalized; w.c = new Color32(B(c.x), B(c.y), B(c.z), B(128 + off.y / 8 * 255)); w.uv = new Vector2(sx[q] < 0 ? x0 : x1, sy[q] < 0 ? y1 : y0);
            }
        }
        for (int k = 0; k < keep.Count; k++) o[n * 6 + k] = keep[k];
        return o;
    }
}
