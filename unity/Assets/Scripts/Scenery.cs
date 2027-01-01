using System.Collections.Generic;
using UnityEngine;

/* The scenery the web game adds round a hole beyond its built mesh (export_scenery.js: hNN_scen.json, only holes that have any):
   - waterfalls (per-hole-scene-content.js r3Waterfalls: Ross Bridge, Mystic Lake): two layers of falling sheet that leave the lip,
     arc out and drop into the pool, and the foam pool where they land, drawn with GolfGo/Waterfall (moving streaks and rings);
   - lettered signs (r3Signs: the "Mystic Lake" script on the hotel tower): a panel with the words, unlit, just off the wall;
   - cattail clumps in and by the water (r3Reeds: Rush Creek, Mystic Lake), the web's clump (blades, a few brown heads) placed,
     turned, sized and tinted per clump, in one mesh with the built things' material (both faces). Far more clumps than a phone
     wants are kept to the ones nearest the hole's line;
   - mountains on the horizon (r3Mountains: Port Ludlow's Olympics), drawn with GolfGo/Mountains just after the sky. Web coordinates (x, y up, z along) become Unity's (x, y, -z). */
public static class Scenery
{
    [System.Serializable] class Wf { public float x, z, ux, uz, top, bot, S; public int hill; }
    [System.Serializable] class Sign { public float x, y, z, nx, nz, w, h; public string text, bg, fg; public int it; }
    [System.Serializable] class Scen { public Wf[] wf; public Sign[] sign; public float[] reed, proto, protoF, mt; }

    public static void Build(string holePath, Transform parent, List<Object> assets, Vector2 tee, Vector2 pin)
    {
        var ta = CourseStore.Load<TextAsset>(holePath + "_scen"); if (ta == null) return;
        Scen S; try { S = JsonUtility.FromJson<Scen>(ta.text); } catch { return; } if (S == null) return;
        var root = new GameObject("Scenery"); root.transform.SetParent(parent, false);
        if (S.wf != null && S.wf.Length > 0) Waterfalls(S.wf, root.transform, assets);
        if (S.mt != null && S.mt.Length >= 3) Mountains(S.mt, root.transform, assets);
        if (S.sign != null) foreach (var sg in S.sign) SignAt(sg, root.transform, assets);
        if (S.reed != null && S.reed.Length >= 7 && S.proto != null) Reeds(S, root.transform, assets, tee, pin);
    }

    static Vector3 U(float x, float y, float z) => new Vector3(x, y, -z);
    // the peaks (compass bearing, degrees above level, snow 0 to 1), as the web draws them: the same ridge line, colours and snow line.
    // A vertex is a direction from the eye (the shader puts it behind everything)
    static void Mountains(float[] mt, Transform root, List<Object> assets)
    {
        var mat = Resources.Load<Material>("Mats/Mountains"); if (mat == null || mat.shader == null || !mat.shader.isSupported) return;
        const float st = .25f; var P = new List<Vector3>(); var C = new List<Color>(); var I = new List<int>(); int np = mt.Length / 3;
        float Da(float a, float b) => Mathf.Abs(Mathf.Repeat(a - b + 540, 360) - 180); float Sin(float x) => Mathf.Sin(x);
        float Top(float b) { float e = .9f; for (int k = 0; k < np; k++) e = Mathf.Max(e, mt[k * 3 + 1] - Da(b, mt[k * 3]) * (.17f + .05f * Sin(mt[k * 3] * 3.1f))); return e + .15f * Sin(b * 1.9f) + .1f * Sin(b * 5.3f + 1) + .07f * Sin(b * 11.7f + 2) + .04f * Sin(b * 23 + .5f); }
        Vector3 Pt(float b, float e, float k = 1) { float a = b * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a) * k, Mathf.Tan(e * Mathf.Deg2Rad), Mathf.Cos(a) * k); }
        Color Lin(int r, int g, int b) { float L(int v) => Mathf.Pow(v / 255f, 2.2f) * 1.1f; return new Color(L(r), L(g), L(b), 1); } Color Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1);
        Color foot = Lin(0xa9, 0xbf, 0xd4), mid = Lin(0x81, 0x99, 0xb8), hi = Lin(0x65, 0x80, 0xa6), snow = Lin(0xe8, 0xee, 0xf6);
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color c0, Color c1) { int q = P.Count; P.Add(a); P.Add(b); P.Add(c); P.Add(d); C.Add(c0); C.Add(c0); C.Add(c1); C.Add(c1); I.Add(q); I.Add(q + 1); I.Add(q + 2); I.Add(q); I.Add(q + 2); I.Add(q + 3); }
        for (int i = 0; i < 1440; i++)
        {
            float b = i * st, m = 99, sk = 0; for (int q = 0; q < np; q++) { float d = Da(b, mt[q * 3]); m = Mathf.Min(m, d); if (d < 6) sk = Mathf.Max(sk, mt[q * 3 + 2]); }
            if (m > 12) continue;
            float k = Mathf.Clamp01((12 - m) / 6), e0 = Top(b) * k - 1.95f * (1 - k), e1 = Top(b + st) * k - 1.95f * (1 - k); var c1 = Mul(hi, .9f + .2f * Sin(b * 7.3f) * Sin(b * 2.9f));
            Quad(Pt(b, -2), Pt(b + st, -2), Pt(b + st, e1 * .35f), Pt(b, e0 * .35f), foot, mid); Quad(Pt(b, e0 * .35f), Pt(b + st, e1 * .35f), Pt(b + st, e1), Pt(b, e0), mid, c1);
            if (sk > 0 && e0 > 1.2f)
            {   // the snow, from a wandering line up
                float Sl(float e, float x) => Mathf.Min(e, Mathf.Max(1.1f, e * (1 - .34f * sk) + .2f * Sin(x * 2.7f) + .12f * Sin(x * 6.1f + 1))); var c = Mul(snow, .93f + .07f * Sin(b * 3.7f));
                Quad(Pt(b, Sl(e0, b)), Pt(b + st, Sl(e1, b + st)), Pt(b + st, e1), Pt(b, e0), Mul(c1 + c, .5f), c);
            }
        }
        if (P.Count == 0) return;
        var ms = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; ms.SetVertices(P); ms.SetColors(C); ms.SetTriangles(I, 0); ms.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f); ms.UploadMeshData(true); assets.Add(ms);
        var go = new GameObject("Mountains"); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = ms; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
    }
    static void Waterfalls(Wf[] L, Transform root, List<Object> assets)
    {
        var mat = Resources.Load<Material>("Mats/Waterfall"); if (mat == null || mat.shader == null || !mat.shader.isSupported) return;
        var P = new List<Vector3>(); var UV = new List<Vector2>(); var K = new List<Vector2>(); var I = new List<int>();
        int Vtx(Vector3 p, float u, float v, float k) { P.Add(p); UV.Add(new Vector2(u, v)); K.Add(new Vector2(k, 0)); return P.Count - 1; }
        foreach (var w in L)
        {
            float S = w.S > 0 ? w.S : 1, px = -w.uz, pz = w.ux;
            foreach (float k in new[] { 0f, .4f })
            {   // the sheet: leaves the lip, arcs out and drops into the pool
                const int SN = 14, AN = 6; float o = k > 0 ? .12f : 0; int b0 = P.Count;
                for (int i = 0; i <= SN; i++)
                {
                    float sv = i / (float)SN, v = (-.35f + 2.15f * Mathf.Pow(sv, .8f)) * S + o, y = w.top - (w.top - w.bot) * Mathf.Pow(sv, 1.5f), fw = (1.05f + .45f * sv) * (k > 0 ? .82f : 1) * S;
                    for (int j = 0; j <= AN; j++) { float a = j / (float)AN, u = (a - .5f) * 2 * fw; Vtx(U(w.x + px * u + w.ux * v, y + (k > 0 ? .04f : 0), w.z + pz * u + w.uz * v), a, sv, k); }
                }
                for (int i = 0; i < SN; i++) for (int j = 0; j < AN; j++) { int q = b0 + i * (AN + 1) + j; I.Add(q); I.Add(q + AN + 2); I.Add(q + 1); I.Add(q); I.Add(q + AN + 1); I.Add(q + AN + 2); }
            }
            {   // the foam pool where it lands
                float cx = w.x + w.ux * 1.9f * S, cz = w.z + w.uz * 1.9f * S; const int RN = 6, AN = 20; int b0 = P.Count;
                for (int i = 0; i <= RN; i++) { float r = i / (float)RN, rr = (.25f + (w.hill == 1 ? .7f : 2.6f) * r) * S; for (int j = 0; j <= AN; j++) { float an = j / (float)AN * Mathf.PI * 2; Vtx(U(cx + Mathf.Cos(an) * rr * 1.1f, w.bot + .05f, cz + Mathf.Sin(an) * rr * .9f), r, j / (float)AN, 1); } }
                for (int i = 0; i < RN; i++) for (int j = 0; j < AN; j++) { int q = b0 + i * (AN + 1) + j; I.Add(q); I.Add(q + AN + 2); I.Add(q + 1); I.Add(q); I.Add(q + AN + 1); I.Add(q + AN + 2); }
            }
        }
        var me = new Mesh { name = "Waterfalls" }; me.SetVertices(P); me.SetUVs(0, UV); me.SetUVs(1, K); me.SetTriangles(I, 0); me.RecalculateBounds(); assets.Add(me);
        var go = new GameObject("Waterfalls"); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = me;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
    }

    static Font signFont;
    static void SignAt(Sign sg, Transform root, List<Object> assets)
    {
        if (string.IsNullOrEmpty(sg.text) || sg.w <= 0) return;
        // a small world-space canvas: the panel and the words, facing out of the wall (the web's plane faces +z turned by atan2(nx, nz))
        var go = new GameObject("Sign " + sg.text, typeof(RectTransform)); go.transform.SetParent(root, false);
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)go.transform; const float PX = 100; rt.sizeDelta = new Vector2(sg.w * PX, sg.h * PX); rt.localScale = Vector3.one / PX;
        rt.position = U(sg.x, sg.y, sg.z);
        var n = new Vector3(sg.nx, 0, -sg.nz); rt.rotation = Quaternion.LookRotation(-n, Vector3.up);   // (a canvas shows its face along -forward)
        ColorUtility.TryParseHtmlString(sg.bg ?? "#1d2a36", out var bg); ColorUtility.TryParseHtmlString(sg.fg ?? "#ffffff", out var fg);
        var bgo = new GameObject("Panel", typeof(RectTransform)); bgo.transform.SetParent(go.transform, false); var im = bgo.AddComponent<UnityEngine.UI.Image>(); im.color = bg;
        var br = (RectTransform)bgo.transform; br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero;
        var tgo = new GameObject("Words", typeof(RectTransform)); tgo.transform.SetParent(go.transform, false); var t = tgo.AddComponent<UnityEngine.UI.Text>();
        if (signFont == null) signFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.font = signFont; t.text = sg.text; t.color = fg; t.alignment = TextAnchor.MiddleCenter; t.fontStyle = sg.it == 1 ? FontStyle.BoldAndItalic : FontStyle.Bold;
        t.resizeTextForBestFit = true; t.resizeTextMinSize = 10; t.resizeTextMaxSize = Mathf.RoundToInt(sg.h * PX * .72f); t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
        var tr = (RectTransform)tgo.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(sg.w * PX * .04f, 0); tr.offsetMax = new Vector2(-sg.w * PX * .04f, 0);
    }

    static void Reeds(Scen S, Transform root, List<Object> assets, Vector2 tee, Vector2 pin)
    {
        var bm = Resources.Load<Material>("Mats/Built"); if (bm == null || bm.shader == null || !bm.shader.isSupported) return;
        int n = S.reed.Length / 7; const int CAP = 2400, NEAR = 700;
        // the clumps nearest the hole's line (tee to pin) first
        var ord = new List<(float d, int i)>(n); var ab = pin - tee; float l2 = Mathf.Max(ab.sqrMagnitude, 1);
        for (int i = 0; i < n; i++) { var p = new Vector2(S.reed[i * 7], S.reed[i * 7 + 1]); float t = Mathf.Clamp01(Vector2.Dot(p - tee, ab) / l2); ord.Add(((p - (tee + ab * t)).sqrMagnitude, i)); }
        if (n > CAP || n > NEAR) ord.Sort((a, b) => a.d.CompareTo(b.d));
        float[] near = S.proto, far = S.protoF ?? S.proto; int keep = Mathf.Min(n, CAP);
        var mat = new Material(bm) { name = "Reeds" }; mat.SetFloat("_Cull", 0); assets.Add(mat);
        var V = new List<Vector3>(); var N = new List<Vector3>(); var C = new List<Color32>(); var T = new List<int>(); int part = 0;
        void Flush()
        {
            if (V.Count == 0) return;
            var me = new Mesh { name = "Reeds", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; me.SetVertices(V); me.SetNormals(N); me.SetColors(C); me.SetTriangles(T, 0); me.RecalculateBounds(); assets.Add(me);
            var go = new GameObject("Reeds " + (part++)); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = me;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = true;
            V.Clear(); N.Clear(); C.Clear(); T.Clear();
        }
        for (int q = 0; q < keep; q++)
        {
            int i = ord[q].i, o = i * 7; float x = S.reed[o], y = S.reed[o + 1], bse = S.reed[o + 2], H = S.reed[o + 3], s = S.reed[o + 4], a = S.reed[o + 5], tn = S.reed[o + 6];
            var pr = q < NEAR ? near : far; float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            // three's rotation about y by a: (x, z) -> (x cos a + z sin a, -x sin a + z cos a)
            var tint = new Color(tn, tn * (.97f + .06f * ((a * 3) % 1 + 1) % 1), tn * .92f);
            int b0 = V.Count;
            for (int k = 0; k + 8 < pr.Length; k += 9)
            {
                float px = pr[k] * s, py = pr[k + 1] * H, pz = pr[k + 2] * s;
                float rx = px * ca + pz * sa, rz = -px * sa + pz * ca;
                V.Add(U(x + rx, bse + py, y + rz));
                float nx = pr[k + 3], ny = pr[k + 4], nz = pr[k + 5], qx = nx * ca + nz * sa, qz = -nx * sa + nz * ca; N.Add(new Vector3(qx, ny, -qz).normalized);
                // (the clump's colours: hexc's, squared into linear light as r3Geo does, times the clump's tint)
                C.Add(new Color(pr[k + 6] * pr[k + 6] * tint.r, pr[k + 7] * pr[k + 7] * tint.g, pr[k + 8] * pr[k + 8] * tint.b, 1));
            }
            for (int v = b0; v + 2 < V.Count; v += 3) { T.Add(v); T.Add(v + 2); T.Add(v + 1); }   // (mirrored: rewound)
            if (V.Count > 200000) Flush();
        }
        Flush();
    }
}
