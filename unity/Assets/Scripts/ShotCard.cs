using UnityEngine;

/* Shot feedback (Dec 4 2026, Cam: "shows the power percentage for each shot … any other information that impacts the result"):
   what the meter read when you swung, and what changed the ball's flight. It goes up when the ball stops, in place of the old
   carry/total pill, and stays until the next swing (tap it to put it away). Settings: Shot feedback On/Off (off: the old pill).
   The wind's and the timing's share are measured, not guessed: the same strike (the same random draw) is worked out again with
   no wind, and with a dead-centre tap, and the differences are shown. */
public partial class HoleTest
{
    class ShotFb
    {
        public bool putt; public string club, stype, lie; public float power, e = float.NaN, ms, winMs; public int perfect; public bool miss, pshot;
        public float lieMul = 1, windCarry, windSide, tapCarry, tapSide, elevFt; public string strike, misKind; public float fat;
        public Vector2 start; public float aimA, carry, apex; public bool bunkerFace;
    }
    ShotFb fbNow;
    static bool ShotFbOn => PlayerPrefs.GetInt("shotfb", 1) == 1;

    // at the strike: the swing's numbers, and the wind's and the tap's share of the result
    void FbStrike(float? e, GolfGo.Sim.ShotIn si, int hseed, bool putt)
    {
        try
        {
            var f = new ShotFb { putt = putt, club = putt ? "Putter" : ClubShort(C), stype = putt ? "putt" : stype, lie = Lie0, power = mPower, pshot = pshot && !putt, start = b, aimA = aim };
            if (e.HasValue) { f.e = e.Value; f.ms = e.Value / SpeedA * 1000; f.winMs = Win / SpeedA * 1000; }
            if (!putt && FL != null)
            {
                f.perfect = FL.perfect; f.miss = FL.miss; f.misKind = FL.misKind; f.fat = (float)FL.fat; f.carry = (float)FL.carry; f.apex = (float)FL.apex;
                f.lieMul = (float)SK.LieMul(C, Lie0, f.stype, strokes <= 1);
                f.strike = imp.sqrMagnitude > .01f ? ImpName(false) : null;
                if (windMph > .5)
                {
                    var s2 = si.MemberwiseCloneShot(); s2.windMph = 0; var F2 = SK.Hit(s2, hseed);
                    f.windCarry = (float)(FL.carry - F2.carry); f.windSide = (float)(FL.lat - F2.lat);
                }
                if (e.HasValue && !FL.miss && FL.perfect < 2)
                {
                    var s3 = si.MemberwiseCloneShot(); s3.e = 0; var F3 = SK.Hit(s3, hseed);
                    f.tapCarry = (float)(FL.carry - F3.carry); f.tapSide = (float)(FL.lat - F3.lat);
                }
                var L = FL.Pos(1); f.elevFt = (float)((D.H((float)L.x, (float)L.y) - D.H(b.x, b.y)) * 3);
            }
            fbNow = f;
        }
        catch (System.Exception x) { Debug.LogWarning("shot card: " + x.Message); fbNow = null; }
    }

    // when the ball stops: the card (or the old pill)
    bool FbShow(int carryOverride = -1)
    {
        var f = fbNow; fbNow = null; if (f == null || !ShotFbOn) return false;
        string Y(string v) => "<color=#ffc93c>" + v + "</color>";
        string M(string v) => "<color=#9fb3c2>" + v + "</color>";
        // line 1: the club, the power the meter read, the timing
        string tm = float.IsNaN(f.e) ? "<color=#ff7a6b>no tap</color>" : f.miss ? "<color=#ff7a6b>missed</color>" : f.perfect == 2 ? "<color=#7cc8ff>perfect</color>"
            : Mathf.Abs(f.ms) < 1 ? "dead on" : Mathf.RoundToInt(Mathf.Abs(f.ms)) + " ms " + (f.ms > 0 ? "early" : "late");
        string t1 = "<b>" + f.club + "</b>" + (f.putt ? "" : " " + M(Cap1(f.stype))) + "  ·  Power " + Y(Mathf.RoundToInt(f.power * 100) + "%") + (f.pshot ? " " + Y("power shot") : "")
            + "  ·  Timing " + Y(tm) + (!float.IsNaN(f.e) && !f.miss ? M(" (±" + Mathf.RoundToInt(f.winMs) + ")") : "");
        // line 2: where it went
        var dir = Dir(f.aimA); Vector2 right = new Vector2(-dir.y, dir.x), d = b - f.start;
        float tot = d.magnitude, off = Vector2.Dot(d, right); string t2;
        if (f.putt) t2 = "Rolled " + Y(Mathf.RoundToInt(tot * 3) + " ft") + (inCup ? "  ·  " + Y("holed") : "  ·  " + Mathf.RoundToInt(PinDist * 3) + " ft left");
        else
        {
            int cy = carryOverride >= 0 ? carryOverride : Mathf.RoundToInt(f.carry);
            t2 = "Carry " + Y(cy.ToString()) + "  ·  Total " + Y(Mathf.RoundToInt(tot).ToString()) + "  ·  Peak " + Y(Mathf.RoundToInt(f.apex * 3) + " ft")
                + (Mathf.Abs(off) >= 1 ? "  ·  " + Y(Mathf.RoundToInt(Mathf.Abs(off)) + (off > 0 ? " R" : " L")) : "  ·  " + Y("online"));
        }
        // line 3: what changed it
        var why = new System.Collections.Generic.List<string>();
        if (!f.putt)
        {
            if (Mathf.Abs(f.lieMul - 1) > .015f) why.Add(LieNm(f.lie, true) + " " + Y((f.lieMul > 1 ? "+" : "−") + Mathf.RoundToInt(Mathf.Abs(f.lieMul - 1) * 100) + "%"));
            if (Mathf.Abs(f.windCarry) >= 1 || Mathf.Abs(f.windSide) >= 1)
                why.Add("Wind " + Y((f.windCarry >= 0 ? "+" : "−") + Mathf.RoundToInt(Mathf.Abs(f.windCarry)) + "y") + (Mathf.Abs(f.windSide) >= 1 ? " " + Y(Mathf.RoundToInt(Mathf.Abs(f.windSide)) + (f.windSide > 0 ? " R" : " L")) : ""));
            if (Mathf.Abs(f.tapSide) >= 1 || Mathf.Abs(f.tapCarry) >= 2)
                why.Add("Timing " + (Mathf.Abs(f.tapCarry) >= 2 ? Y((f.tapCarry >= 0 ? "+" : "−") + Mathf.RoundToInt(Mathf.Abs(f.tapCarry)) + "y") + " " : "") + (Mathf.Abs(f.tapSide) >= 1 ? Y(Mathf.RoundToInt(Mathf.Abs(f.tapSide)) + (f.tapSide > 0 ? " R" : " L")) : ""));
            if (Mathf.Abs(f.elevFt) >= 6) why.Add((f.elevFt > 0 ? "Uphill " : "Downhill ") + Y(Mathf.RoundToInt(Mathf.Abs(f.elevFt)) + " ft"));
            if (f.strike != null) why.Add("Strike " + Y(f.strike));
            if (f.misKind != null) why.Add(Y(f.misKind == "chunk" ? "Fat" : "Thin"));
            if (f.fat > 0) why.Add(Y("Heavy"));
        }
        hud.ShotCard(t1, t2, why.Count > 0 ? string.Join("   ", why) : null);
        return true;
    }
}
