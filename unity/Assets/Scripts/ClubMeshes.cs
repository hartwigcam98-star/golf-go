using System;
using System.Collections.Generic;
using UnityEngine;

/* The club heads modelled in Blender (unity/SimTests/blender/clubs.py → Resources/clubs/<name>.json, Dec 2 2026).
   A head's frame: x toward the toe along the sole, y up, z toward the target; the origin is the swing data's head point.
   Each mesh has a submesh per slot (body, face, crown, sole, accent, line, groove), coloured by the bag's model. */
public static class ClubMeshes
{
    public class Head { public Mesh mesh; public string[] slots; public Vector3 hosel; }
    static readonly Dictionary<string, Head> cache = new Dictionary<string, Head>();

    public static Head Get(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (cache.TryGetValue(name, out var h)) return h;
        h = null;
        try
        {
            var ta = Resources.Load<TextAsset>("clubs/" + name);
            if (ta)
            {
                var J = (Dictionary<string, object>)GolfGo.Sim.MiniJson.Parse(ta.text);
                int n = Convert.ToInt32(J["n"]); var pb = Convert.FromBase64String((string)J["p"]); var nb = Convert.FromBase64String((string)J["nm"]);
                var v = new Vector3[n]; var nm = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    v[i] = new Vector3(BitConverter.ToInt16(pb, i * 6), BitConverter.ToInt16(pb, i * 6 + 2), BitConverter.ToInt16(pb, i * 6 + 4)) * 1e-5f;
                    nm[i] = new Vector3((sbyte)nb[i * 3], (sbyte)nb[i * 3 + 1], (sbyte)nb[i * 3 + 2]) / 127f;
                }
                var sl = (List<object>)J["slots"]; var tl = (List<object>)J["t"];
                var mesh = new Mesh { name = name }; mesh.vertices = v; mesh.normals = nm;
                var used = new List<string>(); var subs = new List<int[]>();
                for (int s = 0; s < sl.Count; s++)
                {
                    var b = Convert.FromBase64String((string)tl[s] ?? ""); if (b.Length == 0) continue;
                    var t = new int[b.Length / 2]; for (int i = 0; i < t.Length; i++) t[i] = BitConverter.ToUInt16(b, i * 2);
                    used.Add((string)sl[s]); subs.Add(t);
                }
                mesh.subMeshCount = subs.Count; for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
                mesh.RecalculateBounds();
                var hs = (List<object>)J["hosel"];
                h = new Head { mesh = mesh, slots = used.ToArray(), hosel = new Vector3(Convert.ToSingle(hs[0]), Convert.ToSingle(hs[1]), Convert.ToSingle(hs[2])) };
            }
        }
        catch (Exception e) { Debug.LogWarning("club head " + name + ": " + e.Message); h = null; }
        cache[name] = h; return h;
    }

    // a tapered tube along y from -1 (radius .5) to +1 (radius .5*k), closed at both ends: shafts, grips, hosels
    static readonly Dictionary<float, Mesh> tapers = new Dictionary<float, Mesh>();
    public static Mesh Taper(float k)
    {
        if (tapers.TryGetValue(k, out var m) && m) return m;
        const int S = 14; var v = new List<Vector3>(); var nm = new List<Vector3>(); var t = new List<int>();
        float slope = (.5f - .5f * k) / 2f;
        for (int i = 0; i <= S; i++)
        {
            float a = i * Mathf.PI * 2 / S, c = Mathf.Cos(a), s = Mathf.Sin(a); var n = new Vector3(c, slope, s).normalized;
            v.Add(new Vector3(c * .5f, -1, s * .5f)); nm.Add(n); v.Add(new Vector3(c * .5f * k, 1, s * .5f * k)); nm.Add(n);
        }
        for (int i = 0; i < S; i++) { int a = i * 2; t.AddRange(new[] { a, a + 1, a + 3, a, a + 3, a + 2 }); }
        foreach (var (y, r, up) in new[] { (-1f, .5f, false), (1f, .5f * k, true) })
        {
            int c0 = v.Count; v.Add(new Vector3(0, y, 0)); nm.Add(up ? Vector3.up : Vector3.down);
            for (int i = 0; i <= S; i++) { float a = i * Mathf.PI * 2 / S; v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); nm.Add(up ? Vector3.up : Vector3.down); }
            for (int i = 0; i < S; i++) { if (up) t.AddRange(new[] { c0, c0 + 2 + i, c0 + 1 + i }); else t.AddRange(new[] { c0, c0 + 1 + i, c0 + 2 + i }); }
        }
        m = new Mesh { name = "taper" + k }; m.SetVertices(v); m.SetNormals(nm); m.SetTriangles(t, 0); m.RecalculateBounds(); tapers[k] = m; return m;
    }
}
