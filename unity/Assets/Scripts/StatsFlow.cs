using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GolfGo.Sim;

/* The player's stats in the game (the numbers and the files: Sim/Stats.cs; the drawing: HudStats.cs). Every finished swing and every
   finished hole of a Quick play or daily round is noted; practice holes, the range and watching a round aren't. Each call is inside
   Try: a fault here can't stop the round. The rounds this phone posted before the stats began (daily_scores, course_scores: scores
   only) are read in once, the first time the Me tab is open with a connection; nothing is posted. */
public partial class HoleTest
{
    static Stats statsD;
    static Stats StatsD { get { if (statsD == null) { statsD = new Stats(Application.persistentDataPath); statsD.Load(); if (statsD.note != "") Debug.Log("[stats] " + statsD.note); } return statsD; } }
    bool StatsOn => !practice && !spec && !rangeOn && !(PuttTestOn && !daily) && !(!daily && RoundPuttTest);
    // a swing is over (Finish, before any penalty or conceded putt is added: strokes is this swing's number)
    void StatShotNote(Outcome o)
    {
        if (!StatsOn) return; string k = o?.kind ?? "rest"; bool gim = o != null && o.gimme, cup = k == "holed" && !gim;
        string L = o == null ? Lie0 : o.plie == "path" || o.relief != null ? "path" : o.lie;
        var to = cup ? new Vector2(D.pin[0], D.pin[1]) : b;
        StatsD.Shot(ShotKey, hi, new StatShot { s = strokes, fromGreen = fromLie == "green", end = gim || L == "green" ? StatShot.Green : L == "fairway" ? StatShot.Fairway : StatShot.Other,
            yd = Vector2.Distance(prev, to), pen = k == "water" || k == "ob" ? 1 : 0, holed = cup, gimme = gim });
    }
    // a hole is over (Record: the card has its score)
    void StatHoleNote()
    {
        if (!StatsOn) return;
        StatsD.Hole(ShotKey, CourseId, daily, daily ? 0 : TEE, NH, hi, scores, pars, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    }

    // ---------- the Me tab and the card ----------
    static string Avg1(double v) { v = Math.Round(v, 1, MidpointRounding.AwayFromZero); return v == 0 ? "E" : (v > 0 ? "+" : "") + v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture); }
    static string F(double v, string f) => v.ToString(f, System.Globalization.CultureInfo.InvariantCulture);
    static string Plural(int n, string s) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " " + s + (n == 1 ? "" : "s");
    static string StatDay(StatRound r) => r.daily && r.key.StartsWith("d:") ? DayNice(r.key.Substring(2)) : DayNice(DateTimeOffset.FromUnixTimeMilliseconds(r.t).LocalDateTime.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
    static string StatCourse(string cid) => CourseOf(cid)?.name ?? CourseTitle(cid);
    Hud.StatsView StatsNow() { var w = WebD; var v = StatsOf((w == null ? StatsD : Stats.Merge(StatsD, w)).Sum(), null); if (w != null && v.fine != null) v.fine = "Includes the rounds posted as " + Online.Name.Trim() + " on the web and other phones. " + v.fine; return v; }   // (WebD: MergedStats.cs)
    // the card's numbers: yours (who null), or another golfer's from their posted rounds (TheirStats.cs: no fairways, no records)
    Hud.StatsView StatsOf(StatSum a, string who)
    {
        bool mine = who == null;
        var v = new Hud.StatsView { any = a.holes > 0, line = Plural(a.rounds, "round") + " · " + Plural(a.holes, "hole") }; if (!mine) { v.title = who; v.done = "Back"; v.empty = "No finished rounds posted on courses in the app yet."; }
        if (!v.any) { if (!mine) v.line = "No rounds yet"; return v; }
        const string no = "–"; string Pct(int x, int n) => n > 0 ? Mathf.RoundToInt(100f * x / n) + "%" : no;
        string ppr = a.puttRounds > 0 ? F(a.puttsRound, "0.0") : no, pph = a.puttHoles > 0 ? F(a.putts / (double)a.puttHoles, "0.00") : no;
        v.head = new[] { (a.full > 0 ? Avg1(a.avgToPar) : no, "Avg to par", true), (a.best != null ? DiffStr(a.best.ToPar) : no, "Best", false), (a.rounds.ToString(), "Rounds", false),
            mine ? (Pct(a.fwHit, a.fwN), "Fairways", false) : (a.courses.ToString(), "Courses", false), (Pct(a.girHit, a.girN), "Greens", false), a.puttRounds > 0 ? (ppr, "Putts / rd", false) : (pph, "Putts / hole", false) };
        v.scoring = new[] { ("Hole in one", a.aces), ("Albatross", a.albatrosses), ("Eagle", a.eagles), ("Birdie", a.birdies), ("Par", a.pars), ("Bogey", a.bogeys), ("Double or worse", a.doubles) };
        v.game = mine ? new[] { ("Fairways hit", a.fwHit, a.fwN), ("Greens in regulation", a.girHit, a.girN), ("Scrambling", a.scrMade, a.scrN) } : new[] { ("Greens in regulation", a.girHit, a.girN), ("Scrambling", a.scrMade, a.scrN) };
        v.putting = new[] { (ppr, "Per round", false), (pph, "Per hole", false), (a.longPutt > 0 ? a.longPutt + " ft" : no, "Longest", false) };
        v.byPar = new (string, string, bool)[3]; for (int p = 3; p <= 5; p++) v.byPar[p - 3] = (a.parN[p] > 0 ? F(a.parSum[p] / (double)a.parN[p], "0.00") : no, "Par " + p, false);
        v.bests = new List<(string, string, string)> {
            ("Best round", a.best != null ? StatCourse(a.best.cid) + " · " + StatDay(a.best) : mine ? "Finish 18 holes from the back tees" : "No 18-hole round yet", a.best != null ? a.best.Strokes + " (" + DiffStr(a.best.ToPar) + ")" : no),
            ("Longest drive", a.longDrive > 0 ? StatCourse(a.driveCid) + " · hole " + a.driveHole : "Par 4s and 5s, in play", a.longDrive > 0 ? a.longDrive + " yds" : no),
            ("Longest putt made", a.longPutt > 0 ? StatCourse(a.puttCid) + " · hole " + a.puttHole : "Gimmes don’t count", a.longPutt > 0 ? a.longPutt + " ft" : no),
            ("Courses played", "With a finished round", a.courses.ToString()) };
        if (mine && recSet >= 0) v.bests.Insert(0, ("Course records", recSet == 0 ? "Post a round that beats the best on its course" : recSet + " set all-time", recSet == 0 ? "0" : recHeld + " held"));
        for (int i = 0; i < a.recent.Count && i < (mine ? 10 : 100); i++)
        {
            var r = a.recent[i];
            v.recent.Add((StatCourse(r.cid), StatDay(r) + (r.daily ? " · Daily" : "") + (r.n != 18 ? " · " + r.n + " holes" : "") + (r.tee == 1 ? " · Middle tees" : r.tee == 2 ? " · Forward tees" : ""), DiffStr(r.ToPar), r.Strokes.ToString()));
        }
        v.fine = !mine ? "From the daily and Quick play rounds posted under this name, on the web and in the app, on courses in the app. Greens, putts and the longest drive and putt come from the replays posted with those rounds. Fairways stay on each golfer’s phone, so they aren’t shown. Averages use 18-hole rounds." : "Quick play and daily rounds. Averages use 18-hole rounds; hole stats use every finished hole. Fairways, greens and putts are counted from the update that added this page. A gimme counts as one putt. A hole in one is also counted as the eagle or albatross it made.";
        return v;
    }
    void OpenStats() { hud.ShowStats(StatsNow(), () => { SFX?.Tick(); hud.HidePaper(); if (homeUp) RefreshHome(true); }); }

    bool statsAsked;   // (once per launch)
    void StatsImport() { if (statsAsked || StatsD.imported || StatsD.readOnly) return; statsAsked = true; StartCoroutine(StatsFetch()); }
    IEnumerator StatsFetch()
    {
        string me = "&player_id=eq." + Uri.EscapeDataString(Online.Pid) + "&order=created_at.asc&limit=1000", dt = null, ct = null;
        yield return Online.Rest("GET", "daily_scores?select=day,course,strokes,to_par,holes,created_at" + me, null, (c, t) => { if (c == 200) dt = t; });
        if (dt == null) yield break;   // (no connection: the next launch asks again)
        long cc = 0; yield return Online.Rest("GET", "course_scores?select=course,strokes,to_par,holes,created_at,pin:shots->pin" + me, null, (c, t) => { cc = c; if (c == 200) ct = t; });
        if (cc == 400) yield return Online.Rest("GET", "course_scores?select=course,strokes,to_par,holes,created_at" + me, null, (c, t) => { if (c == 200) ct = t; });   // (the round's seed not to be had: known by its scores instead)
        if (ct == null) yield break;
        int got = 0; bool ok = false; Try("stats import", () => { got = StatsRows(dt, true) + StatsRows(ct, false); ok = true; });
        if (!ok) yield break;
        StatsD.imported = true; StatsD.Save(); Debug.Log("[stats] read in " + got + " earlier rounds");
        if (got > 0 && homeUp && homeTab == "me" && !hud.OverHome) RefreshHome(true);
    }
    static int StatsRows(string text, bool day)
    {
        int n = 0;
        foreach (var o in (List<object>)MiniJson.Parse(text))
            try
            {
                var j = (Dictionary<string, object>)o; string cid = (string)j["course"], at = (string)j["created_at"]; j.TryGetValue("pin", out var pin);
                if (string.IsNullOrEmpty(cid) || !(j["holes"] is List<object> hl)) continue;
                var ta = Resources.Load<TextAsset>(cid + "/tips"); var T = ta ? JsonUtility.FromJson<TipsData>(ta.text) : null; if (T?.par == null) continue;
                var sc = hl.ConvertAll(x => x == null ? 0 : Convert.ToInt32(x)).ToArray();
                string key = day ? "d:" + j["day"] : pin != null ? "r:" + cid + "|" + Convert.ToInt64(pin) : "p:" + cid + "|" + at;   // (the same keys as ShotKey, so a round already here is known)
                if (StatsD.Import(key, cid, day, T.par, sc, Convert.ToInt32(j["strokes"]), Convert.ToInt32(j["to_par"]), DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture).ToUnixTimeMilliseconds())) n++;
            }
            catch (Exception e) { Debug.Log("[stats] a row was skipped: " + e.Message); }
        return n;
    }
}
