using UnityEngine;

/* The putting test (Dec 27 2026, Cam: putting that can run away from you). A switch in Test switches (Settings, with Show FPS on): Today,
   or putts on greens of their own at stimp 12, 13 or 14 (Sim/Land.cs PuttFeel, Sim/Putt.cs PaceAt). Chips and approaches never change.
   The daily round, and watching someone's round, always use today's putting. A Quick play round with even one test putt is marked, and stays out of
   the course records, personal bests and stats. */
public partial class HoleTest
{
    static int puttTest = -1;   // 0 today, else the stimp; read once, kept on the phone so a round can be left and picked up
    static bool PuttTestOn { get { if (puttTest < 0) puttTest = PlayerPrefs.GetInt("putt-test", 0); return puttTest > 0; } }
    void PuttTestSet(int stimp)
    {
        puttTest = stimp; PlayerPrefs.SetInt("putt-test", stimp); PlayerPrefs.Save();
        if (SH != null && st == S.Aim && !homeUp) { PrepareShot(false); }
    }
    // this hole's own putting green, or none; only ever changed before a stroke
    void PuttFeelSet()
    {
        if (SH == null || CO == null) return; bool on = PuttTestOn && !daily && !spec;
        if (!on) { SH.PF = null; return; }
        if (SH.PF == null || SH.PF.asked != puttTest) SH.PF = new GolfGo.Sim.PuttFeel(puttTest, SH, CO, TU.Num("STIMP"));
    }
    // the round is marked by its course and seed, so a saved round picked up later is still known
    string PuttKey => CourseId + "|" + roundSeed;
    bool RoundPuttTest => !practice && !daily && !spec && ("," + PlayerPrefs.GetString("putt-test-rounds", "") + ",").Contains("," + PuttKey + ",");
    void RoundPuttMark()
    {
        if (RoundPuttTest) return; var L = new System.Collections.Generic.List<string>(PlayerPrefs.GetString("putt-test-rounds", "").Split(',')); L.RemoveAll(s => s == "");
        L.Insert(0, PuttKey); if (L.Count > 150) L.RemoveRange(150, L.Count - 150); PlayerPrefs.SetString("putt-test-rounds", string.Join(",", L)); PlayerPrefs.Save();
    }
    // the build's look check: the same 20-ft putt set up with today's putting and at 13, and the ball part way and at rest at 13
    System.Collections.IEnumerator PuttShots(System.Func<string, float, System.Collections.IEnumerator> Snap)
    {
        int keep = PuttTestOn ? puttTest : 0; bool kp = practice; HideHome(); SetCourse("troy"); practice = true; daily = false; resuming = true; LoadHole(0); resuming = false; intro = false; mapView = false; hud.HidePaper(); hud.HideChoice();
        foreach (int s in new[] { 0, 13 })
        {
            puttTest = s; Vector2 p = new Vector2(D.pin[0], D.pin[1]); bool ok = false;
            for (int k = 0; k < 16 && !ok; k++) { var q = p + new Vector2(Mathf.Cos(k * Mathf.PI / 8), Mathf.Sin(k * Mathf.PI / 8)) * (20 / 3f); if (SH.Lie(q.x, q.y) == "green") { b = q; ok = true; } }
            if (!ok) { Debug.Log("GGSHOT putt: no spot"); break; }
            strokes = 2; st = S.Aim; PrepareShot(true); camPos = Vector3.zero; yield return Snap("putt_" + s + ".png", 2);
            double fl = PT.FlagPower(b.x, b.y, Lie0, puttMax) ?? .5; Debug.Log("GGSHOT putt " + s + ": meter " + (puttMax * 3).ToString("0") + " ft, flag " + fl.ToString("0.00") + (SH.PF != null ? ", plays " + SH.PF.stimp.ToString("0.0") : ""));
            if (s == 0) continue;
            mPower = Mathf.Min(1, (float)fl + .1f); var from = b; StrikeNow(0, 7); yield return new WaitForSecondsRealtime(4); yield return Snap("putt_13_roll.png", 0);
            for (float t = 0; t < 25 && st == S.Roll; t += Time.unscaledDeltaTime) yield return null;
            Debug.Log("GGSHOT putt 13, 10% too much: " + (Vector2.Distance(b, p) * 3).ToString("0.0") + " ft from the cup after " + (Vector2.Distance(from, p) * 3).ToString("0") + " ft"); yield return Snap("putt_13_rest.png", 1);
        }
        puttTest = keep; practice = kp;
    }
}
