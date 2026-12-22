using System.Collections.Generic;
using UnityEngine;

/* The stakes round the hole (Dec 22 2026, Cam; stakePosts in built-things.js): red and yellow posts along every pond's edge (the
   colour by how the hole plays it: Sim/Core.cs StakeAt) and white posts on the out-of-bounds line (the edge of the hole's grid).
   Placed by Course.StakePosts from the lie grid, so nothing new is exported; drawn with the built mesh's material (Mats/Built,
   colours in linear light) as one mesh. Painted square posts, a little oversized so they read from the tee. */
public static class Stakes
{
    public static GameObject Build(GolfGo.Sim.Course co, HoleData D, Transform parent, List<Object> assets)
    {
        var mat = Resources.Load<Material>("Mats/Built"); if (co == null || D == null || mat == null || mat.shader == null || !mat.shader.isSupported) return null;
        var posts = co.StakePosts(); if (posts.Count == 0) return null;
        Color32 Lin(float r, float g, float b) => new Color32((byte)(r * r * 255), (byte)(g * g * 255), (byte)(b * b * 255), 255);
        Color32 red = Lin(.84f, .17f, .14f), yel = Lin(.96f, .78f, .14f), wht = Lin(.95f, .95f, .93f);
        var V = new List<Vector3>(); var N = new List<Vector3>(); var C = new List<Color32>(); var T = new List<int>();
        const float hw = .06f, ht = 1.0f;
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color32 col)
        { int i = V.Count; V.Add(a); V.Add(b); V.Add(c); V.Add(d); for (int k = 0; k < 4; k++) { N.Add(n); C.Add(col); } T.Add(i); T.Add(i + 1); T.Add(i + 2); T.Add(i); T.Add(i + 2); T.Add(i + 3); }
        foreach (var p in posts)
        {
            float x = (float)p.x, y = (float)p.y, g = D.H(x, y) - .1f; var c = HoleData.U(x, y, g); var col = p.col == "yellow" ? yel : p.col == "white" ? wht : red;
            Vector3 X = new Vector3(hw, 0, 0), Z = new Vector3(0, 0, hw), Up = new Vector3(0, ht + .1f, 0);
            Vector3 b0 = c - X - Z, b1 = c + X - Z, b2 = c + X + Z, b3 = c - X + Z;
            Face(b0, b0 + Up, b1 + Up, b1, Vector3.back, col); Face(b1, b1 + Up, b2 + Up, b2, Vector3.right, col);
            Face(b2, b2 + Up, b3 + Up, b3, Vector3.forward, col); Face(b3, b3 + Up, b0 + Up, b0, Vector3.left, col);
            Face(b0 + Up, b3 + Up, b2 + Up, b1 + Up, Vector3.up, col);
        }
        var me = new Mesh { name = "Stakes", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        me.SetVertices(V); me.SetNormals(N); me.SetColors(C); me.SetTriangles(T, 0); me.RecalculateBounds(); assets.Add(me);
        var go = new GameObject("Stakes"); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = me; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true;
        return go;
    }
}
