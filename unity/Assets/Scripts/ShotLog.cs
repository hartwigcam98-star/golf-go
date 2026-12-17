using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/* Shot replays for other players (save-file.js shotPack / dailyRecShot / roundRecShot): every shot of a daily round or a Quick play
   round is kept in the web's own format, and posted with the score, so the round can be watched from the leaderboard or the course
   records (on the web today; in the app when it can watch rounds).
     a shot   {h hole, c club index, k "putt" or the shot type, b backswing, l the strike's moment, a aim, gx gy where the golfer stood,
               o holed, f flame (2 red), p the ball's path}: the path at 10 points a second, as whole-number steps from the point
               before (time in 1/100 s; x, y and height in 1/10 yd)
     kept     in a file per kind (shots-daily.json, shots-round.json), under a key (the day; the course and the round's seed):
               a shot for another key starts the list again
     posted   daily_scores.shots {v:1, ch golfer, s:[…]}; course_scores.shots also has pin (the round's seed) and wx (the weather) */
public partial class HoleTest
{
    [Serializable] class ShotFile { public string key; public List<string> s = new List<string>(); }
    static string ShotPath(string kind) => Path.Combine(Application.persistentDataPath, "shots-" + kind + ".json");
    static ShotFile ShotLoad(string kind) { try { var p = ShotPath(kind); if (File.Exists(p)) return JsonUtility.FromJson<ShotFile>(File.ReadAllText(p)) ?? new ShotFile(); } catch { } return new ShotFile(); }
    static void ShotStore(string kind, ShotFile f) { try { File.WriteAllText(ShotPath(kind), JsonUtility.ToJson(f)); } catch (Exception e) { Debug.Log("[shots] " + e.Message); } }
    static void ShotMove(string from, string to) { try { if (File.Exists(ShotPath(from))) File.Copy(ShotPath(from), ShotPath(to), true); } catch { } }
    string ShotKey => daily ? "d:" + dailyDayCur : "r:" + CourseId + "|" + roundSeed;
    static long JsR(double v) => (long)Math.Floor(v + .5);
    static string N(double v, string f) => v.ToString(f, CultureInfo.InvariantCulture);
    // shotPack: the shot just finished (EndRec's last)
    string ShotPack()
    {
        var R = last?.rec; if (R == null || R.Count < 2) return null;
        var sb = new StringBuilder(); double lt = -1; long o0 = 0, o1 = 0, o2 = 0, o3 = 0; bool first = true;
        for (int i = 0; i < R.Count; i++)
        {
            var r = R[i]; if (i > 0 && i < R.Count - 1 && r.x - lt < .1) continue; lt = r.x;   // (x: the time; y, z: the ball; w: its height)
            long q0 = JsR(r.x * 100), q1 = JsR(r.y * 10), q2 = JsR(r.z * 10), q3 = JsR(r.w * 10);
            if (!first) sb.Append(','); first = false; sb.Append(q0 - o0).Append(',').Append(q1 - o1).Append(',').Append(q2 - o2).Append(',').Append(q3 - o3);
            o0 = q0; o1 = q1; o2 = q2; o3 = q3;
        }
        bool putt = last.putt; bool red = FX != null && FX.flame == "red" && !putt;
        return "{\"h\":" + hi + ",\"c\":" + ci + ",\"ci\":" + Online.Q(C.id) + ",\"k\":" + Online.Q(putt ? "putt" : last.stype) + ",\"b\":" + N(last.back <= 0 ? 1 : last.back, "0.##") + ",\"l\":" + N(last.launchAt, "0.###") + ",\"a\":" + N(last.aim, "0.####")
            + ",\"gx\":" + N(last.at.x, "0.#") + ",\"gy\":" + N(last.at.y, "0.#") + ",\"o\":" + (last.holed ? 1 : 0) + ",\"f\":" + (red ? 2 : 0)
            + (last.meter != null ? ",\"m\":[" + string.Join(",", System.Array.ConvertAll(last.meter, v => N(v, "0.####"))) + "]" : "") + ",\"p\":[" + sb + "]}";   // (m: the meter, for the app's replays; the web ignores it)
    }
    void ShotKeep()
    {
        if (practice || spec || rangeOn) return; var s = ShotPack(); if (s == null) return;
        string kind = daily ? "daily" : "round", key = ShotKey; var f = ShotLoad(kind);
        if (f.key != key) { f = new ShotFile { key = key }; }
        f.s.Add(s); ShotStore(kind, f);
    }
    // the shots to post with a score (null: none kept for it)
    static string ShotsBody(string kind, string key, string golfer, int pin = 0, int wx = -1, int pv = 0)
    {
        var f = ShotLoad(kind); if (f.key != key || f.s == null || f.s.Count == 0) return null;
        return "{\"v\":1,\"ch\":" + Online.Q(golfer) + (pin != 0 ? ",\"pin\":" + pin : "") + (pv > 0 ? ",\"pv\":" + pv : "") + (wx >= 0 ? ",\"wx\":" + wx : "") + ",\"s\":[" + string.Join(",", f.s) + "]}";
    }
}
