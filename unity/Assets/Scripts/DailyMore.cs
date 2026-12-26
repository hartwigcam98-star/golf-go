using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/* The daily round's other two views (daily-round.js calDraw / calDetail, a-golfer-s-daily.js dailyAllTime), beside the day's
   leaderboard as tabs: Day · Calendar · All-time.
     Calendar   a month at a time (from Oct 2026 to 60 days ahead): each day's course picture, "?" for the days still to come,
                your score on the days you played; tap a day for who won it (or that you did), then its leaderboard
     All-time   every daily round ever posted, one row a golfer: wins, rounds, average to par, best round; most wins first */
public partial class HoleTest
{
    static readonly string[] DailyTabs = { "Day", "Calendar", "All-time" };
    string calSel; string calMonth; Dictionary<string, Dictionary<string, List<Row>>> calRows = new Dictionary<string, Dictionary<string, List<Row>>>(); int calTok;
    void DailyTab(int k, string day)
    {
        boardTok++;
        if (k == 0) OpenBoard(day ?? DailyDay());
        else if (k == 1) OpenCalendar(day ?? DailyDay());
        else OpenAllTime();
    }

    // ---------- the calendar ----------
    void OpenCalendar(string sel) { calSel = sel; calMonth = sel.Substring(0, 7); ShowCalendarNow(); }
    IEnumerator CalFetch(string m, int tok)
    {
        int y = int.Parse(m.Substring(0, 4)), mo = int.Parse(m.Substring(5, 2)); string a = m + "-01", b = m + "-" + DateTime.DaysInMonth(y, mo).ToString("00");
        Dictionary<string, List<Row>> by = null;
        yield return Online.Rest("GET", "daily_scores?select=day,name,strokes,to_par,player_id&day=gte." + a + "&day=lte." + b + "&order=strokes.asc,created_at.asc&limit=5000", null, (c, t) =>
        {
            if (c != 200) return;
            try
            {
                by = new Dictionary<string, List<Row>>(); var seen = new HashSet<string>();
                foreach (var o in (List<object>)GolfGo.Sim.MiniJson.Parse(t))
                {
                    var j = (Dictionary<string, object>)o; string day = j["day"]?.ToString(); if (day == null) continue;
                    var r = new Row { name = Names.Shown(j["name"]?.ToString()), pid = j["player_id"]?.ToString() ?? "", strokes = Convert.ToInt32(j["strokes"]), toPar = Convert.ToInt32(j["to_par"]) };
                    if (Names.Hidden(r.pid) || !seen.Add(day + "|" + PKey(r))) continue; if (!by.TryGetValue(day, out var L)) by[day] = L = new List<Row>(); L.Add(r);
                }
            }
            catch (Exception e) { Debug.Log("[cal] " + e.Message); by = null; }
        });
        if (by != null) calRows[m] = by;
        if (tok == calTok && hud.ChoiceOpen && calMonth == m) ShowCalendarNow(false);
    }
    void ShowCalendarNow(bool fetch = true)
    {
        string today = DailyDay(), last = DayShift(today, 60), m = calMonth; int y = int.Parse(m.Substring(0, 4)), mo = int.Parse(m.Substring(5, 2));
        calRows.TryGetValue(m, out var rows); var me = DailyToday();
        var c = new Hud.Cal { eyebrow = "Daily round", title = "Calendar", tabs = DailyTabs, tabOn = 1, month = new DateTime(y, mo, 15).ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture),
            prevOn = string.CompareOrdinal(m, DailyStart.Substring(0, 7)) > 0, nextOn = string.CompareOrdinal(m, last.Substring(0, 7)) < 0, wd0 = (int)new DateTime(y, mo, 1).DayOfWeek };
        for (int i = 1; i <= DateTime.DaysInMonth(y, mo); i++)
        {
            string day = m + "-" + i.ToString("00"); bool ok = string.CompareOrdinal(day, DailyStart) >= 0 && string.CompareOrdinal(day, last) <= 0, fut = string.CompareOrdinal(day, today) > 0;
            string cid = ok && !fut ? DailyCourse(day) : null; string sc = null;
            if (rows != null && rows.TryGetValue(day, out var R)) { var mine = R.Find(PMine); if (mine != null) sc = DiffStr(mine.toPar); }
            if (day == today && me != null && me.done && sc == null) sc = DiffStr(me.toPar);
            c.cells.Add(new Hud.CalCell { day = day, n = i, off = !ok, mystery = ok && fut, pic = cid != null ? Resources.Load<Texture2D>(cid + "/hero") : null, today = day == today, sel = day == calSel, score = sc });
        }
        {   // calDetail
            string day = calSel; bool fut = string.CompareOrdinal(day, today) > 0; string cid = fut ? null : DailyCourse(day); var ci = cid != null ? CourseOf(cid) : null;
            int n = DailyNum(day) - DailyNum(today);
            c.dMystery = fut; c.dPic = cid != null ? Resources.Load<Texture2D>(cid + "/hero") : null;
            c.dWhen = (n == 0 ? "Today" : n == 1 ? "Tomorrow" : n == -1 ? "Yesterday" : DateTime.Parse(day, System.Globalization.CultureInfo.InvariantCulture).ToString("dddd", System.Globalization.CultureInfo.InvariantCulture)) + " · " + DayNice(day);
            c.dName = fut ? "Mystery course" : ci?.name ?? (cid != null ? CourseTitle(cid) : "");
            string info = fut ? "Revealed on the day" : ci?.town ?? "";
            List<Row> R = null; if (calRows.TryGetValue(day.Substring(0, 7), out var mr)) mr.TryGetValue(day, out R);
            if (n > 0) info += " · in " + n + (n == 1 ? " day" : " days");
            else if (R != null && R.Count > 0)
            {
                int best = R[0].strokes; var w = R.FindAll(r => r.strokes == best); bool meW = w.Exists(PMine); var mine = R.Find(PMine);
                info = (meW ? (n == 0 ? (w.Count > 1 ? "You’re tied for the lead" : "You’re leading") : (w.Count > 1 ? "You tied for the win" : "You won")) : (n == 0 ? "Leading: " : "Won by ") + w[0].name + (w.Count > 1 ? " +" + (w.Count - 1) : ""))
                    + " " + DiffStr(w[0].toPar) + " · " + R.Count + (R.Count == 1 ? " golfer" : " golfers") + (mine != null && !meW ? " · you " + DiffStr(mine.toPar) : "");
            }
            else if (n < 0 && rows != null) info += " · nobody played this day";
            c.dInfo = info;
            var bt = new List<string>();
            if (n == 0 && !(me != null && me.done)) bt.Add(me != null && (me.hi > 0 || me.mid) ? "!Continue today’s round" : "!Play today’s round");
            if (n <= 0) bt.Add(n == 0 ? "~Today’s leaderboard" : "~Leaderboard");
            bt.Add("_Back"); c.buttons = bt.ToArray();
        }
        var btns = c.buttons;
        hud.ShowCalendar(c, e =>
        {
            SFX?.Tick();
            if (e.StartsWith("tab:")) { DailyTab(int.Parse(e.Substring(4)), calSel); return; }
            if (e == "prev" || e == "next")
            {
                var d0 = new DateTime(y, mo, 1).AddMonths(e == "prev" ? -1 : 1); calMonth = d0.ToString("yyyy-MM");
                string first = calMonth + "-01"; calSel = string.CompareOrdinal(first, DailyStart) < 0 ? DailyStart : first; ShowCalendarNow(); return;
            }
            if (e.StartsWith("day:")) { calSel = e.Substring(4); ShowCalendarNow(false); return; }
            var a = btns[int.Parse(e.Substring(4))].Substring(1); calTok++;
            if (a.EndsWith("round")) { hud.HidePaper(); DailyPlay(); }
            else if (a.EndsWith("eaderboard")) OpenBoard(calSel);
            else { hud.HidePaper(); if (homeUp) RefreshHome(true); else ShowHome(); }
        });
        if (fetch && rows == null) StartCoroutine(CalFetch(m, ++calTok));
    }

    // ---------- all-time ----------
    class AllRow { public string key, name, bestCourse; public int n, w, tp, bestToPar = int.MaxValue; public HashSet<string> pids = new HashSet<string>(); public float avg; }
    List<AllRow> allRows; bool allErr; int allDays;
    void OpenAllTime() { allRows = null; allErr = false; ShowAllTime(); StartCoroutine(AllFetch(++boardTok)); }
    IEnumerator AllFetch(int tok)
    {
        List<(string day, string course, Row r)> rows = null;
        yield return Online.Rest("GET", "daily_scores?select=day,course,name,strokes,to_par,player_id&order=day.asc&limit=5000", null, (c, t) =>
        {
            if (c != 200) return;
            try
            {
                rows = new List<(string, string, Row)>();
                foreach (var o in (List<object>)GolfGo.Sim.MiniJson.Parse(t))
                {
                    var j = (Dictionary<string, object>)o;
                    rows.Add((j["day"]?.ToString(), j["course"]?.ToString(), new Row { name = Names.Shown(j["name"]?.ToString()), pid = j["player_id"]?.ToString() ?? "", strokes = Convert.ToInt32(j["strokes"]), toPar = Convert.ToInt32(j["to_par"]) }));
                }
            }
            catch (Exception e) { Debug.Log("[alltime] " + e.Message); rows = null; }
        });
        if (tok != boardTok || !hud.ChoiceOpen) yield break;
        if (rows == null) { allErr = true; allRows = new List<AllRow>(); ShowAllTime(); yield break; }
        var best = new Dictionary<string, int>(); foreach (var x in rows) best[x.day] = best.TryGetValue(x.day, out var v) ? Math.Min(v, x.r.strokes) : x.r.strokes;
        rows.Sort((p, q) => p.r.strokes.CompareTo(q.r.strokes)); var k1 = new HashSet<string>(); var keep = new List<(string day, string course, Row r)>();
        foreach (var x in rows) if (!Names.Hidden(x.r.pid) && k1.Add(x.day + "|" + PKey(x.r))) keep.Add(x);   // (each golfer's best round of each day)
        var P = new Dictionary<string, AllRow>();
        foreach (var x in keep)
        {
            string k = PKey(x.r); if (!P.TryGetValue(k, out var p)) P[k] = p = new AllRow { key = k };
            p.pids.Add(x.r.pid); p.name = x.r.name; p.n++; p.tp += x.r.toPar; if (x.r.strokes == best[x.day]) p.w++;
            if (x.r.toPar < p.bestToPar) { p.bestToPar = x.r.toPar; p.bestCourse = x.course; }
        }
        allRows = new List<AllRow>(P.Values); foreach (var p in allRows) p.avg = (float)p.tp / p.n;
        allRows.Sort((a, b) => b.w != a.w ? b.w.CompareTo(a.w) : a.avg != b.avg ? a.avg.CompareTo(b.avg) : b.n.CompareTo(a.n));
        allDays = best.Count; ShowAllTime();
    }
    void ShowAllTime()
    {
        var bd = new Hud.Board { eyebrow = "Daily round", title = "All-time", tabs = DailyTabs, tabOn = 2, nav = false, date = "Every daily round since " + DayNice(DailyStart), head = "Golfer · best round                    Wins   Avg" };
        if (allRows == null) bd.empty = "Loading…";
        else if (allErr) bd.empty = "Couldn’t load the standings. Check your connection.";
        else
        {
            for (int i = 0; i < allRows.Count; i++)
            {
                var p = allRows[i]; bool mine = p.pids.Contains(Online.Pid) || PMine(new Row { name = p.name, pid = "" }); float a = Mathf.Round(p.avg * 10) / 10;
                string cn = p.bestCourse != null ? CourseOf(p.bestCourse)?.name ?? CourseTitle(p.bestCourse) : "";
                bd.rows.Add(((i + 1).ToString(), p.name + "  · " + p.n + (p.n == 1 ? " rd" : " rds") + " · best " + DiffStr(p.bestToPar), p.w.ToString(), a == 0 ? "E" : a > 0 ? "+" + a.ToString("0.0") : "−" + (-a).ToString("0.0"), mine, false));
            }
            bd.empty = "No daily rounds posted yet.";
            bd.status = allDays > 0 ? allDays + (allDays == 1 ? " day played" : " days played") + " · most wins first, then the best average" : "";
        }
        bd.buttons = new[] { "_Back" };
        hud.ShowBoard(bd, e =>
        {
            SFX?.Tick();
            if (e.StartsWith("tab:")) { DailyTab(int.Parse(e.Substring(4)), null); return; }
            if (e.StartsWith("btn:")) { hud.HidePaper(); boardTok++; if (homeUp) RefreshHome(true); else ShowHome(); }
        });
    }
}
