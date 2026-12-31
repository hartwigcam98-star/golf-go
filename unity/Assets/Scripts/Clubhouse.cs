using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GolfGo.Sim;

/* The Clubhouse (Cam, Dec 30: stats and course records in one place): the home screen's middle tab. Your own player card on top, then
   Players (everyone who has posted a round, ranked by average, best round or birdies) or Course records (who holds the most, and each
   course's). Tapping a golfer opens their player card (TheirStats.cs), a course its records (Records.cs). HudClub.cs draws it.
   Everything is worked out on this phone from the scores already posted (both tables, a page of 1000 rows at a time), kept for a few
   minutes. The player cards use the same rows, so a card and the rankings can't disagree.
     whose row   its name's, when that name is one somebody plays under now (web and app rounds together); an old name's or an unnamed
                 one ("Golfer") goes to whoever plays on that id now
     ranked      average and birdies need ClubMin full rounds (Cam: 5); a best round counts from the first */
public partial class HoleTest
{
    const int ClubMin = 5;
    class ClubP { public string key, name, pid; public HashSet<string> pids = new HashSet<string>(); public int rounds, full, holes; public double avg, birdies; public StatRound best; public bool mine; }
    static List<(Dictionary<string, object> j, bool day, string key)> clubRows; static List<ClubP> clubPlayers;
    static readonly HashSet<string> clubNames = new HashSet<string>(); static readonly Dictionary<string, string> clubNameOf = new Dictionary<string, string>();   // names played under now; id → its name now
    static float clubAt = -9999; static bool clubErr; bool clubBusy, clubOpening; int clubTab, clubSort; string clubQuery = "", clubWho;   // clubWho: Course records show this golfer's only (a holder tapped; null: everyone's)
    static bool ClubFresh => clubRows != null && Time.realtimeSinceStartup - clubAt < 300;
    static string JStr(Dictionary<string, object> j, string k) => j.TryGetValue(k, out var v) && v != null ? v.ToString() : "";
    static string ClubKey(string name, string pid)
    {
        string n = TheirName(name); if (n != "" && clubNames.Contains(n)) return "n:" + n;
        return clubNameOf.TryGetValue(pid ?? "", out var now) && now != "" ? "n:" + now : "p:" + pid;
    }
    // every posted score, and who plays; clubErr when it can't be had (what was there before stays)
    IEnumerator ClubLoad()
    {
        while (clubBusy) yield return null; if (ClubFresh) yield break;
        clubBusy = true; bool ok = true; var all = new List<(Dictionary<string, object> j, bool day, string key)>();
        foreach (bool day in new[] { true, false })
        {
            // (a day's best score first: Stats.Import keeps the first of a day)
            string q = day ? "daily_scores?select=day,course,name,player_id,strokes,to_par,holes,created_at&order=strokes.asc,created_at.asc,player_id.asc" : "course_scores?select=id,course,name,player_id,strokes,to_par,holes,created_at&order=created_at.desc,id.desc";
            for (int off = 0; ok && off < 40000; off += 1000)
            {
                int n = -1; yield return Online.Rest("GET", q + "&limit=1000&offset=" + off, null, (c, t) =>
                {
                    if (c != 200) return;
                    try { var L = (List<object>)MiniJson.Parse(t); foreach (var o in L) if (o is Dictionary<string, object> j) all.Add((j, day, null)); n = L.Count; } catch (Exception e) { Debug.Log("[clubhouse] " + e.Message); }
                });
                if (n < 0) ok = false; if (n < 1000) break;
            }
        }
        if (!ok) { clubErr = true; clubBusy = false; yield break; }
        var last = new Dictionary<string, (string at, string name)>();   // each id's latest row
        foreach (var x in all) { string p = JStr(x.j, "player_id"), at = JStr(x.j, "created_at"); if (!last.TryGetValue(p, out var l) || string.CompareOrdinal(at, l.at) > 0) last[p] = (at, JStr(x.j, "name")); }
        clubNames.Clear(); clubNameOf.Clear(); foreach (var kv in last) { string n = TheirName(kv.Value.name); clubNameOf[kv.Key] = n; if (n != "") clubNames.Add(n); }
        var by = new Dictionary<string, List<int>>();
        for (int i = 0; i < all.Count; i++) { var x = all[i]; string k = ClubKey(JStr(x.j, "name"), JStr(x.j, "player_id")); all[i] = (x.j, x.day, k); if (!by.TryGetValue(k, out var L)) by[k] = L = new List<int>(); L.Add(i); }
        var P = new List<ClubP>(); float t0 = Time.realtimeSinceStartup;
        foreach (var kv in by)
        {
            Try("clubhouse", () =>
            {
                var st = new Stats(null); var p = new ClubP { key = kv.Key }; string at = "";
                foreach (int i in kv.Value)
                {
                    var j = all[i].j; TheirAdd(st, j, all[i].day, null, null); string a = JStr(j, "created_at"), id = JStr(j, "player_id"), nm = JStr(j, "name").Trim(); p.pids.Add(id);
                    if (string.CompareOrdinal(a, at) > 0 && (kv.Key[0] == 'p' || "n:" + TheirName(nm) == kv.Key)) { at = a; p.name = nm; p.pid = id; }
                }
                var s = st.Sum(); if (s.rounds == 0) return;
                p.name = string.IsNullOrEmpty(p.name) ? "Golfer" : p.name; p.pid = p.pid ?? ""; p.rounds = s.rounds; p.full = s.full; p.holes = s.holes; p.avg = s.avgToPar; p.best = s.best; p.birdies = s.holes > 0 ? s.birdies * 18.0 / s.holes : 0;
                p.mine = p.pids.Contains(Online.Pid) && ClubKey(Online.Name, Online.Pid) == p.key; P.Add(p);
            });
            if (Time.realtimeSinceStartup - t0 > .008f) { yield return null; t0 = Time.realtimeSinceStartup; }   // (a little a frame: the screen stays smooth)
        }
        clubRows = all; clubPlayers = P; clubAt = Time.realtimeSinceStartup; clubErr = false; clubBusy = false;
    }
    // the tab is showing: what's missing is fetched, and it's drawn again as each part comes
    IEnumerator ClubOpen()
    {
        if (clubOpening || (ClubFresh && recSet >= 0 && !tallyOld)) yield break; clubOpening = true; clubErr = false;
        void Again() { if (homeUp && homeTab == "club" && !hud.OverHome && !hud.ClubTyping) RefreshHome(true); }
        yield return ClubLoad(); Again();
        yield return RecTally(null); while (tallyBusy) yield return null; Again();
        clubOpening = false;
    }
    // course records held, by golfer (Records.cs RecTally knows each course's holder); null until they're in
    static Dictionary<string, int> ClubHeld()
    {
        if (recSet < 0) return null; var o = new Dictionary<string, int>();
        foreach (var w in holders) foreach (var r in w.held) { string k = ClubKey(r.name, r.pid); o[k] = o.TryGetValue(k, out var n) ? n + 1 : 1; }
        return o;
    }
    static string PerRound(double v) => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    Hud.ClubData ClubView()
    {
        var d = new Hud.ClubData { tab = clubTab, sort = clubSort, query = clubQuery, loading = clubRows == null && !clubErr, err = clubRows == null && clubErr, recLoading = recSet < 0 && !clubErr };
        var held = ClubHeld(); var P = clubPlayers ?? new List<ClubP>(); var me = P.Find(x => x.mine);
        // your card
        if (me != null) { d.mineLine = Plural(me.rounds, "round") + " · " + Plural(me.holes, "hole"); d.mineTiles = new[] { (me.full > 0 ? Avg1(me.avg) : "–", "Avg to par", true), (me.best != null ? DiffStr(me.best.ToPar) : "–", "Best", false), (held == null ? "–" : (held.TryGetValue(me.key, out var mh) ? mh : 0).ToString(), "Records held", false) }; }
        else d.mineLine = d.loading ? "Loading your rounds…" : d.err ? "No connection" : "Post a round to get ranked";
        // the players
        bool rate = clubSort != 1; var A = P.FindAll(p => rate ? p.full >= ClubMin : p.best != null); var B = P.FindAll(p => !A.Contains(p));
        int Cmp(ClubP a, ClubP b) { int c = clubSort == 0 ? Math.Round(a.avg, 1).CompareTo(Math.Round(b.avg, 1)) : clubSort == 1 ? a.best.ToPar.CompareTo(b.best.ToPar) : Math.Round(b.birdies, 1).CompareTo(Math.Round(a.birdies, 1)); return c != 0 ? c : b.rounds.CompareTo(a.rounds); }
        string Val(ClubP p) => clubSort == 0 ? (p.full > 0 ? Avg1(p.avg) : "–") : clubSort == 1 ? (p.best != null ? DiffStr(p.best.ToPar) : "–") : PerRound(p.birdies);
        A.Sort(Cmp); B.Sort((a, b) => b.rounds.CompareTo(a.rounds)); string was = null; int rank = 0;
        for (int i = 0; i < A.Count; i++) { string v = Val(A[i]); if (v != was) { rank = i + 1; was = v; } d.rows.Add(new Hud.ClubRow { id = P.IndexOf(A[i]), rank = rank.ToString(), name = A[i].name, sub = Plural(A[i].rounds, "round"), value = v, me = A[i].mine }); }
        d.split = d.rows.Count; foreach (var p in B) d.rows.Add(new Hud.ClubRow { id = P.IndexOf(p), rank = "–", name = p.name, sub = Plural(p.rounds, "round"), value = Val(p), me = p.mine });
        d.splitNote = rate ? "Not ranked yet · " + ClubMin + " full rounds to join in" : "No 18-hole round yet"; d.valueHead = clubSort == 0 ? "Average to par" : clubSort == 1 ? "Best round" : "Birdies a round";
        // the records
        if (held != null)
        {
            var T = new List<KeyValuePair<string, int>>(held); T.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
            for (int i = 0; i < T.Count && i < 3; i++) { int k = P.FindIndex(x => x.key == T[i].Key); d.holders.Add((k, k >= 0 ? P[k].name : "Golfer", T[i].Value.ToString(), k >= 0 && P[k].mine)); if (k >= 0 && P[k].key == clubWho) d.who = i; }
            var rec = new Dictionary<string, HeldRec>(); foreach (var w in holders) foreach (var r in w.held) rec[r.cid] = r;
            foreach (var c in Courses)
            {
                rec.TryGetValue(c.id, out var r);
                if (d.who >= 0)
                {   // one golfer's: when each was set in place of whose it is
                    if (r != null && ClubKey(r.name, r.pid) == clubWho) d.courses.Add(new Hud.ClubCourse { id = c.id, name = c.name, town = c.town ?? "", who = r.at.Length >= 10 ? "Set " + DayNice(r.at.Substring(0, 10)) : "", score = DiffStr(r.toPar), open = true });
                    continue;
                }
                bool mine = r != null && me != null && ClubKey(r.name, r.pid) == me.key;
                d.courses.Add(new Hud.ClubCourse { id = c.id, name = c.name, town = c.town ?? "", who = r == null ? "No rounds yet" : mine ? "Held by you" : r.name, score = r == null ? "" : DiffStr(r.toPar), me = mine, open = r != null });
            }
            d.courses.Sort((a, b) => a.open != b.open ? (a.open ? -1 : 1) : a.me != b.me ? (a.me ? -1 : 1) : string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
        }
        return d;
    }
    bool ClubEvent(string e)
    {
        if (!e.StartsWith("club:")) return false; e = e.Substring(5); Action back = () => { hud.HidePaper(); if (homeUp) RefreshHome(true); };
        if (e.StartsWith("q:")) { clubQuery = e.Substring(2); return true; }
        if (e.StartsWith("tab:")) { clubTab = int.Parse(e.Substring(4)); RefreshHome(true); return true; }
        if (e.StartsWith("sort:")) { clubSort = int.Parse(e.Substring(5)); RefreshHome(true); return true; }
        if (e.StartsWith("who:"))
        {   // a records holder: only theirs; the same one again, or Show all: everyone's
            int i = int.Parse(e.Substring(4)); string k = clubPlayers != null && i >= 0 && i < clubPlayers.Count ? clubPlayers[i].key : null; clubWho = k == clubWho ? null : k; clubQuery = ""; RefreshHome(true); return true;
        }
        if (e.StartsWith("course:")) { OpenRecords(e.Substring(7)); return true; }
        if (e == "retry") { clubErr = false; RefreshHome(true); return true; }
        ClubP p = null; if (e == "mine") { p = clubPlayers?.Find(x => x.mine); if (p == null) { hud.ShowStats(StatsNow(), () => { SFX?.Tick(); back(); }); return true; } }
        else if (e.StartsWith("p:")) { int i = int.Parse(e.Substring(2)); if (clubPlayers != null && i >= 0 && i < clubPlayers.Count) p = clubPlayers[i]; }
        if (p != null) OpenTheirStats(new Row { name = p.name, pid = p.pid }, back);
        return true;
    }
}
