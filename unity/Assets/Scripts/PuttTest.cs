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
}
