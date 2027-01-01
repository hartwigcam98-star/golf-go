using System;
using System.Collections.Generic;
using UnityEngine;

/* The bag screen's 3D picture (Jan 1 2027): your golf bag with the clubs in it, one club up close, or the ball, drawn by a camera of
   its own into a texture the screen shows. The heads are the game's own (ClubMeshes), in the colours Golfer.HeadBuild gives each
   model. Everything here is switched on only while its picture is taken, so the game's camera never sees it, and nothing is drawn
   unless something moved. Shader: GolfGo/Bag (its own lights). */
public class BagStage
{
    const int Layer = 31;
    readonly GameObject root; readonly Camera cam; Transform show; RenderTexture rt; readonly Material mat0;
    readonly Dictionary<string, Material> mats = new Dictionary<string, Material>(); readonly List<Mesh> made = new List<Mesh>();
    readonly List<(string id, Transform at)> heads = new List<(string, Transform)>();   // (in the whole bag: where each head is, for taps)
    bool bag; float size = .1f;
    public float rotX, rotY;   // radians; rotY turns left to right as the finger does
    public RenderTexture Pic => rt;

    public BagStage()
    {
        root = new GameObject("Bag stage") { hideFlags = HideFlags.HideAndDontSave }; root.transform.position = new Vector3(0, -500, 0);
        var c = new GameObject("Bag camera"); c.transform.SetParent(root.transform, false); cam = c.AddComponent<Camera>(); cam.enabled = false; cam.cullingMask = 1 << Layer;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hud.BagSky; cam.fieldOfView = 28; cam.nearClipPlane = .01f; cam.farClipPlane = 20; cam.allowHDR = false; cam.allowMSAA = true; cam.useOcclusionCulling = false;
        mat0 = Resources.Load<Material>("Mats/GGBag"); if (!mat0) { Debug.LogWarning("Mats/GGBag missing: the bag screen uses Standard"); mat0 = new Material(Shader.Find("Standard")); }
    }
    public void Size(int w, int h)
    {
        if (rt != null && rt.width == w && rt.height == h) return;
        if (rt != null) { cam.targetTexture = null; rt.Release(); UnityEngine.Object.Destroy(rt); }
        rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "Bag picture" }; rt.Create();
    }
    public void Close()
    {
        cam.targetTexture = null; if (rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); rt = null; }
        Clear(); foreach (var m in mats.Values) UnityEngine.Object.Destroy(m); mats.Clear(); UnityEngine.Object.Destroy(root);
    }
    void Clear()
    {
        if (show) UnityEngine.Object.Destroy(show.gameObject); show = null; heads.Clear(); foreach (var m in made) UnityEngine.Object.Destroy(m); made.Clear();
    }

    // ---------- materials and parts ----------
    Material Mat(string hex, float metal, float rough)
    {
        string k = hex + "/" + metal + "/" + rough; if (mats.TryGetValue(k, out var m)) return m;
        m = new Material(mat0); m.SetColor("_Color", Hud.Hex(hex)); m.SetFloat("_Metallic", metal); m.SetFloat("_Rough", rough); mats[k] = m; return m;
    }
    Material Paint(string hex) => Mat(hex, .15f, .25f);
    Material Metal(string hex, float rough = .3f) => Mat(hex, .75f, rough);
    static Transform Node(string n, Transform p) { var o = new GameObject(n) { layer = Layer }; o.transform.SetParent(p, false); return o.transform; }
    static Transform Part(string n, Transform p, Mesh mesh, params Material[] m)
    {
        var t = Node(n, p); t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterials = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; return t;
    }
    Mesh Own(Mesh m) { made.Add(m); return m; }
    // a ring (arc < 1: part of one) of radius R and thickness r, standing in the x-y plane
    Mesh Ring(float R, float r, float arc)
    {
        const int A = 48, B = 12; var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i <= A; i++) for (int j = 0; j <= B; j++)
            {
                float a = i / (float)A * arc * Mathf.PI * 2, b = j / (float)B * Mathf.PI * 2; var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); var d = o * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                v.Add(o * R + d * r); n.Add(d); if (i < A && j < B) { int k = i * (B + 1) + j; t.AddRange(new[] { k, k + 1, k + B + 2, k, k + B + 2, k + B + 1 }); }
            }
        var m = new Mesh { name = "Ring" }; m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds(); return Own(m);
    }
    // a pocket: a box with round corners and a bevelled edge, its front at -z
    Mesh Pocket(float w, float h, float d, float r)
    {
        const int Q = 8; const float bv = .012f; var v = new List<Vector3>(); var t = new List<int>(); int N = 4 * (Q + 1);
        Vector2 P(int i, float grow)
        {
            i %= N; int c = i / (Q + 1); float a = (c + (i % (Q + 1)) / (float)Q) * Mathf.PI / 2; float cx = (c == 0 || c == 3 ? 1 : -1) * (w / 2 - r), cy = (c < 2 ? 1 : -1) * (h / 2 - r);
            return new Vector2(cx + Mathf.Cos(a) * (r + grow), cy + Mathf.Sin(a) * (r + grow));
        }
        void Band(float g0, float z0, float g1, float z1)
        {
            int o = v.Count; for (int i = 0; i < N; i++) { var a = P(i, g0); var b = P(i, g1); v.Add(new Vector3(a.x, a.y, z0)); v.Add(new Vector3(b.x, b.y, z1)); }
            for (int i = 0; i < N; i++) { int a = o + i * 2, b = o + (i + 1) % N * 2; t.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b }); }
        }
        Band(0, 0, 0, -(d - bv)); Band(0, -(d - bv), -bv * .7f, -d);
        int f = v.Count; v.Add(new Vector3(0, 0, -d)); for (int i = 0; i < N; i++) { var a = P(i, -bv * .7f); v.Add(new Vector3(a.x, a.y, -d)); }
        for (int i = 0; i < N; i++) t.AddRange(new[] { f, f + 1 + i, f + 1 + (i + 1) % N });
        var m = new Mesh { name = "Pocket" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return Own(m);
    }
    Mesh Disc(float r)
    {
        var v = new List<Vector3> { Vector3.zero }; var n = new List<Vector3> { Vector3.up }; var t = new List<int>();
        for (int i = 0; i < 40; i++) { float a = i / 40f * Mathf.PI * 2; v.Add(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r)); n.Add(Vector3.up); t.AddRange(new[] { 0, 1 + (i + 1) % 40, 1 + i }); }
        var m = new Mesh { name = "Disc" }; m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds(); return Own(m);
    }

    // ---------- a club: its head at the origin as it sits at address (x the toe, z the target), the shaft up its lie ----------
    static string Ok(string g, params string[] ok) => Array.IndexOf(ok, g) >= 0 ? g : "std";
    Transform Club(Transform p, GolfGo.Sim.Club c, string[] q, float len, out float lie, out Vector3 hosel, out Transform head)
    {
        var o = Node(c.id, p); string id = c.id, drv = q[0], irn = q[1], wdg = q[2], ptr = q[3]; bool wood = c.kind == "wood", hyb = c.kind == "hybrid", wedge = c.kind == "wedge" && id != "PW";
        string nm = c.putter ? "p_" + Ok(ptr, "blade", "mallet") : wood ? "w_" + id : hyb ? "h_" + id : id == "DI" ? "i_di" : wedge ? "g_" + Ok(wdg, "high", "low", "milled") + "_" + id : "i_" + Ok(irn, "cav", "forged", "blade") + "_" + id;
        lie = (wood ? 58 : hyb ? 60 : c.putter ? 71 : 62 + ((float)c.deg - 26) * .07f) * Mathf.Deg2Rad; hosel = Vector3.zero; head = null;
        var h = ClubMeshes.Get(nm); if (h == null) return o;
        var col = new Dictionary<string, Material>(); var scl = Vector3.one; string steel = "#c4ccd2", shaft = "#c9d3da";
        if (wood || hyb)
        {
            string b = hyb ? "#2c3135" : "#23292e", a = null;
            if (wood && drv == "bomb") { scl = new Vector3(1.08f, 1.12f, 1.15f); b = "#141618"; a = "#e0482f"; }
            else if (wood && drv == "max") { scl = new Vector3(1.12f, .86f, 1.16f); b = "#22344a"; a = "#7fc4ff"; }
            else if (wood && drv == "shape") { scl = new Vector3(.9f, 1.06f, .86f); b = "#4a3a2c"; a = "#d8b46a"; }
            col["crown"] = col["body"] = Paint(b); col["face"] = Metal("#454b52", .5f); col["sole"] = a != null ? Paint(a) : Metal("#9aa5ad"); col["accent"] = Paint(a ?? "#9aa5ad"); shaft = "#2c3036";
        }
        else if (c.putter)
        {
            string b = ptr == "blade" ? "#b9c3c9" : ptr == "mallet" ? "#2a2e33" : "#23292e";
            col["body"] = ptr == "blade" ? Metal(b) : Paint(b); col["face"] = Metal(ptr == "blade" ? "#a7b1b7" : "#3a3f45", .5f); col["accent"] = Metal("#3a3f45", .5f); col["line"] = Mat("#ffffff", 0, .4f);
        }
        else
        {
            steel = wedge ? (wdg == "high" ? "#202326" : wdg == "low" ? "#8d969c" : wdg == "milled" ? "#9a6a48" : "#c3cbd0") : id == "DI" ? "#4a5157" : irn == "cav" ? "#b8c0c6" : irn == "forged" ? "#959ea4" : irn == "blade" ? "#e6edf1" : "#c4ccd2";
            col["body"] = Metal(steel); col["face"] = Metal(steel, .5f); col["accent"] = Paint("#3f6f9a");
        }
        col["groove"] = Mat("#3a3f45", .3f, .6f);
        var ms = new Material[h.slots.Length]; for (int i = 0; i < ms.Length; i++) ms[i] = col.TryGetValue(h.slots[i], out var m) ? m : col["body"];
        head = Part("Head", o, h.mesh, ms); head.localScale = scl; hosel = Vector3.Scale(h.hosel, scl);
        var d = new Vector3(-Mathf.Cos(lie), Mathf.Sin(lie), 0); var hs = hosel;
        void Rod(float a, float b, float r0, float r1, Material m)
        {
            var t = Part("Rod", o, ClubMeshes.Taper(Mathf.Round(r1 / r0 * 100) / 100), m); t.localPosition = hs + d * ((a + b) / 2); t.localRotation = Quaternion.FromToRotation(Vector3.up, d); t.localScale = new Vector3(r0 * 2, (b - a) / 2, r0 * 2);
        }
        Rod(-.012f, .035f, .0068f, .0062f, wood || hyb ? Mat("#1d2024", .3f, .3f) : c.putter && ptr != "blade" ? col["body"] : Metal(steel));
        Rod(.03f, .05f, .0058f, .0052f, Mat("#15181b", .1f, .4f)); Rod(.045f, len, .0045f, .0062f, Mat(shaft, wood || hyb ? .3f : .8f, .3f));
        return o;
    }

    // ---------- what's on show ----------
    public void ShowBag(List<GolfGo.Sim.Club> clubs, string[] gear)
    {
        Clear(); bag = true; show = Node("Bag", root.transform); var b = Node("Body", show); b.localScale = new Vector3(1.12f, 1, 1.12f);
        void Cyl(float r0, float r1, float h, float y, string c) { var t = Part("Cyl", b, ClubMeshes.Taper(Mathf.Round(r1 / r0 * 1000) / 1000), Mat(c, 0, .6f)); t.localPosition = new Vector3(0, y, 0); t.localScale = new Vector3(r0 * 2, h / 2, r0 * 2 * .86f); }
        Cyl(.145f, .14f, .05f, .025f, "#12283b"); Cyl(.135f, .14f, .66f, .37f, "#fff6dc"); Cyl(.1375f, .1385f, .035f, .1f, "#ffc93c"); Cyl(.143f, .143f, .03f, .56f, "#ff6a48"); Cyl(.15f, .16f, .09f, .735f, "#12283b");
        var rim = Part("Rim", b, Ring(.15f, .014f, 1), Mat("#ffc93c", 0, .5f)); rim.localRotation = Quaternion.Euler(90, 0, 0); rim.localScale = new Vector3(1, .86f, 1); rim.localPosition = new Vector3(0, .78f, 0);
        var hole = Part("Inside", b, Disc(.148f), Mat("#0a141d", 0, 1)); hole.localScale = new Vector3(1, 1, .86f); hole.localPosition = new Vector3(0, .782f, 0);
        void Pkt(float w, float h, float d, float r, string c, float y, float z) { var t = Part("Pocket", b, Pocket(w, h, d, r), Mat(c, 0, .65f)); t.localPosition = new Vector3(0, y, -z); }
        Pkt(.16f, .24f, .06f, .03f, "#2f86c4", .24f, .1f); Pkt(.13f, .13f, .045f, .025f, "#12283b", .47f, .1f); Pkt(.07f, .012f, .018f, .005f, "#ffc93c", .33f, .158f);
        var st = Part("Strap", b, Ring(.17f, .017f, .5f), Mat("#ff6a48", 0, .7f)); st.localRotation = Quaternion.Euler(0, 0, -90); st.localScale = new Vector3(.55f, 1, 1); st.localPosition = new Vector3(.125f, .46f, 0);
        // the clubs, head up, in three rows: the longest at the back; each leans a little outward
        int n = clubs.Count; var rows = new[] { (0, 4), (4, 9), (9, Mathf.Max(n, 10)) };
        for (int i = 0; i < n; i++)
        {
            int r = i < 4 ? 0 : i < 9 ? 1 : 2; var (a, z) = rows[r]; int cnt = Mathf.Min(z, n) - a; float t = cnt > 1 ? (i - a) / (float)(cnt - 1) - .5f : 0;
            float H = (r == 0 ? 1.17f : r == 1 ? 1.05f : .95f) + (clubs[i].kind == "wood" ? .015f * (3 - i) : 0) + (i % 2 == 1 ? .028f : 0), zz = (r - 1) * .08f;
            var lean = Node("Lean", show); lean.localPosition = new Vector3(t * (r == 1 ? .22f : .2f), .74f, -zz); lean.localRotation = Quaternion.AngleAxis(-zz * .9f * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-t * (r == 2 ? .45f : .5f) * Mathf.Rad2Deg, Vector3.forward);
            var w = Node("Turn", lean); w.localPosition = new Vector3(0, H - .74f, 0); w.localRotation = Quaternion.AngleAxis(-(t * 1.1f + (r == 0 ? .5f : .15f)) * Mathf.Rad2Deg, Vector3.up);
            var tip = Node("Tip", w); var k = Club(tip, clubs[i], gear, H - .5f, out float lie, out var hs, out var hd); tip.localRotation = Quaternion.AngleAxis(-(1.5f * Mathf.PI - lie) * Mathf.Rad2Deg, Vector3.forward); k.localPosition = -hs;
            heads.Add((clubs[i].id, hd ? hd : tip));
        }
        show.gameObject.SetActive(false);
    }
    public void ShowClub(GolfGo.Sim.Club c, string[] gear)
    {
        Clear(); bag = false; show = Node("Club", root.transform); var k = Club(show, c, gear, .5f, out _, out _, out var hd); size = .1f;
        if (hd) { var b = hd.GetComponent<MeshFilter>().sharedMesh.bounds; var s = Vector3.Scale(b.size, hd.localScale); var m = Vector3.Scale(b.center, hd.localScale); k.localPosition = new Vector3(-m.x + s.x * .12f, -m.y - s.y * .25f, -m.z); size = Mathf.Max(s.x, s.z, s.y * 1.1f) * .98f; }
        show.gameObject.SetActive(false);
    }
    public void ShowBall(string ball)
    {
        Clear(); bag = false; show = Node("Ball", root.transform); size = .034f;
        var m = Mat(ball == "dist" ? "#ffed47" : ball == "low" ? "#ff8524" : "#ffffff", 0, .31f); m.SetFloat("_Dimple", 1);
        Part("Ball", show, Own(Sphere()), m).localScale = Vector3.one * .0428f; show.gameObject.SetActive(false);
    }
    static Mesh Sphere()
    {
        const int A = 64, B = 40; var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
        for (int j = 0; j <= B; j++) for (int i = 0; i <= A; i++)
            {
                float a = j / (float)B * Mathf.PI, b = i / (float)A * Mathf.PI * 2; var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b)); v.Add(d * .5f); n.Add(d);
                if (i < A && j < B) { int k = j * (A + 1) + i; t.AddRange(new[] { k, k + 1, k + A + 2, k, k + A + 2, k + A + 1 }); }
            }
        var m = new Mesh { name = "Ball" }; m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
    }

    // ---------- the picture ----------
    void Pose()
    {
        float a = rt.width / (float)rt.height; cam.aspect = a; var ct = cam.transform;
        if (bag) { show.localRotation = Quaternion.AngleAxis(-rotY * Mathf.Rad2Deg, Vector3.up); ct.localPosition = new Vector3(0, 1.3f, -Mathf.Max(1.62f, 1.35f / a)); ct.localRotation = Quaternion.LookRotation(new Vector3(0, .9f, 0) - ct.localPosition); }
        else { show.localRotation = Quaternion.AngleAxis(-rotX * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-rotY * Mathf.Rad2Deg, Vector3.up); ct.localPosition = new Vector3(0, 0, -size * .68f / Mathf.Tan(14 * Mathf.Deg2Rad) / Mathf.Min(1, a * .85f)); ct.localRotation = Quaternion.identity; }
    }
    public void Draw()
    {
        if (!show || rt == null) return; Pose(); cam.targetTexture = rt; show.gameObject.SetActive(true);
        try { cam.Render(); } finally { show.gameObject.SetActive(false); }
    }
    // the club whose head is nearest a tap (0..1 across the picture, from its bottom left), within reach of a fingertip
    public string Pick(Vector2 uv, float reachPx)
    {
        if (!bag || !show || rt == null) return null; Pose(); string best = null; float bd = reachPx;
        foreach (var (id, at) in heads) { var p = cam.WorldToViewportPoint(at.position); float d = new Vector2((p.x - uv.x) * rt.width, (p.y - uv.y) * rt.height).magnitude; if (d < bd) { bd = d; best = id; } }
        return best;
    }
}
