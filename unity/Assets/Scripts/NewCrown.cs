using System.Collections.Generic;
using UnityEngine;

/* The look test's new tree crowns (Dec 28 2026, Cam: "I want to see a few examples of what we could do and how it would run").
   Each broadleaf model the game already has is regrown as it loads: the same trunk and the same outline (so what the ball hits doesn't
   change), but the crown is about 24 lobes of many small leaf cards, lit as round shapes, darker inside and underneath. Conifers, palms
   and the rest keep their shape and only take the new light. Nothing extra to download: works on every course.
   Tuned on the web's Troy Burne 1 first; the numbers are carried over as they were. */
public static class NewCrown
{
    struct V { public Vector3 p, n; public Color32 c; public Vector2 uv; }
    // which picture in leaves2.png each species uses (4 x 4 cells); species not here keep their old crowns
    static readonly Dictionary<string, int> Cell = new Dictionary<string, int> { { "buroak", 0 }, { "oak", 1 }, { "maple", 2 }, { "cottonwood", 4 }, { "aspen", 8 }, { "birch", 8 }, { "willow", 5 },
        { "liveoak", 0 }, { "wateroak", 1 }, { "sweetgum", 2 }, { "tulip", 4 } };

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
        if (Cell.TryGetValue(sp, out int cell) && P[2].Length >= 6 * 25)
        {
            int seed = 7; foreach (char ch in key) seed = seed * 31 + ch; var R = new System.Random(seed & 0x7fffffff);
            bool small = sp == "birch" || sp == "aspen"; int n = small ? 155 : 360; float s = small ? .63f : .97f;   // (Jan 1 2027, lighter than today's trees: Troy Burne counts 25% fewer triangles and 21% less leaf than the old ones)
            var near = Grow(P[2], cell, R, n, s); var far = Grow(P[2], cell, R, small ? 39 : 78, s * 1.62f);
            if (near != null && far != null) { P[2] = near; P[5] = far; P[4] = P[1] = Core(P[1]); P[0] = P[3]; }   // (and the simpler trunk near too)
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
