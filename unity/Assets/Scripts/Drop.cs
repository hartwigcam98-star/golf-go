using System.Collections.Generic;
using UnityEngine;

/* Picking the drop spot after water (save-file.js dropStart / dropPick / dropCam / dropDraw, Oct 28 2026, Cam's call): with
   Lateral drop or Back on the line the golfer places the ball on the course. The camera looks down on the area from behind it,
   pin straight ahead. Lateral: anywhere within two club-lengths (REL_R) of where it crossed, out of the water and no nearer the
   hole (the circle, its half nearer the hole shaded). Back on the line: as far back along the pin-to-crossing line as you like,
   wherever it's dry and in bounds (the dashed line). Drag the ball; Drop here / Other options at the bottom. */
public partial class HoleTest
{
    const float REL_R = 2.5f;
    class DropS { public GolfGo.Sim.Round.Relief q; public float x, y, cx, cy; public string L; public Vector2 u; public List<float> ts; }
    DropS drop; GameObject dropGo; Mesh dropMesh; bool dropDrag;

    void DropStart(GolfGo.Sim.Round.Relief q)
    {
        var D0 = new DropS { q = q, x = (float)q.x, y = (float)q.y, L = q.L };
        if (q.k == "line")
        {   // lineSpots: every half yard back along the line that's dry, with dry ground either side
            float ux = (float)(q.C[0] - D.pin[0]), uy = (float)(q.C[1] - D.pin[1]), l = Mathf.Sqrt(ux * ux + uy * uy); if (l == 0) l = 1; ux /= l; uy /= l; D0.u = new Vector2(ux, uy); D0.ts = new List<float>();
            for (float t = .5f; t <= 320; t += .5f)
            {
                float x = (float)q.C[0] + ux * t, y = (float)q.C[1] + uy * t; var L = D.Lie(x, y); if (L == "ob") break;
                if (L != "water" && D.Lie(x + ux * .4f, y + uy * .4f) != "water" && D.Lie(x - ux * .4f, y - uy * .4f) != "water") D0.ts.Add(t);
            }
            if (D0.ts.Count == 0) D0.ts.Add(Vector2.Distance(new Vector2(D0.x, D0.y), new Vector2((float)q.C[0], (float)q.C[1])));
        }
        drop = D0; DropSet(D0.x, D0.y); DropFrame(); camPos = Vector3.zero;
        hud.ShowDropBar(q.k == "lat" ? "Drag the ball anywhere in the circle (not the shaded half, nearer the hole)" : "Drag the ball back along the line, as far as you like",
            () => { SFX?.Tick(); DropEnd(); AskRelief(); },
            () =>
            {
                SFX?.Tick(); var d = drop; if (d == null) return; DropEnd(); float dd = Vector2.Distance(new Vector2(d.x, d.y), new Vector2(D.pin[0], D.pin[1]));
                b = new Vector2(d.x, d.y); bY = D.H(b.x, b.y); hud.Toast("DROP", d.q.name + " · " + Mathf.RoundToInt(dd) + " yds", Hud.Mint); PrepareShot(true);
            });
        DropInfo();
    }
    void DropEnd() { drop = null; dropDrag = false; hud.HideDropBar(); if (dropGo) dropGo.SetActive(false); camPos = Vector3.zero; }
    void DropSet(float x, float y) { drop.x = x; drop.y = y; drop.L = D.Lie(x, y); b = new Vector2(x, y); bY = D.H(x, y); DropInfo(); }
    void DropInfo() { if (drop != null) hud.SetDropInfo(Mathf.RoundToInt(Vector2.Distance(new Vector2(drop.x, drop.y), new Vector2(D.pin[0], D.pin[1]))) + " yds to the pin · " + LieNm(drop.L)); }
    void DropFrame() { bool lat = drop.q.k == "lat"; drop.cx = lat ? (float)drop.q.C[0] : drop.x; drop.cy = lat ? (float)drop.q.C[1] : drop.y; }
    bool RelValidLat(float x, float y)
    {
        var C = drop.q.C; var L = D.Lie(x, y); float pd = Vector2.Distance(new Vector2(x, y), new Vector2(D.pin[0], D.pin[1])), cd = Vector2.Distance(new Vector2((float)C[0], (float)C[1]), new Vector2(D.pin[0], D.pin[1]));
        return Vector2.Distance(new Vector2(x, y), new Vector2((float)C[0], (float)C[1])) <= REL_R + 1e-4f && L != "water" && L != "ob" && pd >= cd - .01f;
    }
    // dropCam: behind the area, pin straight ahead; close above the circle, higher and further back for the line
    void DropCam(out Vector3 E, out Vector3 L)
    {
        float ux = D.pin[0] - drop.cx, uy = D.pin[1] - drop.cy, l = Mathf.Sqrt(ux * ux + uy * uy); if (l == 0) l = 1; ux /= l; uy /= l;
        float g = D.H(drop.cx, drop.cy); bool lat = drop.q.k == "lat"; float back = lat ? 4.2f : 16, up = lat ? 6.8f : 15, fw = lat ? .8f : 5;
        E = HoleData.U(drop.cx - ux * back, drop.cy - uy * back, g + up); L = HoleData.U(drop.cx + ux * fw, drop.cy + uy * fw, g);
    }
    // dropPick: the allowed spot nearest the finger on screen
    void DropPick(Vector2 px)
    {
        float bd = float.MaxValue, bx = 0, by = 0; bool any = false;
        void Try(float x, float y) { var s = cam.WorldToScreenPoint(HoleData.U(x, y, D.H(x, y) + .05f)); if (s.z < .1f) return; float d = (new Vector2(s.x, s.y) - px).sqrMagnitude; if (d < bd) { bd = d; bx = x; by = y; any = true; } }
        var C = drop.q.C;
        if (drop.q.k == "lat") { for (float a = -REL_R; a <= REL_R; a += .1f) for (float c = -REL_R; c <= REL_R; c += .1f) { float x = (float)C[0] + a, y = (float)C[1] + c; if (RelValidLat(x, y)) Try(x, y); } }
        else foreach (var t in drop.ts) Try((float)C[0] + drop.u.x * t, (float)C[1] + drop.u.y * t);
        if (any) DropSet(bx, by);
    }
    // the finger on the picture while dropping (the controls are hidden; the bar takes its own taps)
    void DropInput()
    {
        bool down, held; Vector2 p;
        if (Input.touchCount > 0) { var t = Input.GetTouch(0); p = t.position; down = t.phase == TouchPhase.Began; held = t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled; }
        else { p = Input.mousePosition; down = Input.GetMouseButtonDown(0); held = Input.GetMouseButton(0); }
        bool overUi = UnityEngine.EventSystems.EventSystem.current != null && (Input.touchCount > 0 ? UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId) : UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject());
        if (down && !overUi) dropDrag = true;
        if (dropDrag && held) DropPick(p);
        if (dropDrag && !held) { dropDrag = false; DropFrame(); }
    }
    // dropDraw: the area on the ground: lateral, the circle with the half nearer the hole shaded; the line, dashed; the crossing
    // marked with a red X; a sun ring round the ball
    void DropDraw()
    {
        if (drop == null) { if (dropGo && dropGo.activeSelf) dropGo.SetActive(false); return; }
        if (dropGo == null)
        {
            dropGo = new GameObject("DropArea"); dropMesh = new Mesh { name = "drop" }; dropMesh.MarkDynamic();
            dropGo.AddComponent<MeshFilter>().sharedMesh = dropMesh; var mr = dropGo.AddComponent<MeshRenderer>(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            var mat = new Material(Shader.Find("Sprites/Default")); mat.renderQueue = 3100; mr.sharedMaterial = mat;
        }
        dropGo.SetActive(true);
        var V = new List<Vector3>(); var Cl = new List<Color>(); var T = new List<int>();
        Vector3 P(float x, float y) => HoleData.U(x, y, D.H(x, y) + .06f);
        void Quad(Vector3 a, Vector3 b2, Vector3 c, Vector3 d, Color col) { int i = V.Count; V.Add(a); V.Add(b2); V.Add(c); V.Add(d); for (int k = 0; k < 4; k++) Cl.Add(col); T.Add(i); T.Add(i + 1); T.Add(i + 2); T.Add(i); T.Add(i + 2); T.Add(i + 3); }
        void Seg(Vector2 a, Vector2 c, float w, Color col)
        {
            var d = c - a; if (d.sqrMagnitude < 1e-6f) return; var n = new Vector2(-d.y, d.x).normalized * w / 2;
            Quad(P(a.x + n.x, a.y + n.y), P(c.x + n.x, c.y + n.y), P(c.x - n.x, c.y - n.y), P(a.x - n.x, a.y - n.y), col);
        }
        var C = new Vector2((float)drop.q.C[0], (float)drop.q.C[1]); var pin = new Vector2(D.pin[0], D.pin[1]); var u = (pin - C).normalized; if (u == Vector2.zero) u = Vector2.up;
        var cream = new Color(1, 246 / 255f, 220 / 255f, 1); bool lat = drop.q.k == "lat"; float lw = lat ? .09f : .32f;
        if (lat)
        {
            int N = 72; float pa = Mathf.Atan2(u.y, u.x);
            for (int k = 0; k < N; k++)
            {   // the fill: faint cream away from the hole, dark on the half toward it
                float a0 = k * 2 * Mathf.PI / N, a1 = (k + 1) * 2 * Mathf.PI / N; float mid = Mathf.DeltaAngle((a0 + a1) / 2 * Mathf.Rad2Deg, pa * Mathf.Rad2Deg);
                var col = Mathf.Abs(mid) < 90 ? new Color(15 / 255f, 34 / 255f, 51 / 255f, .38f) : new Color(1, 246 / 255f, 220 / 255f, .16f);
                var q0 = C + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * REL_R; var q1 = C + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * REL_R;
                int i = V.Count; V.Add(P(C.x, C.y)); V.Add(P(q0.x, q0.y)); V.Add(P(q1.x, q1.y)); Cl.Add(col); Cl.Add(col); Cl.Add(col); T.Add(i); T.Add(i + 1); T.Add(i + 2); T.Add(i); T.Add(i + 2); T.Add(i + 1);
                Seg(q0, q1, lw, cream);
            }
        }
        else
        {   // dashed: 10 on, 8 off, in yards a little longer at this distance
            float tEnd = Mathf.Min(drop.ts[drop.ts.Count - 1], Vector2.Distance(new Vector2(drop.x, drop.y), C) + 40);
            for (float t = 0; t < tEnd; t += 2.2f) Seg(C - u * t, C - u * Mathf.Min(t + 1.2f, tEnd), lw, cream);
        }
        float xr = lat ? .35f : 1.3f, xw = lat ? .12f : .38f; var red = new Color(1, 106 / 255f, 72 / 255f, 1);
        Seg(C + new Vector2(-xr, -xr), C + new Vector2(xr, xr), xw, red); Seg(C + new Vector2(xr, -xr), C + new Vector2(-xr, xr), xw, red);
        { var m = new Vector2(drop.x, drop.y); float r = lat ? .32f : 1.1f; var sun = new Color(1, 201 / 255f, 60 / 255f, 1);
          for (int k = 0; k < 36; k++) { float a0 = k * Mathf.PI / 18, a1 = (k + 1) * Mathf.PI / 18; Seg(m + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, m + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, lw, sun); } }
        dropMesh.Clear(); dropMesh.SetVertices(V); dropMesh.SetColors(Cl); dropMesh.SetTriangles(T, 0); dropMesh.RecalculateBounds();
    }
}
