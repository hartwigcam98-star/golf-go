using System.Collections.Generic;
using UnityEngine;

/* Real materials on the buildings (test, Dec 26 2026; Cam: "make our buildings look more realistic"). The web's buildings come as one
   mesh of flat colours. Classify works out from the shapes and colours alone which triangle is a wall, a roof, stone, glass or trim
   (no new data per course), and GolfGo/Building draws them with one shared picture set (building_tex.bytes: siding, shingles, stone,
   board and batten: bump, shade and openness in one texture read) and glass that reflects the sky.
   Made and tuned in the web renderer first (classify and the textures: unity/SimTests/buildlook/look.js); keep the two alike.
   mat: 0 as before, 1 siding, 2 shingles, 3 stone, 4 board and batten, 5 glass, 6 painted trim; -1 not drawn (the old siding lines). */
public static class BuiltLook
{
    public static bool Old;   // (PerfLab's switch: the buildings as they were)
    public static GameObject NewRoot, OldRoot;
    public static void Apply() { if (NewRoot != null && OldRoot != null) { NewRoot.SetActive(!Old); OldRoot.SetActive(Old); } }

    static Texture2DArray tex;
    public static bool Ready(Material m)
    {
        if (m == null || m.shader == null || !m.shader.isSupported) return false;
        if (tex == null)
        {
            var ta = Resources.Load<TextAsset>("building_tex"); if (ta == null || !SystemInfo.supports2DArrayTextures) return false;
            const int Z = 512, L = 4; var b = ta.bytes; if (b.Length != Z * Z * 4 * L) return false;
            tex = new Texture2DArray(Z, Z, L, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4, name = "Building materials" };
            for (int l = 0; l < L; l++) tex.SetPixelData(b, 0, l, l * Z * Z * 4);
            tex.Apply(true, true); Resources.UnloadAsset(ta);
        }
        m.SetTexture("_BlT", tex); return true;
    }

    public class Wall { public float r, b, lo = 1e9f, hi = -1e9f, a, m; }
    const float S = 6;
    static long Key(int i, int j) => ((long)i << 32) ^ (uint)j;

    public static void Classify(Vector3[] P, Vector3[] N, Color32[] C, out sbyte[] mat, out float[] top, out float[] bot, out Wall[] wl)
    {
        int T = P.Length / 3; mat = new sbyte[T]; top = new float[T]; bot = new float[T]; wl = new Wall[T];
        var alt = new float[T]; var up = new bool[T]; var sm = new bool[T]; var ny = new float[T]; var cx = new float[T]; var cz = new float[T]; var y0 = new float[T]; var y1 = new float[T];
        var hz = new float[T]; var ar = new float[T]; var K = new Vector3[T]; var lum = new float[T];
        for (int t = 0; t < T; t++)
        {
            int o = t * 3; Vector3 p = P[o], a = P[o + 1] - p, b = P[o + 2] - p, e = b - a, g = Vector3.Cross(a, b);
            float gl = Mathf.Max(g.magnitude, 1e-9f); g /= gl; float la = a.magnitude, lb = b.magnitude, le = e.magnitude, lm = Mathf.Max(la, Mathf.Max(lb, le));
            ar[t] = gl / 2; alt[t] = gl / Mathf.Max(lm, 1e-6f); ny[t] = Mathf.Abs(g.y); hz[t] = Mathf.Abs(la == lm ? a.y : lb == lm ? b.y : e.y) / Mathf.Max(lm, 1e-6f);
            sm[t] = Mathf.Abs(Vector3.Dot(g, N[o])) > .9f; up[t] = sm[t] && ny[t] < .12f;
            cx[t] = (P[o].x + P[o + 1].x + P[o + 2].x) / 3; cz[t] = (P[o].z + P[o + 1].z + P[o + 2].z) / 3;
            y0[t] = Mathf.Min(P[o].y, Mathf.Min(P[o + 1].y, P[o + 2].y)); y1[t] = Mathf.Max(P[o].y, Mathf.Max(P[o + 1].y, P[o + 2].y));
            float r = (C[o].r + C[o + 1].r + C[o + 2].r) / 255f, gg = (C[o].g + C[o + 1].g + C[o + 2].g) / 255f, bb = (C[o].b + C[o + 1].b + C[o + 2].b) / 255f, s = r + gg + bb + 1e-6f;
            K[t] = new Vector3(r / s, gg / s, bb / s); lum[t] = s / 9;
        }
        // glass first: dark, blue, upright
        for (int t = 0; t < T; t++) if (up[t] && lum[t] < .075f && K[t].z > K[t].x * 1.45f && K[t].z > K[t].y * 1.12f && y1[t] - y0[t] < 2.2f) mat[t] = 5;
        // walls: upright pieces of one colour standing at least 2.2 yd tall together, in 6-yd squares
        var cell = new Dictionary<long, List<Wall>>();
        for (int t = 0; t < T; t++)
        {
            if (!up[t] || mat[t] != 0 || alt[t] < .7f) continue; long k = Key(Mathf.FloorToInt(cx[t] / S), Mathf.FloorToInt(cz[t] / S));
            if (!cell.TryGetValue(k, out var L)) cell[k] = L = new List<Wall>(); Wall e = null;
            foreach (var w in L) if (Mathf.Abs(w.r - K[t].x) < .014f && Mathf.Abs(w.b - K[t].z) < .014f) { e = w; break; }
            if (e == null) L.Add(e = new Wall { r = K[t].x, b = K[t].z });
            e.lo = Mathf.Min(e.lo, y0[t]); e.hi = Mathf.Max(e.hi, y1[t]); e.a += ar[t]; e.m = Mathf.Max(e.m, lum[t]);
        }
        foreach (var L in cell.Values) L.RemoveAll(w => w.hi - w.lo < 2.2f || w.a < 3);
        Wall Near(int t, float tol)   // the biggest wall round here, of this triangle's colour (tol >= 0) or of any
        {
            int i = Mathf.FloorToInt(cx[t] / S), j = Mathf.FloorToInt(cz[t] / S); Wall b = null;
            for (int a = -1; a <= 1; a++) for (int c = -1; c <= 1; c++) if (cell.TryGetValue(Key(i + a, j + c), out var L)) for (int q = 0; q < L.Count; q++)
                    { var w = L[q]; if (tol >= 0 && (Mathf.Abs(w.r - K[t].x) >= tol || Mathf.Abs(w.b - K[t].z) >= tol)) continue; if (b == null || w.a > b.a) b = w; }
            return b;
        }
        // where the glass is, so a window's crossbars aren't taken for siding lines
        var gls = new Dictionary<long, List<int>>();
        for (int t = 0; t < T; t++) if (mat[t] == 5) { long k = Key(Mathf.FloorToInt(cx[t] / 2), Mathf.FloorToInt(cz[t] / 2)); if (!gls.TryGetValue(k, out var L)) gls[k] = L = new List<int>(); L.Add(t); }
        bool ByGlass(int t)
        {
            int i = Mathf.FloorToInt(cx[t] / 2), j = Mathf.FloorToInt(cz[t] / 2);
            for (int a = -1; a < 2; a++) for (int c = -1; c < 2; c++) if (gls.TryGetValue(Key(i + a, j + c), out var L)) foreach (int g in L)
                        if ((cx[g] - cx[t]) * (cx[g] - cx[t]) + (cz[g] - cz[t]) * (cz[g] - cz[t]) < .64f && y0[t] > y0[g] - .2f && y1[t] < y1[g] + .2f) return true;
            return false;
        }
        for (int t = 0; t < T; t++)
        {
            float tol = .014f + .0006f / Mathf.Max(lum[t], .01f);
            if (mat[t] == 5) { if (Near(t, -1) == null) mat[t] = 0; continue; }
            if (up[t])
            {
                var e = Near(t, tol);
                if (e != null)
                {
                    if (alt[t] < .13f) { mat[t] = (sbyte)(hz[t] < .05f && !ByGlass(t) ? -1 : 6); continue; }
                    mat[t] = 1; if (alt[t] > .3f) wl[t] = e; top[t] = e.hi; bot[t] = e.lo;
                }
                else
                {
                    var w = Near(t, -1);
                    if (w != null && alt[t] > .25f && K[t].x > K[t].z * 1.32f && K[t].y < K[t].x * .98f && y0[t] < w.lo + 1.2f && lum[t] > .05f) { mat[t] = 3; top[t] = y1[t] + 2; bot[t] = w.lo; }
                    else if (w != null) mat[t] = 6;
                }
            }
            else if (sm[t] && ny[t] > .2f && ny[t] < .997f && alt[t] > .25f && ar[t] > .12f && !(K[t].y > K[t].x * 1.1f && K[t].y > K[t].z * 1.25f)) { var w = Near(t, -1); if (w != null && y0[t] > w.lo + 1.6f) mat[t] = 2; }
        }
    }

    // the mesh parts with their materials: uv = the wall's top and foot (the shade under the eaves, the damp at the ground), the colour's
    // alpha = which material, the tangent = along the wall or the eave (Unity's binormal is then up the wall or the slope)
    public static void Prepare(Vector3[] P, Vector3[] N, Color32[] C, out Vector2[] W, out sbyte[] mat)
    {
        Classify(P, N, C, out mat, out var top, out var bot, out var wl); W = new Vector2[P.Length];
        for (int t = 0; t < mat.Length; t++)
        {
            if (mat[t] < 0) continue; var e = wl[t]; byte a = (byte)(mat[t] * 20);
            for (int k = t * 3; k < t * 3 + 3; k++)
            {
                W[k] = new Vector2(top[t], bot[t]); var c = C[k];
                if (e != null)
                {   // the wall's own colour, most of the blotchy old baked shade taken out
                    float l = (c.r + c.g + c.b) / 765f, s = Mathf.Min(8, (e.m * .84f * .72f + l * .28f * .9f) / Mathf.Max(l, 1e-4f));
                    c = new Color32((byte)Mathf.Clamp(c.r * s + .5f, 0, 255), (byte)Mathf.Clamp(c.g * s + .5f, 0, 255), (byte)Mathf.Clamp(c.b * s + .5f, 0, 255), 255);
                }
                c.a = a; C[k] = c;
            }
        }
    }
    public static Vector4 Tan(Vector3 n) { var t = new Vector3(n.z, 0, -n.x); if (t.sqrMagnitude < 1e-6f) t = Vector3.right; t.Normalize(); return new Vector4(t.x, t.y, t.z, 1); }
}
