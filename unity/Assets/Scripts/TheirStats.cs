using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GolfGo.Sim;

/* Another golfer's stats (feedback #65, "Allow viewing of others stats"): Their stats on a golfer's card from the daily leaderboard.
   Nothing new is posted or kept: the card is worked out on this phone from what they've already posted, with the Me tab's maths
   (Sim/Stats.cs) and drawing (HudStats.cs).
     scores    every daily_scores and course_scores row of theirs, with the course's pars from the app (tips): scoring, averages, bests
     replays   the shots posted with their latest rounds (ReplayN of each kind, the biggest part of a row): putts, greens in
               regulation, scrambling, longest drive and putt (Stats.FromReplay)
   A replay keeps no lies, so fairways aren't shown. A golfer the leaderboard merges by name (PlayerMerge) is looked up by that name,
   as the leaderboard shows them. */
public partial class HoleTest
{
    const int ReplayN = 15;
    int theirTok;
    void OpenTheirStats(Row r, Action back)
    {
        int tok = ++theirTok;
        Action done = () => { SFX?.Tick(); theirTok++; back(); };
        hud.ShowStats(new Hud.StatsView { title = r.name, line = "Loading", empty = "Loading their rounds…", done = "Back" }, done);
        StartCoroutine(TheirFetch(r, tok, done));
    }
    IEnumerator TheirFetch(Row r, int tok, Action done)
    {
        string k = PKey(r), who = k.StartsWith("n:") ? "&name=ilike." + Uri.EscapeDataString(k.Substring(2)) : "&player_id=eq." + Uri.EscapeDataString(r.pid ?? "");
        string newest = "&order=created_at.desc", dt = null, ct = null, dr = null, cr = null;
        yield return Online.Rest("GET", "daily_scores?select=day,course,strokes,to_par,holes,created_at" + who + newest + "&limit=1000", null, (c, t) => { if (c == 200) dt = t; });
        if (tok != theirTok) yield break;
        if (dt != null) yield return Online.Rest("GET", "course_scores?select=course,strokes,to_par,holes,created_at" + who + newest + "&limit=1000", null, (c, t) => { if (c == 200) ct = t; });
        if (tok != theirTok) yield break;
        if (dt == null || ct == null)
        {
            hud.ShowStats(new Hud.StatsView { title = r.name, line = "Couldn’t load", empty = "Couldn’t load their rounds. Check your connection.", done = "Back" }, done);
            yield break;
        }
        // the replays (no connection for these: the card still has the scores)
        yield return Online.Rest("GET", "daily_scores?select=created_at,shots&shots=not.is.null" + who + newest + "&limit=" + ReplayN, null, (c, t) => { if (c == 200) dr = t; });
        if (tok != theirTok) yield break;
        yield return Online.Rest("GET", "course_scores?select=created_at,shots&shots=not.is.null" + who + newest + "&limit=" + ReplayN, null, (c, t) => { if (c == 200) cr = t; });
        if (tok != theirTok) yield break;
        Hud.StatsView v = null;
        Try("their stats", () =>
        {
            var st = new Stats(null); var reps = new Dictionary<string, Dictionary<string, object>>();
            TheirReplays(dr, "d", reps); TheirReplays(cr, "c", reps);
            TheirRows(st, dt, true, reps); TheirRows(st, ct, false, reps);
            v = StatsOf(st.Sum(), r.name);
        });
        if (v == null) v = new Hud.StatsView { title = r.name, line = "Couldn’t load", empty = "Couldn’t read their rounds.", done = "Back" };
        hud.ShowStats(v, done);
    }

    static readonly Dictionary<string, int[]> parsOf = new Dictionary<string, int[]>();
    static int[] ParsOf(string cid)
    {
        if (parsOf.TryGetValue(cid, out var p)) return p;
        try { var ta = Resources.Load<TextAsset>(cid + "/tips"); var T = ta ? JsonUtility.FromJson<TipsData>(ta.text) : null; p = T?.par; } catch { p = null; }
        return parsOf[cid] = p;
    }
    // a replay's shots by table and created_at (the same row as its score)
    static void TheirReplays(string text, string table, Dictionary<string, Dictionary<string, object>> into)
    {
        if (text == null) return;
        try
        {
            foreach (var o in (List<object>)MiniJson.Parse(text))
                if (o is Dictionary<string, object> j && j.TryGetValue("created_at", out var at) && at != null && j.TryGetValue("shots", out var sh) && sh is Dictionary<string, object> S)
                    into[table + "|" + at] = S;
        }
        catch (Exception e) { Debug.Log("[their stats] replays " + e.Message); }
    }
    static void TheirRows(Stats st, string text, bool day, Dictionary<string, Dictionary<string, object>> reps)
    {
        foreach (var o in (List<object>)MiniJson.Parse(text))
            try
            {
                var j = (Dictionary<string, object>)o; string cid = j["course"] as string, at = j["created_at"] as string;
                if (string.IsNullOrEmpty(cid) || at == null || !(j["holes"] is List<object> hl)) continue;
                var par = ParsOf(cid); if (par == null) continue;   // (a course not in the app)
                var sc = hl.ConvertAll(x => x == null ? 0 : Convert.ToInt32(x)).ToArray();
                string key = day ? "d:" + j["day"] : "p:" + cid + "|" + at;
                if (!st.Import(key, cid, day, par, sc, Convert.ToInt32(j["strokes"]), Convert.ToInt32(j["to_par"]), DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture).ToUnixTimeMilliseconds())) continue;
                if (reps.TryGetValue((day ? "d|" : "c|") + at, out var S)) TheirHoles(st.Find(key), S);
            }
            catch (Exception e) { Debug.Log("[their stats] a row was skipped: " + e.Message); }
    }
    // each hole's swings from the replay (ShotLog.cs's format: h hole, k "putt" or the shot type, o holed, p the path)
    static void TheirHoles(StatRound R, Dictionary<string, object> S)
    {
        if (R == null || !(S.TryGetValue("s", out var so) && so is List<object> sl)) return;
        var by = new Dictionary<int, List<Dictionary<string, object>>>();
        foreach (var o in sl) if (o is Dictionary<string, object> q && q.TryGetValue("h", out var hv) && hv != null) { int h = Convert.ToInt32(hv); if (!by.TryGetValue(h, out var L)) by[h] = L = new List<Dictionary<string, object>>(); L.Add(q); }
        foreach (var kv in by)
        {
            int h = kv.Key; var L = kv.Value; if (h < 0 || h >= R.n) continue;
            var putt = new bool[L.Count]; for (int i = 0; i < L.Count; i++) putt[i] = L[i].TryGetValue("k", out var kk) && kk as string == "putt";
            bool holed = L[L.Count - 1].TryGetValue("o", out var ov) && ov != null && Convert.ToDouble(ov, System.Globalization.CultureInfo.InvariantCulture) > 0;
            R.h[h] = Stats.FromReplay(R.par[h], R.score[h], putt, holed, (int)Math.Round(PathYd(L[0])), (int)Math.Round(PathYd(L[L.Count - 1]) * 3));
        }
    }
    // how far the ball went: the path's first point to its last (steps from the point before, in 1/10 yd: t, x, y, height)
    static double PathYd(Dictionary<string, object> q)
    {
        if (!(q.TryGetValue("p", out var pv) && pv is List<object> p) || p.Count < 8) return 0;
        double x = 0, y = 0, x0 = 0, y0 = 0;
        for (int i = 0; i + 3 < p.Count; i += 4)
        {
            x += p[i + 1] == null ? 0 : Convert.ToDouble(p[i + 1], System.Globalization.CultureInfo.InvariantCulture);
            y += p[i + 2] == null ? 0 : Convert.ToDouble(p[i + 2], System.Globalization.CultureInfo.InvariantCulture);
            if (i == 0) { x0 = x; y0 = y; }
        }
        return Math.Sqrt((x - x0) * (x - x0) + (y - y0) * (y - y0)) / 10;
    }
}
