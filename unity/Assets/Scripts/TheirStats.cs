using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GolfGo.Sim;

/* Another golfer's stats (feedback #65, "Allow viewing of others stats"): Tour stats on any golfer's card from the daily leaderboard.
   Nothing new is posted or kept: the card is worked out on this phone from what they've already posted, with the Me tab's maths
   (Sim/Stats.cs) and drawing (HudStats.cs).
     scores    every daily_scores and course_scores row of theirs, with the course's pars from the app (tips): scoring, averages, bests
     replays   the shots posted with every one of those rounds, fetched ReplayPage rows at a time (the biggest part of a row): putts,
               greens in regulation, scrambling, longest drive and putt (Stats.FromReplay)
   A replay keeps no lies: the app's own map of every course's fairways and greens has them (Sim/LieMap.cs). A golfer's web and app rounds count together, by name (TheirWho). */
public partial class HoleTest
{
    const int ReplayPage = 20, ReplayMax = 1000;   // replays a request; at most (a golfer's every round, as their scores)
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
        yield return ClubLoad(); if (tok != theirTok) yield break;   // (every posted score, and whose it is: Clubhouse.cs)
        if (clubRows == null)
        {
            clubErr = false; hud.ShowStats(new Hud.StatsView { title = r.name, line = "Couldn’t load", empty = "Couldn’t load their rounds. Check your connection.", done = "Back" }, done);
            yield break;
        }
        string key = ClubKey(r.name, r.pid), who = TheirWho(r, clubPlayers.Find(x => x.key == key)?.pids), newest = "&order=created_at.desc"; var mineRows = clubRows.FindAll(x => x.key == key);
        yield return RecTally(null); while (tallyBusy) yield return null; if (tok != theirTok) yield break;   // (the records they hold)
        // the replays of every round, a page at a time (the biggest part of a row); a page that fails ends that table's: the rest keep their scores
        var reps = new Dictionary<string, Dictionary<string, object>>();
        foreach (var tb in new[] { "daily_scores", "course_scores" })
            for (int off = 0; off < ReplayMax; off += ReplayPage)
            {
                string page = null;
                yield return Online.Rest("GET", tb + "?select=created_at,shots&shots=not.is.null" + who + newest + "&limit=" + ReplayPage + "&offset=" + off, null, (c, t) => { if (c == 200) page = t; });
                if (tok != theirTok) yield break;
                if (page == null) break;
                int got = TheirReplays(page, tb == "daily_scores" ? "d" : "c", reps);
                if (got < ReplayPage) break;
            }
        Hud.StatsView v = null;
        Try("their stats", () =>
        {
            var st = new Stats(null);
            // each round's own row, for its card and replay
            var rowOf = new Dictionary<StatRound, RecRow>(); var seen = new HashSet<StatRound>();
            void Note(StatRound R, Dictionary<string, object> j, bool day)
            {
                string Str(string q) => j.TryGetValue(q, out var o) && o != null ? o.ToString() : null; string at = Str("created_at") ?? "";
                var x = new RecRow { name = Str("name") ?? r.name, pid = Str("player_id") ?? "", day = day ? Str("day") : null, at = at, id = day ? null : Str("id"), strokes = R.Strokes, toPar = R.ToPar, holes = new int[18] };
                for (int i = 0; i < 18 && i < R.n; i++) x.holes[i] = R.score[i];
                rowOf[R] = x; if (reps.ContainsKey((day ? "d|" : "c|") + at)) seen.Add(R);
            }
            foreach (var x in mineRows) { bool day = x.day; TheirAdd(st, x.j, day, reps, (R, j) => Note(R, j, day)); }
            var sum = st.Sum(); var w = StatsOf(sum, r.name); if (!w.any) { v = w; return; }
            /* a recent round opens its card, with Watch the round when it has a replay. Today's daily stays shut until yours is
               finished, as on the leaderboard */
            var me = DailyToday(); string today = DailyDay(); bool Shut(RecRow x) => x.day == today && !(me != null && me.done) && !PMine(new Row { name = x.name, pid = x.pid });
            for (int i = 0; i < w.recent.Count; i++)
            {
                var R = sum.recent[i]; if (!rowOf.TryGetValue(R, out var x)) { w.recentCid.Add(R.cid); continue; } var q = w.recent[i];
                if (Shut(x)) q.b += " · finish yours to see it"; w.recent[i] = q; w.recentCid.Add(R.cid);
            }
            w.canRecent = i => i < sum.recent.Count && rowOf.TryGetValue(sum.recent[i], out var x) && !Shut(x);
            w.onRecent = i => { SFX?.Tick(); var R = sum.recent[i]; TheirRound(rowOf[R], R.cid, () => hud.ShowStats(w, done)); };
            w.canWatch = i => w.canRecent(i) && seen.Contains(sum.recent[i]);
            w.onWatch = i => { SFX?.Tick(); var R = sum.recent[i]; TheirRound(rowOf[R], R.cid, () => hud.ShowStats(w, done), null, false, true); };
            var held = ClubHeld(); w.card = true; w.line = "Player card · " + Plural(sum.rounds, "round"); w.head[2] = (held == null ? "–" : (held.TryGetValue(key, out var hn) ? hn : 0).ToString(), "Records held", false);
            v = w;
        });
        if (v == null) v = new Hud.StatsView { title = r.name, line = "Couldn’t load", empty = "Couldn’t read their rounds.", done = "Back" };
        hud.ShowStats(v, done);
    }

    // one of their rounds, from the stats card: the scorecard, and the replay to watch (as the course records' card, Records.cs RecCard)
    void TheirRound(RecRow r, string cid, Action toStats, Spec S = null, bool loaded = false, bool watch = false)
    {
        int[] par = new int[18]; int tp = 0; var pf = ParsOf(cid); if (pf != null) for (int k = 0; k < 18 && k < pf.Length; k++) { par[k] = pf[k]; tp += pf[k]; }
        string when = r.day != null ? DayNice(r.day) + " · Daily" : r.at.Length >= 10 ? DayNice(r.at.Substring(0, 10)) : "Quick play";
        if (r.day == null && r.id == null) loaded = true;
        Action back = () => TheirRound(r, cid, toStats, S, true);
        var c = new Hud.Paper { eyebrow = (CourseOf(cid)?.name ?? CourseTitle(cid)) + " · " + when, title = r.name, pars = par, scores = r.holes, totalPar = tp,
            note = r.strokes + " strokes · " + DiffStr(r.toPar) + (!loaded ? " · loading replay…" : S != null ? " · tap a gold hole number to watch it" : " · no replay for this round"),
            legend = "Circle birdie · double circle eagle or better · square bogey · double square double or worse",
            buttons = S != null ? new[] { "!Watch the round", "_Back to the card" } : new[] { "!Back to the card" } };
        if (S != null) { c.watch = new bool[18]; foreach (var h in S.holes) c.watch[h] = true; c.onHole = h => { hud.HidePaper(); SpecFrom(S, h, cid, r.day, r.name, r.holes, back); }; }
        int tok = ++cardTok;
        hud.ShowPaper(c, k => { cardTok++; if (S != null && k == 0) SpecFrom(S, S.holes[0], cid, r.day, r.name, r.holes, back); else { SFX?.Tick(); toStats(); } });
        if (!loaded) StartCoroutine(SpecFetch(r.day != null ? "daily_scores?select=shots&day=eq." + r.day + "&player_id=eq." + Uri.EscapeDataString(r.pid) + "&limit=1" : "course_scores?select=shots&id=eq." + Uri.EscapeDataString(r.id) + "&limit=1",
            S2 =>
            {
                if (tok != cardTok) return; if (!watch || S2 == null) { TheirRound(r, cid, toStats, S2, true); return; }
                cardTok++; hud.HidePaper(); SpecFrom(S2, S2.holes[0], cid, r.day, r.name, r.holes, () => TheirRound(r, cid, toStats, S2, true));   // (Watch on their card: straight to the replay)
            }));
    }

    /* whose rounds: this player id's, and any posted under the same name (the web and the app give one golfer two ids). Not for a
       golfer without a name of their own ("Golfer"): those are many people. The name's awkward characters go to the server as "any
       letter" (_), and TheirRow checks the exact name here. A day played on both counts once, the better score, as on the leaderboard. */
    static string TheirName(string s) { s = (s ?? "").Trim().ToLowerInvariant(); return s == "golfer" ? "" : s; }
    static string TheirWho(Row r, HashSet<string> pids = null)
    {
        string n = TheirName(r.name), id = "(" + string.Join(",", new List<string>(pids ?? new HashSet<string> { r.pid ?? "" }).ConvertAll(Uri.EscapeDataString)) + ")"; if (n == "") return "&player_id=in." + id;
        n = System.Text.RegularExpressions.Regex.Replace(n, @"[\\""%*,()]", "_");
        string byName = "name.ilike." + Uri.EscapeDataString("\"" + n + "\"");
        return string.IsNullOrEmpty(r.pid) ? "&or=(" + byName + ")" : "&or=(player_id.in." + id + "," + byName + ")";
    }
    static bool TheirRow(Row r, string name, string pid) { string n = TheirName(r.name); return (!string.IsNullOrEmpty(r.pid) && pid == r.pid) || (n != "" && TheirName(name) == n); }

    static readonly Dictionary<string, int[]> parsOf = new Dictionary<string, int[]>();
    static int[] ParsOf(string cid)
    {
        if (parsOf.TryGetValue(cid, out var p)) return p;
        try { var ta = Resources.Load<TextAsset>(cid + "/tips"); var T = ta ? JsonUtility.FromJson<TipsData>(ta.text) : null; p = T?.par; } catch { p = null; }
        return parsOf[cid] = p;
    }
    // a replay's shots by table and created_at (the same row as its score)
    // (the rows on the page, read or not)
    static int TheirReplays(string text, string table, Dictionary<string, Dictionary<string, object>> into)
    {
        try
        {
            var L = (List<object>)MiniJson.Parse(text);
            foreach (var o in L)
                if (o is Dictionary<string, object> j && j.TryGetValue("created_at", out var at) && at != null && j.TryGetValue("shots", out var sh) && sh is Dictionary<string, object> S)
                    into[table + "|" + at] = S;
            return L.Count;
        }
        catch (Exception e) { Debug.Log("[their stats] replays " + e.Message); return 0; }
    }
    static void TheirRows(Stats st, Row who, string text, bool day, Dictionary<string, Dictionary<string, object>> reps, Action<StatRound, Dictionary<string, object>> added = null)
    {
        foreach (var o in (List<object>)MiniJson.Parse(text)) if (o is Dictionary<string, object> j && TheirRow(who, JStr(j, "name"), JStr(j, "player_id"))) TheirAdd(st, j, day, reps, added);
    }
    // a posted score into a golfer's rounds, with its holes from the replay when that's here
    static void TheirAdd(Stats st, Dictionary<string, object> j, bool day, Dictionary<string, Dictionary<string, object>> reps, Action<StatRound, Dictionary<string, object>> added)
    {
        try
        {
            string cid = j["course"] as string, at = j["created_at"] as string;
            if (string.IsNullOrEmpty(cid) || at == null || !(j["holes"] is List<object> hl)) return;
            var par = ParsOf(cid); if (par == null) return;   // (a course not in the app)
            var sc = hl.ConvertAll(x => x == null ? 0 : Convert.ToInt32(x)).ToArray(); string key = day ? "d:" + j["day"] : "p:" + cid + "|" + at;
            if (!st.Import(key, cid, day, par, sc, Convert.ToInt32(j["strokes"]), Convert.ToInt32(j["to_par"]), DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture).ToUnixTimeMilliseconds())) return;
            added?.Invoke(st.Find(key), j);
            if (reps != null && reps.TryGetValue((day ? "d|" : "c|") + at, out var S)) TheirHoles(st.Find(key), S);
        }
        catch (Exception e) { Debug.Log("[their stats] a row was skipped: " + e.Message); }
    }
    // each hole's swings from the replay (ShotLog.cs's format: h hole, k "putt" or the shot type, o holed, gx gy, p the path)
    static void TheirHoles(StatRound R, Dictionary<string, object> S)
    {
        if (R == null || !(S.TryGetValue("s", out var so) && so is List<object> sl)) return;
        var by = new Dictionary<int, List<Dictionary<string, object>>>();
        foreach (var o in sl) if (o is Dictionary<string, object> q && q.TryGetValue("h", out var hv) && hv != null) { int h = Convert.ToInt32(hv); if (!by.TryGetValue(h, out var L)) by[h] = L = new List<Dictionary<string, object>>(); L.Add(q); }
        foreach (var kv in by)
        {
            int h = kv.Key; var L = kv.Value; if (h < 0 || h >= R.n) continue;
            R.h[h] = Stats.FromReplay(R.par[h], R.score[h], L.ConvertAll(q => RepOf(q, R.cid, h)));
        }
    }
    // a recorded swing: struck from gx, gy (the path's own first point is a moment after), stopped at the path's end (steps from the
    // point before, in 1/10 yd: t, x, y, height)
    static LieMap lies; static LieMap Lies { get { if (lies == null) { var ta = Resources.Load<TextAsset>("lies"); lies = new LieMap(ta ? ta.bytes : null); if (ta) Resources.UnloadAsset(ta); } return lies; } }
    static Stats.RepShot RepOf(Dictionary<string, object> q, string cid, int hole)
    {
        double Num(object v) => v == null ? 0 : Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
        double At(string k) => q.TryGetValue(k, out var v) ? Num(v) : 0;
        var s = new Stats.RepShot { putt = q.TryGetValue("k", out var kk) && kk as string == "putt", holed = At("o") > 0, x0 = At("gx"), y0 = At("gy") };
        if (!(q.TryGetValue("p", out var pv) && pv is List<object> p) || p.Count < 4) { s.x1 = s.y1 = 1e6; return s; }   // (no path: the hole stays unknown, or its score alone)
        double x = 0, y = 0; for (int i = 0; i + 3 < p.Count; i += 4) { x += Num(p[i + 1]); y += Num(p[i + 2]); }
        s.x1 = x / 10; s.y1 = y / 10;
        s.from = Lies.At(cid, hole, s.x0, s.y0); s.end = Lies.At(cid, hole, s.x1, s.y1); s.lies = s.from != LieMap.Unknown && s.end != LieMap.Unknown; return s;
    }
}
