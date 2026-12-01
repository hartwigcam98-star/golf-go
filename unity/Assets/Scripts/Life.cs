using System;
using System.Collections;
using UnityEngine;

/* The golfer between shots (arm-ik.js r3RoutineWanted / r3RoutineCam / r3React / r3ReactPick, save-file.js holed): the web game's
   recorded routines and reactions (Golfer.Clip, bake_life.js) with the broadcast cameras that go with them.
     before a shot   the first shot on a tee: he tees it up and walks in (on a par 3, about one time in three, the long routine with
                     rehearsal swings); a putt over 8 ft: he reads it, then sets up. A tap, aiming or looking skips it.
     after a shot    once the ball stops, the camera cuts back to him: he collects his tee, nods (stuck it close), struts (pured the drive
                     or stuck it inside 6 ft), shakes his head (bunker, fescue, dirt), sulks after a mishit, twirls the club after a
                     pure approach that finishes close, or slumps after a missed short putt. The next shot waits for it; a tap ends it.
     holing out      an ace or albatross: a freeze; an eagle: the robot or the samba; a chip-in birdie: break dance; a birdie putt: the
                     putt celebration; a chip-in or long putt: uprock; a birdie: a run; double bogey or worse: rejected or angry.
     at address      the slow breath and weight shift (r3bBreathe).                                                                      */
public partial class HoleTest
{
    bool reactWait;   // AfterReact is holding the next step (a tap anywhere ends it)
    Golfer.Clip lifeC; float lifeT; bool lifeRoutine, lifeSkip; string routineKey; float routineAim; Vector3 lifeE; bool lifeCut; Vector2 lifeH0; int lifeSeg = -1; Vector3 lifeCamH;
    int lastPerf; bool lastMiss, twirlOK; System.Random lifeR = new System.Random();
    bool Reacting => lifeC != null && !lifeRoutine;
    bool Routining => lifeC != null && lifeRoutine;
    bool LifeOK => GF != null && !spec && st != S.Replay;

    // r3RoutineWanted: which routine this shot gets (null: none)
    string RoutineWanted()
    {
        if (st != S.Aim || fc != null || mapView || intro || hud.ChoiceOpen || pendRes || spec || (rangeOn && rangeN > 0)) return null;
        if (strokes == 0 && Lie0 == "tee" && !C.putter)
        {
            if (D.par == 3) { if (p3For != hi) { p3For = hi; p3Yes = lifeR.NextDouble() < .35; } if (p3Yes) return "p3"; }
            return "tee";
        }
        if (C.putter && Lie0 == "green" && PinDist > 8f / 3) return lifeR.NextDouble() < .5 ? "preputt" : "preputt2";
        return null;
    }
    int p3For = -1; bool p3Yes;
    string RoutineKeyNow => hi + "|" + strokes + "|" + b.x.ToString("0.00") + "|" + b.y.ToString("0.00");
    void RoutineTick()
    {
        if (GF == null) return;
        if (Routining && (st != S.Aim || fc != null || mapView || Mathf.Abs(aim - routineAim) > 1e-4f || RoutineKeyNow != routineKey)) LifeEnd();
        if (!Routining && st == S.Aim && LifeOK && routineKey != RoutineKeyNow)
        {
            string want = RoutineWanted(); if (want == null) return;
            routineKey = RoutineKeyNow; var c = GF.Routine(want); if (c == null) return;
            lifeC = c; lifeRoutine = true; lifeT = 0; routineAim = aim; lifeSeg = -1;
        }
    }
    void LifeEnd() { if (lifeC != null && lifeRoutine) camPos = Vector3.zero; lifeC = null; lifeRoutine = false; lifeSeg = -1; lifeE = Vector3.zero; }
    // the golfer's pose while a routine or a reaction runs (true: posed here)
    bool LifePose(float dt)
    {
        if (lifeC == null || GF == null) return false;
        if (lifeRoutine)
        {
            lifeT += dt; if (lifeT >= lifeC.dur) { LifeEnd(); return false; }
            GF.Place(b.x, b.y, D.H(b.x, b.y), aim); GF.PlayClip(lifeC, lifeT, lifeC.dur - lifeT < .45f ? 1 - (lifeC.dur - lifeT) / .45f : 0); return true;
        }
        lifeT += dt; if (lifeT < 0) return false;   // (a reaction's delay: the finish is still held)
        if (lifeT > lifeC.dur + .6f) { GF.PlayClip(lifeC, lifeC.dur); return true; }   // (held on its last frame until the next shot)
        GF.PlayClip(lifeC, lifeT); return true;
    }
    // r3React: start one after `delay` s; how long it holds the screen (0: none)
    float React(string kind, float delay)
    {
        if (string.IsNullOrEmpty(kind) || !LifeOK || practice && false) return 0;
        var c = GF.React(kind, fPutt); if (c == null) return 0;
        lifeC = c; lifeRoutine = false; lifeT = -delay; lifeSkip = false; lifeE = Vector3.zero; lifeH0 = Vector2.zero;
        return delay + c.dur;
    }
    // r3ReactPick: after a shot comes to rest
    string ReactPick()
    {
        string L = Lie0, fl = fromLie; float ft = PinDist * 3; bool coin = lifeR.NextDouble() < .5;
        if (twirlOK && !fPutt && L == "green" && ft <= 10) return "twirl";
        if (fPutt) { float f0 = Vector2.Distance(prev, new Vector2(D.pin[0], D.pin[1])) * 3; return f0 < 12 && ft > 4 ? new[] { "slump", "thinkshake", "angry" }[lifeR.Next(3)] : null; }
        if ((L == "sand" && fl != "sand") || (L == "fescue" && fl != "fescue") || (L == "dirt" && fl != "dirt")) return coin ? "shake" : "thinkshake";
        if (lastMiss && fl != "green") return coin ? "badshot" : "thinkshake";
        if (L == "green" && fl != "green" && ft <= 6) return "strut";
        if (L == "green" && fl != "green" && ft <= 12) return "nod";
        if (fl == "tee" && lastPerf == 2 && L == "fairway") return "strut";
        return fl == "tee" ? "tee" : null;
    }
    // holed(): the bigger the moment, the bigger the dance
    string ReactHoled(int dpar, string how)
    {
        bool gim = how == "Gimme", chipIn = how == "Chip-in", longPutt = how != null && how.EndsWith("ft putt");
        float d0 = Vector2.Distance(prev, b) * 3;
        return strokes == 1 || dpar <= -3 ? "freeze" : dpar == -2 ? (lifeR.NextDouble() < .5 ? "robot" : "samba") : chipIn && dpar <= -1 ? "break90"
            : fromLie == "green" && dpar == -1 && !gim ? (d0 > 12 ? "puttwin" : "puttwin2") : (chipIn || longPutt) ? "uprock" : dpar == -1 ? "runman" : dpar >= 2 ? (lifeR.NextDouble() < .5 ? "rejected" : "angry") : null;
    }
    // wait at least `min` s and for the reaction (at most 3 s past it); a tap during it ends it and the wait (.25 s later)
    IEnumerator AfterReact(float min, Action then)
    {
        int h0 = hi, s0 = strokes; float t = 0, cap = min + 3; reactWait = true;
        while (t < min || (Reacting && lifeT < lifeC.dur - .05f && t < cap))
        {
            if (lifeSkip) { lifeSkip = false; yield return new WaitForSeconds(.2f); break; }
            t += Time.deltaTime; yield return null;
        }
        reactWait = false;
        if (hi == h0 && strokes == s0) then();
    }
    // a tap: a routine or a reaction ends (true: the tap was used)
    bool LifeTap()
    {
        if (Routining && st == S.Aim) { LifeEnd(); return true; }
        if ((Reacting || reactWait) && st == S.Holed)
        {   // (also once he's done, or before he starts: the wait before the next shot or the card goes)
            if (Reacting && lifeT < lifeC.dur) { GF?.BlendFrom(.25f); lifeT = lifeC.dur + 1; camPos = Vector3.zero; lifeE = Vector3.zero; }
            lifeSkip = true; return true;
        }
        return false;
    }

    // ---------- the cameras (r3RoutineCam, r3PickCam) ----------
    Vector3 PickCam(Vector2 T, float th, float dist, float ht, float[] yaws)
    {
        Vector3 best = Vector3.zero; float bs = float.MaxValue; var sun = gLook != null && gLook.sun ? -gLook.sun.transform.forward : new Vector3(.5f, .6f, .5f);
        var sh = new Vector2(sun.x, -sun.z).normalized;   // (game 2D: Unity z is -y)
        for (int i = 0; i < yaws.Length; i++)
        {
            float a = yaws[i]; var e = new Vector2(T.x + Mathf.Sin(a) * dist, T.y - Mathf.Cos(a) * dist); float sc = i * .6f;
            var v = (T - e).normalized; float back = Vector2.Dot(v, sh); if (back > 0) sc += back * 9;   // (looking into the sun: him in silhouette)
            try { if (SH.Lie(e.x, e.y) == "water") sc += 30; } catch { }
            if (sc < bs) { bs = sc; best = HoleData.U(e.x, e.y, Mathf.Max(D.H(e.x, e.y) + .6f, th + ht)); }
        }
        return best;
    }
    bool LifeCam(out Vector3 E, out Vector3 L, out float zoom)
    {
        E = L = Vector3.zero; zoom = 1;
        if (lifeC == null || GF == null || cardUp) return false;
        var hw = GF.HipWorld; var h = new Vector2(hw.x, -hw.z); float hy = hw.y;
        if (!lifeRoutine)
        {
            if (lifeT < 0 || st != S.Holed) return false;
            var r = lifeC; if (lifeE == Vector3.zero)
            {
                float a0 = shotAim; float[] d = r.cams ?? (r.face ? new[] { .45f, -.45f, .85f, -.85f, 0, 1.3f, -1.3f } : new[] { .6f, 1.1f, 1.6f, 2.2f, -.6f, -1.1f, -1.6f, 3.14f, 0 });
                var y = new float[d.Length]; for (int i = 0; i < d.Length; i++) y[i] = a0 + d[i];
                lifeE = PickCam(h, hy, r.dist > 0 ? r.dist : 4, .45f, y); lifeH0 = h; camPos = Vector3.zero;
            }
            var dE = r.travel ? h - lifeH0 : Vector2.zero; E = lifeE + new Vector3(dE.x, 0, -dE.y); L = new Vector3(hw.x, hy + r.ly, hw.z); zoom = 1.35f; if (r.travel) camPos = E; return true;
        }
        // a routine: the segment's camera
        int sg = 0; if (lifeC.segAt != null) for (int i = 0; i < lifeC.segAt.Length; i++) if (lifeT >= lifeC.segAt[i]) sg = i;
        if (sg != lifeSeg) { lifeSeg = sg; camPos = Vector3.zero; lifeCamH = hw; lifeE = Vector3.zero; }
        string cam = lifeC.segCam != null && sg < lifeC.segCam.Length ? lifeC.segCam[sg] : null;
        var u = Dir(aim); var f = new Vector2(-u.y, u.x); float gb = D.H(b.x, b.y);
        Vector3 P(Vector2 p, float ht) => HoleData.U(p.x, p.y, ht);
        if (cam == "tee")
        {
            if (lifeE == Vector3.zero) { float a0 = Mathf.Atan2(u.x + f.x * .6f, -(u.y + f.y * .6f)); var y = new[] { 0, .5f, -.5f, 1, -1, 1.5f, 2.5f }; for (int i = 0; i < y.Length; i++) y[i] += a0; lifeE = PickCam(b, gb, 4.2f, 1.05f, y); }
            E = lifeE; L = P((b + h) / 2, gb + .55f); zoom = 1.15f;
        }
        else if (cam == "dtl") { E = P(b - u * 6.2f - f * .5f, gb + 1.6f); L = P(h + u * 1.5f, gb + .85f); zoom = 1.25f; }
        else if (cam == "reh" || cam == "face")
        {
            var H = new Vector2(lifeCamH.x, -lifeCamH.z);   // (a still camera while he swings)
            if (cam == "reh") { E = P(H - u * 5.4f + f * .9f, gb + 1.45f); L = P(H + u * 1.2f, gb + .8f); zoom = 1.15f; }
            else { E = P(H + f * 3.6f + u * .6f, gb + 1.05f); L = P(H, gb + .75f); zoom = 1.2f; }
        }
        else if (cam == "read") { E = P(h - u * 2.6f + f * .7f, gb + 1.25f); L = P(h + u * 3.5f, gb + .35f); zoom = 1.1f; }
        else return false;
        E.y = Mathf.Max(E.y, D.H(E.x, -E.z) + .5f); return true;
    }
}
