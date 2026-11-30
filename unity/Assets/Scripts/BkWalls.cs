using System.Collections.Generic;
using UnityEngine;

/* The drawn bunker faces (bunkers.js r3BunkerFaces, Tiburón): the wall down the high side of each faced bunker, in the course's
   wall picture (bk_sod.png: stacked turf), and the strip of turf over its top in the ground's own material. Geometry exported
   from the web (export_bunkers.js: hNN_bk.json); web (x, y up, z) to Unity (x, y, -z). Both faces of the wall are drawn. */
public static class BkWalls
{
    [System.Serializable] class Wall { public string fs; public float[] p, u; public int[] i; }
    [System.Serializable] class Strip { public float[] p; public int[] i; }
    [System.Serializable] class F { public Wall[] wall; public Strip strip; }
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    public static void Build(string holePath, string cid, Transform parent, List<Object> assets, Material ground)
    {
        var ta = CourseStore.Load<TextAsset>(holePath + "_bk"); if (ta == null) return;
        F f; try { f = JsonUtility.FromJson<F>(ta.text); } catch { return; } if (f == null) return;
        var root = new GameObject("Bunker faces"); root.transform.SetParent(parent, false);
        if (f.wall != null) foreach (var w in f.wall)
            {
                if (w.p == null || w.i == null || w.i.Length < 3) continue;
                string key = cid + "/" + (w.fs ?? "sod");
                if (!mats.TryGetValue(key, out var m) || m == null)
                {
                    var tx = CourseStore.Load<Texture2D>(cid + "/bk_" + (w.fs ?? "sod")); m = new Material(Shader.Find("Standard")) { color = Color.white };
                    if (tx != null) { tx.wrapMode = TextureWrapMode.Repeat; m.mainTexture = tx; } else m.color = new Color(.36f, .48f, .23f);
                    m.SetFloat("_Glossiness", .05f); mats[key] = m;
                }
                Add(root.transform, "Wall", w.p, w.u, w.i, m, assets, true);
            }
        if (f.strip != null && f.strip.p != null && f.strip.i != null && ground != null) Add(root.transform, "Turf", f.strip.p, null, f.strip.i, ground, assets, false);
    }
    static void Add(Transform root, string name, float[] p, float[] u, int[] idx, Material m, List<Object> assets, bool both)
    {
        int n = p.Length / 3; var V = new List<Vector3>(n * 2); var UV = new List<Vector2>(n * 2); var T = new List<int>(idx.Length * 2);
        for (int k = 0; k < n; k++) { V.Add(new Vector3(p[k * 3], p[k * 3 + 1], -p[k * 3 + 2])); UV.Add(u != null && u.Length >= k * 2 + 2 ? new Vector2(u[k * 2], u[k * 2 + 1]) : Vector2.zero); }
        for (int k = 0; k + 2 < idx.Length; k += 3) { T.Add(idx[k]); T.Add(idx[k + 2]); T.Add(idx[k + 1]); }   // (mirrored: rewound)
        if (both)
        {   // the back faces: the same points again, wound the other way (their normals come out the other side)
            for (int k = 0; k < n; k++) { V.Add(V[k]); UV.Add(UV[k]); }
            for (int k = 0; k + 2 < idx.Length; k += 3) { T.Add(n + idx[k]); T.Add(n + idx[k + 1]); T.Add(n + idx[k + 2]); }
        }
        var me = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; me.SetVertices(V); me.SetUVs(0, UV); me.SetTriangles(T, 0); me.RecalculateNormals(); me.RecalculateBounds(); assets.Add(me);
        var go = new GameObject(name); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = me;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true;
    }
}
