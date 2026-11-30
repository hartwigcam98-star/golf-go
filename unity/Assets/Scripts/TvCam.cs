using UnityEngine;

/* The TV camera (post-chain.js r3TvPlan / r3TvCam, saved-shots.js replayCamTV; the 📺 TV view button, input.js #flyCamBtn).
   Off (the default, as on the web): the camera trails the ball all the way. On: it stays down the line behind the golfer while
   the ball climbs away, then cuts to a camera placed near where the ball comes down (greenside for approaches, off to the side
   on the fairway), picked to keep water, out of bounds and trees out of the shot. Only for flights of more than 95 yards; putts
   and short shots keep the trailing camera. Replays use the TV view too when it's on. The choice is remembered. */
public partial class HoleTest
{
    static bool FlyTv { get => PlayerPrefs.GetString("flycam", "trail") == "tv"; set { PlayerPrefs.SetString("flycam", value ? "tv" : "trail"); PlayerPrefs.Save(); } }
    GolfGo.Sim.Flight tvF; bool tvHas, tvCut; Vector3 tvE;

    // r3TvPlan: where this flight comes down, and the best camera spot near it
    bool TvPlan(GolfGo.Sim.Flight f, out Vector3 E)
    {
        E = default; double u = .5; var p = f.Pos(u);
        for (; u < 2.4; u += .01) { p = f.Pos(u); if (p.Y <= D.H((float)p.x, (float)p.y) + .03) break; }
        float lx = (float)p.x, lz = (float)p.y, carry = Mathf.Sqrt((lx - (float)f.sx) * (lx - (float)f.sx) + (lz - (float)f.sy) * (lz - (float)f.sy));
        if (carry <= 95) return false;
        var (tdx, tdy) = f.Travel(System.Math.Min(u, 1)); float dx = (float)tdx, dy = (float)tdy, sx = -dy, sy = dx;
        bool nearPin = Mathf.Sqrt((lx - D.pin[0]) * (lx - D.pin[0]) + (lz - D.pin[1]) * (lz - D.pin[1])) < 45;
        var cands = nearPin
            ? new[] { new Vector3(dx * 30 + sx * 9, dy * 30 + sy * 9, 4.2f), new Vector3(dx * 30 - sx * 9, dy * 30 - sy * 9, 4.2f), new Vector3(sx * 26 + dx * 12, sy * 26 + dy * 12, 6) }
            : new[] { new Vector3(sx * 30 + dx * 16, sy * 30 + dy * 16, 6.5f), new Vector3(-sx * 30 + dx * 16, -sy * 30 + dy * 16, 6.5f), new Vector3(dx * 42, dy * 42, 7) };
        float best = float.MaxValue;
        foreach (var c in cands)
        {
            float ex = lx + c.x, ez = lz + c.y, sc = 0; var lie = D.Lie(ex, ez); if (lie == "water") sc += 40; if (lie == "ob") sc += 8;
            float vx = lx - ex, vz = lz - ez, vl2 = Mathf.Max(vx * vx + vz * vz, 1e-4f);
            foreach (var t in SH.trees)
            {
                float tx = (float)t.x - ex, tz = (float)t.y - ez, r = (float)t.r; if (Mathf.Sqrt(tx * tx + tz * tz) < r + 3) sc += 30;
                // trees between the camera and the landing spot block the view
                float k = Mathf.Clamp01((tx * vx + tz * vz) / vl2), px = ex + vx * k - (float)t.x, pz = ez + vz * k - (float)t.y;
                if (k > .05f && k < .95f && Mathf.Sqrt(px * px + pz * pz) < r * .9f) sc += 12;
            }
            if (sc < best) { best = sc; E = HoleData.U(ex, ez, Mathf.Max(D.H(ex, ez), D.H(lx, lz)) + c.z); }
        }
        return true;
    }
    // r3TvCam: the down-the-line view, then the cut to the landing camera
    bool TvCam(out Vector3 E, out Vector3 L, out float zoom)
    {
        E = L = default; zoom = 1;
        if (!FlyTv || rangeOn || st == S.Replay || mapView || fromLie == "green") return false;
        if (st == S.Flight && SB.f != null && SB.f != tvF) { tvF = SB.f; tvCut = false; tvHas = TvPlan(tvF, out tvE); }
        if (!(st == S.Flight || st == S.Roll) || !tvHas || tvF == null) return false;
        float gb = D.H(b.x, b.y);
        if (!tvCut && SB.f == tvF && SB.U <= .34)
        {
            if (swingClock < launchAt + .25f) return false;   // (still swinging: the address camera)
            var ga = prev; var a = shotRot; float g0 = D.H(ga.x, ga.y); var e = ga - a * 11;
            E = HoleData.U(e.x, e.y, g0 + 3.2f); L = HoleData.U(b.x, bY * .8f + g0 * .2f, b.y); zoom = 1 + (float)SB.U * .9f; return true;
        }
        if (!tvCut) { if (!(SB.f == tvF && SB.U > .34)) return false; tvCut = true; camPos = Vector3.zero; }   // (a cut, not a pan)
        E = tvE; L = HoleData.U(b.x, st == S.Flight ? bY : gb, b.y);
        zoom = Mathf.Clamp(Mathf.Sqrt((b.x - tvE.x) * (b.x - tvE.x) + (b.y + tvE.z) * (b.y + tvE.z)) / 32, 1, 1.9f); return true;
    }
    // replayCamTV: behind the golfer as it leaves, then off to the side of where it stops, watching it arrive
    void ReplayCamTv(out Vector3 E, out Vector3 L)
    {
        var rp = ReplayPoint(Mathf.Max(0, rpT)); var d = Dir(rpAim); var ga = rp0; float g0 = D.H(ga.x, ga.y); var s1 = last.rec[last.rec.Count - 1];
        if (last.putt) { var e = new Vector2(rp.y, rp.z) - d * 3.6f; E = HoleData.U(e.x, e.y, D.H(rp.y, rp.z) + 1.5f); L = HoleData.U(rp.y, rp.z, rp.w); return; }
        if (rpT < Mathf.Min(1.2f, rpDur * .35f)) { var e = ga - d * 7; E = HoleData.U(e.x, e.y, g0 + 2.4f); L = HoleData.U(rp.y, rp.z, rp.w); return; }
        float sx = -d.y, sy = d.x, ex = s1.y + sx * 16 - d.x * 7, ez = s1.z + sy * 16 - d.y * 7;
        E = HoleData.U(ex, ez, D.H(ex, ez) + 5); L = HoleData.U(rp.y, rp.z, rp.w);
    }
    // the button's place in the HUD: during a flight off the green, and in replays of anything but a putt (hud.js)
    void FlyCamHud()
    {
        if (rangeOn) { hud.SetFlyCam(st == S.Flight || st == S.Roll, true, rangeFollow ? "Golfer view" : "Trail view"); return; }   // (the range: trail the ball, or stay at the golfer)
        bool on = st == S.Replay ? !last.putt && !spec : (st == S.Flight || st == S.Roll) && fromLie != "green" && !spec;
        hud.SetFlyCam(on, FlyTv);
    }
}
