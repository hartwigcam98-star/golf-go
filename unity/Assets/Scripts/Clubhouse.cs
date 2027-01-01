using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GolfGo.Sim;

/* The Clubhouse (Cam, Dec 30; made over Dec 31): the home screen's middle tab. The front page has the week's race on the daily, the months' champions, the latest
   news (records taken, firsts, bests, aces), and the players. From it: every course's record (to win, yours,
   all), the rankings, the news in full, and a golfer's page (you against them, the records they hold, their stats: TheirStats.cs).
   The sums are Sim/Club.cs; HudClub.cs draws it. Everything is worked out on this phone from the scores already posted (both tables, a page
   of 1000 rows at a time), kept for a few minutes. The player cards use the same rows, so a card and the rankings can't disagree.
     whose row   its name's, when that name is one somebody plays under now (web and app rounds together); an old name's or an unnamed
                 one ("Golfer") goes to whoever plays on that id now
     ranked      average and birdies need ClubMin full rounds (Cam: 5); a best round counts from the first */
public partial class HoleTest
{
    const int ClubMin = 5;
    class ClubP { public string key, name, pid; public HashSet<string> pids = new HashSet<string>(); public int rounds, full, holes; public double avg, birdies; public StatRound best; public bool mine; }
    static List<(Dictionary<string, object> j, bool day, string key)> clubRows; static List<ClubP> clubPlayers;
    static readonly HashSet<string> clubNames = new HashSet<string>(); static readonly Dictionary<string, string> clubNameOf = new Dictionary<string, string>();   // names played under now; id → its name now
    static ClubBook book; static float clubAt = -9999; static bool clubErr; bool clubBusy, clubOpening; int clubSort, clubSeg, clubTheirs, clubRecSort; string clubQuery = "", clubPage = "", clubWho, clubFrom; static string clubAs;
    // clubPage: "" the front, records, rankings, news, months, player (clubWho: their key; clubFrom: the page they were opened from); clubAs: whose Clubhouse the look check's pictures are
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
        ClubBook made = null; Try("clubhouse sums", () =>
        {
            var R = new List<ClubRound>(); foreach (var x in all) { var r = ClubRoundOf(x.j, x.day, x.key); if (r != null) R.Add(r); }
            made = new ClubBook(R);
        });
        book = made ?? new ClubBook(new ClubRound[0]); clubRows = all; clubPlayers = P; clubAt = Time.realtimeSinceStartup; clubErr = false; clubBusy = false;
    }
    // a posted row as Sim/Club.cs reads it (null: a course that isn't in the app, or a row that doesn't read)
    static ClubRound ClubRoundOf(Dictionary<string, object> j, bool day, string key)
    {
        try
        {
            string cid = JStr(j, "course"); if (CourseOf(cid) == null) return null; var hl = j.TryGetValue("holes", out var h) ? h as List<object> : null;
            return new ClubRound { key = key, cid = cid, day = day ? JStr(j, "day") : null, at = JStr(j, "created_at"), id = day ? null : JStr(j, "id"), pid = JStr(j, "player_id"), name = JStr(j, "name"),
                strokes = Convert.ToInt32(j["strokes"]), toPar = Convert.ToInt32(j["to_par"]), holes = hl?.ConvertAll(x => x == null ? 0 : Convert.ToInt32(x)).ToArray(), par = ParsOf(cid) };
        }
        catch { return null; }
    }
    // the tab is showing: the scores are fetched if they're old, and it's drawn again when they come
    IEnumerator ClubOpen()
    {
        if (clubOpening || ClubFresh || (clubErr && clubRows == null)) yield break; clubOpening = true;
        yield return ClubLoad();
        if (homeUp && homeTab == "club" && !hud.OverHome && !hud.ClubTyping) RefreshHome(true);   // (still opening, so a failed load doesn’t start itself again)
        clubOpening = false;
    }
    // course records held, by golfer; null until the scores are in
    static Dictionary<string, int> ClubHeld() => book?.Held();
    static string PerRound(double v) => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

    // ---------- what each page shows ----------
    static ClubP ClubMe() { var P = clubPlayers; return P == null ? null : clubAs != null ? P.Find(x => x.key == clubAs) : P.Find(x => x.mine); }
    static string ClubName(string key) => clubPlayers?.Find(x => x.key == key)?.name ?? "Golfer";
    static int ClubId(string key) => clubPlayers == null ? -1 : clubPlayers.FindIndex(x => x.key == key);
    static string CName(string cid) => CourseOf(cid)?.name ?? CourseTitle(cid);
    static DateTime? AtOf(string at) => DateTimeOffset.TryParse(at, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var t) ? t.LocalDateTime : (DateTime?)null;
    static string Ago(string at)
    {
        var t = AtOf(at); if (t == null) return ""; var d = DateTime.Now - t.Value; if (d.TotalMinutes < 60) return Mathf.Max(1, (int)d.TotalMinutes) + "m ago"; if (d.TotalHours < 12) return (int)d.TotalHours + "h ago";
        int days = (DateTime.Now.Date - t.Value.Date).Days; return days <= 0 ? "today" : days == 1 ? "yesterday" : t.Value.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture);
    }
    static string SetOn(string at) { var t = AtOf(at); return t == null ? "" : "Set " + t.Value.ToString(t.Value.Year == DateTime.Now.Year ? "MMM d" : "MMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture); }
    static string GapText(int n) => n <= 0 ? "Tied" : n == 1 ? "1 shot off" : n + " shots off";
    Hud.ClubData ClubView()
    {
        var d = new Hud.ClubData { page = clubPage, sort = clubSort, seg = clubSeg, query = clubQuery, loading = clubRows == null && !clubErr, err = clubRows == null && clubErr };
        if (clubRows == null || book == null) { if (clubPage != "") d.page = clubPage = ""; return d; }
        if (clubPage == "records") ClubRecordsView(d); else if (clubPage == "rankings") ClubRankings(d); else if (clubPage == "news") ClubNewsView(d, 40); else if (clubPage == "months") ClubMonthsView(d, true); else if (clubPage == "player") ClubPlayerView(d); else ClubFront(d);
        return d;
    }
    void ClubFront(Hud.ClubData d)
    {
        var P = clubPlayers; var me = ClubMe(); var held = book.Held();
        // the week: whoever has played in it, and you
        string today = DailyDay(), mon = ClubBook.Monday(today); int ti = 0; while (ti < 6 && DayShift(mon, ti) != today) ti++; d.today = ti;
        var W = book.Week(mon); for (int i = 0; i < W.Count && i < 6; i++) d.week.Add(new Hud.ClubWeek { id = ClubId(W[i].key), name = ClubName(W[i].key), place = W[i].place, pts = W[i].pts, me = me != null && W[i].key == me.key });
        if (me != null && !d.week.Exists(w => w.me)) { var mw = W.Find(w => w.key == me.key); d.week.Add(new Hud.ClubWeek { id = ClubId(me.key), name = me.name, place = mw?.place ?? new int[7], pts = mw?.pts ?? 0, me = true }); }
        d.weekLeft = ti == 6 ? "Last day" : ti == 5 ? "1 day left" : (6 - ti) + " days left";
        var LW = book.Week(DayShift(mon, -7)); string won = LW.Count == 0 || LW[0].pts == 0 ? "" : LW.Count > 1 && LW[1].pts == LW[0].pts ? "Last week: a tie on " + LW[0].pts + "." : "Last week: " + ClubName(LW[0].key) + ", " + LW[0].pts + ".";
        d.weekNote = "The daily scores 3, 2 and 1. New race every Monday." + (won == "" ? "" : " " + won);
        ClubMonthsView(d, false); ClubNewsView(d, 3);
        int my = me != null && held.TryGetValue(me.key, out int mh) ? mh : 0;
        d.recNote = Plural(Courses.Length, "course") + (me != null ? " · you hold " + my : "");
        var L = new List<ClubP>(P); L.Sort((a, b) => { bool ra = a.full >= ClubMin, rb = b.full >= ClubMin; return ra != rb ? (ra ? -1 : 1) : ra ? a.avg.CompareTo(b.avg) : b.rounds.CompareTo(a.rounds); });
        for (int i = 0; i < L.Count; i++) { bool mine = me != null && L[i].key == me.key; if (i >= 5 && !mine) continue; d.rows.Add(new Hud.ClubRow { id = P.IndexOf(L[i]), name = L[i].name, sub = (held.TryGetValue(L[i].key, out int n) ? n : 0).ToString(), value = L[i].full >= ClubMin ? Avg1(L[i].avg) : "–", me = mine }); }
    }
    // the months: who won each (the front: finished months only, and how this one stands), scored as the week is
    void ClubMonthsView(Hud.ClubData d, bool all)
    {
        var me = ClubMe(); string now = DailyDay().Substring(0, 7); var ci = System.Globalization.CultureInfo.InvariantCulture;
        foreach (string m in book.Months())
        {
            if (string.CompareOrdinal(m, now) > 0) continue; var race = book.Month(m); var won = ClubBook.Champions(race); if (won.Count == 0) continue; string who = string.Join(" & ", won.ConvertAll(k => ClubName(k)));
            string name = DateTime.ParseExact(m + "-01", "yyyy-MM-dd", ci).ToString(all ? "MMMM yyyy" : "MMMM", ci);
            if (m == now && !all) { d.monthNote = name + " so far: " + who + ", " + Plural(race[0].pts, "point") + "."; continue; }
            var q = new Hud.ClubMonth { month = name, who = m == now ? "So far" : who, pts = race[0].pts + " pts", me = me != null && won.Contains(me.key), rows = new List<Hud.ClubRow>() };
            if (all) for (int i = 0; i < race.Count; i++)
            {
                var w = race[i]; bool mine = me != null && w.key == me.key; if (i >= 10 && !mine) continue; int k = i; while (k > 0 && race[k - 1].pts == w.pts && race[k - 1].Wins == w.Wins) k--;
                q.rows.Add(new Hud.ClubRow { id = ClubId(w.key), rank = (k + 1).ToString(), name = ClubName(w.key), sub = w.Wins.ToString(), value = w.pts.ToString(), me = mine });
            }
            d.months.Add(q);
        }
        if (d.monthNote == null) d.monthNote = "The daily scores 3, 2 and 1, all month.";
    }
    void ClubNewsView(Hud.ClubData d, int max)
    {
        var me = ClubMe();
        for (int i = 0; i < book.news.Count && d.news.Count < max; i++)
        {
            var e = book.news[i]; bool mine = me != null && e.r.key == me.key, yours = e.kind == ClubNews.Took && me != null && e.was.key == me.key; string who = mine ? "You" : ClubName(e.r.key), c = CName(e.r.cid), t = "";
            string score = DiffStr(e.r.toPar), tail = " · " + Ago(e.r.at);
            if (e.kind == ClubNews.Took) { t = who + " took " + (yours ? "your" : ClubName(e.was.key) + "’s") + " record at " + c; int by = e.was.strokes - e.r.strokes; score += ", better by " + by; }
            else if (e.kind == ClubNews.First) t = who + " set the first record at " + c;
            else if (e.kind == ClubNews.Lowered) { t = who + " lowered " + (mine ? "your" : "their") + " record at " + c; score += ", was " + DiffStr(e.was.toPar); }
            else if (e.kind == ClubNews.Best) t = (mine ? "Your" : who + "’s") + " best round yet, at " + c;
            else { t = (mine ? "You made" : who + " made") + " a hole in one at " + c; score = "Hole " + e.hole; }
            // (today's daily stays shut until yours is finished, as on the leaderboard)
            var dt = DailyToday(); bool shut = e.r.day == DailyDay() && !mine && !(dt != null && dt.done);
            bool win = yours && e.still; d.news.Add(new Hud.ClubItem { cid = e.r.cid, text = t, sub = score + tail, btn = win ? "Win it back" : shut ? null : "Watch", ev = win ? "club:play:" + e.r.cid : "club:watch:" + i, hot = win, open = shut ? null : "club:round:" + i });
        }
    }
    void ClubRankings(Hud.ClubData d)
    {
        var P = clubPlayers; var me = ClubMe();
        bool rate = clubSort != 1; var A = P.FindAll(p => rate ? p.full >= ClubMin : p.best != null); var B = P.FindAll(p => !A.Contains(p));
        int Cmp(ClubP a, ClubP b) { int c = clubSort == 0 ? Math.Round(a.avg, 1).CompareTo(Math.Round(b.avg, 1)) : clubSort == 1 ? a.best.ToPar.CompareTo(b.best.ToPar) : Math.Round(b.birdies, 1).CompareTo(Math.Round(a.birdies, 1)); return c != 0 ? c : b.rounds.CompareTo(a.rounds); }
        string Val(ClubP p) => clubSort == 0 ? (p.full > 0 ? Avg1(p.avg) : "–") : clubSort == 1 ? (p.best != null ? DiffStr(p.best.ToPar) : "–") : PerRound(p.birdies);
        A.Sort(Cmp); B.Sort((a, b) => b.rounds.CompareTo(a.rounds)); string was = null; int rank = 0;
        for (int i = 0; i < A.Count; i++) { string v = Val(A[i]); if (v != was) { rank = i + 1; was = v; } d.rows.Add(new Hud.ClubRow { id = P.IndexOf(A[i]), rank = rank.ToString(), name = A[i].name, sub = Plural(A[i].rounds, "round"), value = v, me = A[i] == me }); }
        d.split = d.rows.Count; foreach (var p in B) d.rows.Add(new Hud.ClubRow { id = P.IndexOf(p), rank = "–", name = p.name, sub = Plural(p.rounds, "round"), value = Val(p), me = p == me });
        d.splitNote = rate ? "Not ranked yet · " + ClubMin + " full rounds to join in" : "No 18-hole round yet"; d.valueHead = clubSort == 0 ? "Average to par" : clubSort == 1 ? "Best round" : "Birdies a round";
    }
    // every course's record: the ones to win (by how close you are), yours, all of them
    void ClubRecordsView(Hud.ClubData d)
    {
        var me = ClubMe(); string mk = me?.key; if (mk == null && d.seg != 2) d.seg = clubSeg = 2;
        var T = new List<KeyValuePair<string, int>>(book.Held()); T.Sort((a, b) => a.Key == mk ? -1 : b.Key == mk ? 1 : b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
        int more = 0; for (int i = 0; i < T.Count; i++) if (i < 3) d.share.Add((ClubId(T[i].Key), T[i].Key == mk ? "You" : ClubName(T[i].Key), T[i].Value)); else more += T[i].Value; d.shareMore = more;
        var win = mk == null ? new List<ClubGap>() : book.ToWin(mk); var open = new List<CourseInfo>(); foreach (var c in Courses) if (!book.rec.ContainsKey(c.id)) open.Add(c);
        d.winN = win.Count + open.Count; d.yoursN = mk == null ? 0 : book.HeldBy(mk).Count;
        Hud.ClubCourse Row(string cid, string sub) { var c = CourseOf(cid); return new Hud.ClubCourse { id = cid, name = c?.name ?? cid, town = c?.town ?? "", who = sub }; }
        if (d.seg == 0)
        {
            string at = null; void Add(string head, Hud.ClubCourse c) { if (head != at) { d.heads[d.courses.Count] = at = head; } d.courses.Add(c); }
            foreach (var g in win)
            {
                string by = ClubName(g.rec.key) + " " + DiffStr(g.rec.toPar); var c = Row(g.cid, g.mine != null ? by + " · you " + DiffStr(g.mine.toPar) : by); c.play = true; c.score = g.mine != null ? GapText(g.Shots) : "";
                Add(g.mine == null ? "You haven’t played" : g.Shots <= 3 ? "Within reach" : "Further off", c);
            }
            open.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase)); foreach (var c in open) { var r = Row(c.id, "Any full round sets it"); r.play = true; r.score = ""; Add("No record yet", r); }
            if (d.courses.Count == 0) d.none = "Every record is yours.";
        }
        else if (d.seg == 1)
        {
            var L = book.HeldBy(mk); L.Sort((a, b) => string.Compare(CName(a.cid), CName(b.cid), StringComparison.OrdinalIgnoreCase));
            foreach (var r in L) { var c = Row(r.cid, SetOn(r.at)); c.score = DiffStr(r.toPar); d.courses.Add(c); } if (L.Count == 0) d.none = "None yet. Records to win has the closest ones.";
        }
        else
        {
            foreach (var ci in Courses) { book.rec.TryGetValue(ci.id, out var r); bool mine = r != null && r.key == mk; var c = Row(ci.id, r == null ? "No rounds yet" : mine ? "Held by you" : ClubName(r.key)); c.score = r == null ? "" : DiffStr(r.toPar); c.me = mine; c.open = r != null; d.courses.Add(c); }
            d.courses.Sort((a, b) => a.open != b.open ? (a.open ? -1 : 1) : string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
        }
    }
    // a golfer: you against them, or the records they hold (Stats is their card: TheirStats.cs)
    void ClubPlayerView(Hud.ClubData d)
    {
        var p = clubPlayers.Find(x => x.key == clubWho); if (p == null) { d.page = clubPage = ""; ClubFront(d); return; }
        var me = ClubMe(); bool own = me == p; if ((own || me == null) && clubTheirs == 0) clubTheirs = 1; d.seg = clubTheirs; d.who = p.name; d.own = own; d.versus = !own && me != null; d.recSort = clubRecSort;
        var held = book.HeldBy(p.key); d.yoursN = held.Count;
        if (clubTheirs == 0)
        {
            var v = book.Versus(me.key, p.key); int mh = book.HeldBy(me.key).Count;
            void Bar(string label, double a, double b, string at, string bt, float f) => d.bars.Add((label, at, bt, f));
            if (v.dayA + v.dayB + v.dayTied > 0) Bar(v.dayTied > 0 ? "Dailies won · " + v.dayTied + " tied" : "Dailies won", v.dayA, v.dayB, v.dayA.ToString(), v.dayB.ToString(), Part(v.dayA, v.dayB));
            Bar("Records held", mh, held.Count, mh.ToString(), held.Count.ToString(), Part(mh, held.Count));
            if (me.full > 0 && p.full > 0) Bar("Average to par", me.avg, p.avg, Avg1(me.avg), Avg1(p.avg), .5f + Mathf.Clamp((float)(p.avg - me.avg) / 20, -.4f, .4f));
            if (v.betterA + v.betterB + v.betterTied > 0) Bar("Better on courses you’ve both played", v.betterA, v.betterB, v.betterA.ToString(), v.betterB.ToString(), Part(v.betterA, v.betterB));
            foreach (var q in v.last) d.days.Add((CName(q.a.cid), DayNice(q.day), DiffStr(q.a.toPar), DiffStr(q.b.toPar), q.a.strokes.CompareTo(q.b.strokes)));
            if (v.hotCid != null) d.hot = (v.hotCid, CName(v.hotCid), "The record has changed hands " + v.swaps + " times");
            return;
        }
        ClubGap G(ClubRound r) => new ClubGap { cid = r.cid, rec = r, mine = me == null || own ? null : book.Best(me.key, r.cid) };
        held.Sort((a, b) => { int c = clubRecSort == 0 && d.versus ? G(a).Shots.CompareTo(G(b).Shots) : clubRecSort == 2 ? 0 : string.CompareOrdinal(b.at, a.at); return c != 0 ? c : string.Compare(CName(a.cid), CName(b.cid), StringComparison.OrdinalIgnoreCase); });
        foreach (var r in held) { var g = G(r); var ci = CourseOf(r.cid); d.courses.Add(new Hud.ClubCourse { id = r.cid, name = CName(r.cid), town = ci?.town ?? "", who = SetOn(r.at), score = DiffStr(r.toPar), sub = !d.versus ? null : g.mine == null ? "not played" : "you " + DiffStr(g.mine.toPar) }); }
        if (held.Count == 0) d.none = own ? "You don’t hold a record yet." : "No records held right now.";
    }
    static float Part(int a, int b) => a + b == 0 ? .5f : a / (float)(a + b);

    // ---------- the taps ----------
    void ClubGo(string page) { clubPage = page; clubQuery = ""; RefreshHome(false); }
    bool ClubEvent(string e)
    {
        if (!e.StartsWith("club:")) return false; e = e.Substring(5); Action back = () => { hud.HidePaper(); if (homeUp) RefreshHome(true); };
        if (e.StartsWith("q:")) { clubQuery = e.Substring(2); return true; }
        if (e.StartsWith("sort:")) { clubSort = int.Parse(e.Substring(5)); RefreshHome(true); return true; }
        if (e.StartsWith("recsort:")) { clubRecSort = int.Parse(e.Substring(8)); RefreshHome(true); return true; }
        if (e.StartsWith("course:")) { OpenRecords(e.Substring(7)); return true; }
        if (e.StartsWith("play:")) { ClubPlay(e.Substring(5)); return true; }
        if (e == "retry") { clubErr = false; RefreshHome(true); return true; }
        if (e == "records") { clubSeg = 0; ClubGo("records"); return true; }
        if (e == "rankings" || e == "news" || e == "months") { ClubGo(e); return true; }
        if (e == "back") { ClubGo(clubPage == "player" && clubFrom != null ? clubFrom : ""); return true; }
        if (e.StartsWith("p:"))
        {   // a golfer: you against them, or your own records
            int i = int.Parse(e.Substring(2)); if (clubPlayers == null || i < 0 || i >= clubPlayers.Count) return true;
            if (clubPage != "player") clubFrom = clubPage; clubWho = clubPlayers[i].key; clubTheirs = 0; clubRecSort = 0; ClubGo("player"); return true;
        }
        if (e.StartsWith("seg:"))
        {
            int k = int.Parse(e.Substring(4));
            if (clubPage == "player" && k == 2) { var p = clubPlayers?.Find(x => x.key == clubWho); if (p != null) OpenTheirStats(new Row { name = p.name, pid = p.pid }, back); return true; }
            if (clubPage == "player") clubTheirs = k; else clubSeg = k; RefreshHome(true); return true;
        }
        if (e.StartsWith("round:") || e.StartsWith("watch:"))
        {   // a round in the news: its card, or straight to its replay
            int i = int.Parse(e.Substring(6)); if (book == null || i < 0 || i >= book.news.Count) return true; var r = book.news[i].r;
            var hs = new int[18]; for (int k = 0; k < 18 && r.holes != null && k < r.holes.Length; k++) hs[k] = r.holes[k];
            TheirRound(new RecRow { name = ClubName(r.key), pid = r.pid, day = r.day, at = r.at, id = r.id, strokes = r.strokes, toPar = r.toPar, holes = hs }, r.cid, back, null, false, e[0] == 'w');
        }
        return true;
    }
    // straight to a round there: the course (downloaded first if it isn't on the phone), then the tees; one already going there is on the Play tab
    void ClubPlay(string id)
    {
        if (CourseOf(id) == null) return; if (!CourseStore.Ready(id)) { AskDownload(id, () => ClubPlay(id)); return; }
        if (id != CourseId) SetCourse(id); newArmed = false; homeState = null; homeHoles = false; homeTab = "play"; RefreshHome(false);
        if (LoadSave(id) == null) PickTees(() => { HideHome(); NewRound(); });
    }
}
