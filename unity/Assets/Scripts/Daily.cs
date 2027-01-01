using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

/* The daily round (daily-round.js): one course a day for everyone, web and app alike, with the same pins, wind and weather; one
   official attempt; the online leaderboard (daily_scores).
     the day       America/Chicago's date (dailyDay), its number (days since 1970: dailyNum)
     the course    Resources/daily.json, made from the web's own dailyCourse (export_daily.js), and the newest copy fetched from the
                   repo on launch, so a course the web adds later is picked up without a new build
     the round     dailySeed = dailyNum × 7919; the pins pinIndex((dailySeed|0)×31 + i×7919 + 17), the wind holeWind(dailySeed),
                   its per-stroke shift from rng(dailySeed + hole×131 + strokes×7919), the weather rng(dailyNum×31+7) of the four
                   (dailyWeather); saved on its own (PlayerPrefs "daily"), so the Quick play round keeps its place
     the score     posted at the end (strokes, to par, the 18 holes) with this phone's player id and the name; a round that couldn't be
                   posted (no signal) is kept and posted next time ("daily-owed")
   The web's sign-in (the emailed code) is off for everyone there too (AUTH_REQUIRED false), so the app posts as a player id. */
public partial class HoleTest
{
    bool daily; string dailyDayCur; int dailySeed;
    const string DailyStart = "2026-10-01";
    static readonly string[] PlayerMerge = { "cam", "pappa", "ogtwig" };   // the web's PLAYER_MERGE (the same golfer on more than one id)

    // ---- the day ----
    static string DailyDay()
    {
        DateTime now = DateTime.UtcNow;
        foreach (var id in new[] { "America/Chicago", "Central Standard Time" })
            try { var tz = TimeZoneInfo.FindSystemTimeZoneById(id); return TimeZoneInfo.ConvertTimeFromUtc(now, tz).ToString("yyyy-MM-dd"); } catch { }
        return now.AddHours(-6).ToString("yyyy-MM-dd");
    }
    static int DailyNum(string day) { var p = day.Split('-'); return (int)Math.Round((new DateTime(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2]), 0, 0, 0, DateTimeKind.Utc) - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays); }
    static string DayShift(string day, int k) { var p = day.Split('-'); return new DateTime(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2])).AddDays(k).ToString("yyyy-MM-dd"); }
    static string DayNice(string day) { var p = day.Split('-'); return new DateTime(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2])).ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture); }
    static string DayLong(string day) { var p = day.Split('-'); return new DateTime(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2])).ToString("ddd, MMM d", System.Globalization.CultureInfo.InvariantCulture); }
    static string Ordinal(int n) { int m = n % 100; string s = m >= 11 && m <= 13 ? "th" : n % 10 == 1 ? "st" : n % 10 == 2 ? "nd" : n % 10 == 3 ? "rd" : "th"; return n + s; }

    // ---- the schedule ----
    [Serializable] class Sched { public string from, made; public string[] days; }
    static Sched sched;
    static string SchedPath => System.IO.Path.Combine(Application.persistentDataPath, "daily.json");
    static Sched SchedParse(string t) { try { var s = JsonUtility.FromJson<Sched>(t); return s != null && s.from == DailyStart && s.days != null && s.days.Length > 0 ? s : null; } catch { return null; } }
    static Sched Schedule
    {
        get
        {
            if (sched != null) return sched;
            var ta = Resources.Load<TextAsset>("daily"); sched = ta ? SchedParse(ta.text) : null;
            try { if (System.IO.File.Exists(SchedPath)) { var s = SchedParse(System.IO.File.ReadAllText(SchedPath)); if (s != null && (sched == null || string.CompareOrdinal(s.made ?? "", sched.made ?? "") >= 0)) sched = s; } } catch { }
            return sched;
        }
    }
    static string DailyCourse(string day)
    {
        var s = Schedule; if (s == null) return null; int k = DailyNum(day) - DailyNum(s.from);
        return k >= 0 && k < s.days.Length ? s.days[k] : null;
    }
    // the newest schedule from the repo (made again whenever the web's daily code or course list changes)
    IEnumerator SchedFetch()
    {
        using (var r = UnityWebRequest.Get("https://raw.githubusercontent.com/hartwigcam98-star/golf-go/main/unity/Assets/Resources/daily.json"))
        {
            r.timeout = 20; yield return r.SendWebRequest();
            if (r.result != UnityWebRequest.Result.Success) yield break;
            var s = SchedParse(r.downloadHandler.text); var cur = Schedule;
            if (s == null || (cur != null && string.CompareOrdinal(s.made ?? "", cur.made ?? "") < 0)) yield break;
            // past days never change: keep the copy we have if the new one disagrees about any day before today
            // (today itself may change: Dec 8 2026 was switched to Fox Hollow that morning; a round already started on the old course starts over)
            int today = DailyNum(DailyDay()) - DailyNum(DailyStart);
            if (cur != null) for (int k = 0; k < today && k < cur.days.Length && k < s.days.Length; k++) if (cur.days[k] != s.days[k]) { Debug.Log("[daily] fetched schedule differs on day " + k + ": kept ours"); yield break; }
            try { System.IO.File.WriteAllText(SchedPath, r.downloadHandler.text); } catch { }
            sched = s; if (homeUp) RefreshHome(true);
        }
    }

    // ---- the saved daily round ----
    [Serializable] class DailySave { public int v = 1, hi, strokes, total, toPar; public string day, cid; public int[] scores, pars; public float bx, by, px, py, windA, windMph; public bool mid, done, posted, bur; public Pend pend; }
    static DailySave LoadDaily(string key = "daily")
    {
        try { var j = PlayerPrefs.GetString(key, ""); if (j == "") return null; var d = JsonUtility.FromJson<DailySave>(j); return d != null && d.v == 1 && d.scores != null && d.scores.Length == 18 && d.pars != null && d.pars.Length == 18 ? d : null; }
        catch { return null; }
    }
    static void StoreDaily(DailySave d, string key = "daily") { try { if (d == null) PlayerPrefs.DeleteKey(key); else PlayerPrefs.SetString(key, JsonUtility.ToJson(d)); PlayerPrefs.Save(); } catch { } }
    // today's saved round (null: none yet today); a finished round from an earlier day that never posted is set aside to post later
    static DailySave DailyToday()
    {
        var d = LoadDaily(); if (d == null) return null; string day = DailyDay();
        if (d.day == day) return d;
        if (d.done && !d.posted && LoadDaily("daily-owed") == null) { StoreDaily(d, "daily-owed"); ShotMove("daily", "owed"); }
        return null;
    }
    void SaveDaily(bool holeDone, Pend pend = null)
    {
        var d = LoadDaily(); if (d == null || d.day != dailyDayCur) return;
        d.hi = holeDone ? hi + 1 : hi; d.strokes = holeDone ? 0 : strokes; d.scores = (int[])scores.Clone(); d.pars = (int[])pars.Clone();
        d.bx = b.x; d.by = b.y; d.px = prev.x; d.py = prev.y; d.windA = (float)windA; d.windMph = (float)windMph; d.mid = !holeDone && (strokes > 0 || pend != null); d.bur = !holeDone && buried; d.pend = pend;
        StoreDaily(d);
    }
    int DailyPinSeed(int i) => unchecked(dailySeed * 31 + i * 7919 + 17);
    Func<double> DailyShiftRng() { var r = new GolfGo.Sim.Rng(unchecked(dailySeed + hi * 131 + strokes * 7919)); return r.Next; }

    // ---- the home screen's Daily tab ----
    void DailyHome(Hud.HomeData d)
    {
        string day = DailyDay(), cid = DailyCourse(day); var me = DailyToday(); var ci = cid != null ? CourseOf(cid) : null;
        d.dailyHold = DailyOwner;
        d.dailyName = ci?.name ?? (cid == null ? "No course today" : CourseTitle(cid)); d.dailyHero = cid != null ? Resources.Load<Texture2D>(cid + "/hero") : null;
        d.dailyBtn = cid != null && (ci == null || (!CourseStore.Ready(cid) && !CourseStore.Known(cid))) ? "Today’s course: not in the app yet" : me != null && me.done ? "Today’s leaderboard" : me != null && (me.hi > 0 || me.mid) ? "Continue today’s round" : "Play today’s round";
        d.dailySub = DayNice(day) + " · " + (me != null && me.done ? "You shot " + me.total + " (" + DiffStr(me.toPar) + ")" : me != null && (me.hi > 0 || me.mid) ? "In progress · hole " + (me.hi + 1) : "Same course for everyone today");
        if (cid != null && ci == null) d.dailyNote = "Today’s course isn’t in the app yet: play it on the web version today.";
        else if (ci != null && !CourseStore.Ready(cid)) d.dailyNote = CourseStore.Known(cid) ? "First time on this course: a " + CourseStore.MB(CourseStore.Size(cid)) + " download." : "Today’s course comes in a later build.";
        else d.dailyNote = "One official round a day. Your Quick play round stays saved.";
    }
    /* the owner's reset (home-screen.js, by player id, not name): on Cam's phones, holding Daily round for 2.5 s clears today's
       saved round on this phone so it can be played again. Nothing on screen hints at it; for anyone else the button works as normal.
       A round already posted stays on the leaderboard (each golfer shows once, with their best), as on the web. */
    static readonly string[] DailyOwners = { "pnjxmivs3mx0wzb1u", "p5sa6c8gmmuvyzitv", "p266y26e7muq7fyur" };   // (the app on Cam's phone; the web's two)
    static bool DailyOwner => Array.IndexOf(DailyOwners, Online.Pid) >= 0;
    void DailyReset()
    {
        if (!DailyOwner) return; var d = LoadDaily(); if (d != null && d.day == DailyDay()) StoreDaily(null);
        try { if (System.IO.File.Exists(ShotPath("daily"))) System.IO.File.Delete(ShotPath("daily")); } catch { }
        SFX?.Tick(); hud.Toast("DAILY ROUND", "Today’s round has been reset on this phone", Hud.Mint); if (homeUp) RefreshHome(true);
    }
    static string CourseTitle(string id) => id == "tiburon" ? "Tiburón" : id;

    // ---- dailyPlay: start or carry on today's round ----
    void DailyPlay()
    {
        string day = DailyDay(), cid = DailyCourse(day);
        if (cid == null) { hud.Toast("NO DAILY", "Today’s course isn’t set yet", Hud.Coral); return; }
        var me = DailyToday();
        if (me != null && me.done) { OpenBoard(day); return; }
        if (CourseOf(cid) == null)
        {
            hud.ShowPaper(new Hud.Paper { eyebrow = "Daily round · " + DayNice(day), title = CourseTitle(cid), note = "Today’s daily is on a course that isn’t in the app yet. Play it on the web version today; the leaderboard is the same.", buttons = new[] { "~Leaderboard", "_Back" } },
                k => { if (k == 0) OpenBoard(day); else if (homeUp) RefreshHome(true); });
            return;
        }
        if (!CourseStore.Ready(cid) && !CourseStore.Known(cid))
        {   // (its download isn't up yet: say so on a card, not a toast that's easy to miss)
            hud.ShowPaper(new Hud.Paper { eyebrow = "Daily round · " + DayNice(day), title = CourseOf(cid).name, note = "Today’s course isn’t downloadable in the app yet: it comes with the next build. Play today’s daily on the web version; the leaderboard is the same.", buttons = new[] { "~Leaderboard", "_Back" } },
                k => { if (k == 0) OpenBoard(day); else if (homeUp) RefreshHome(true); });
            return;
        }
        if (!CourseStore.Ready(cid)) { AskDownload(cid, DailyPlay); return; }
        if (Online.Name == "") { NameForm(DailyPlay); return; }
        if (me != null && me.cid != cid) me = null;   // the day's course changed after this round started: start over on the new one
        if (me == null) { me = new DailySave { day = day, cid = cid, scores = new int[18], pars = new int[18] }; StoreDaily(me); }
        HideHome(); CancelInvoke(); hud.HideChoice(); hud.HidePaper(); cardUp = false;
        daily = true; practice = false; dailyDayCur = day; dailySeed = unchecked(DailyNum(day) * 7919); roundSeed = dailySeed;
        SetCourse(me.cid);
        int wx = (int)Math.Floor(new GolfGo.Sim.Rng(unchecked(DailyNum(day) * 31 + 7)).Next() * 4) % 4;   // dailyWeather
        if (gLook != null && gLook.Ok) Try("weather", () => gLook.Weather(Mathf.Clamp(wx, 0, GolfGoLook.WX.Length - 1)));
        roundDiff = 0; holesDone = 0;
        for (int k = 0; k < 18; k++) { scores[k] = me.scores[k]; pars[k] = me.pars[k]; if (scores[k] > 0) { roundDiff += scores[k] - pars[k]; holesDone++; } }
        int h0 = Mathf.Clamp(me.hi, 0, 17); var pend = me.pend != null && me.pend.on ? me.pend : null;
        if (me.mid && (me.strokes > 0 || pend != null))
        {
            resuming = true; LoadHole(h0); resuming = false;   // (LoadHole saves the hole's start: the stroke and any swing in the air go back below)
            if (me.strokes > 0)
            {
                strokes = me.strokes; b = new Vector2(me.bx, me.by); prev = new Vector2(me.px, me.py); bY = D.H(b.x, b.y); fromLie = Lie0; buried = me.bur;
                windA = me.windA; windMph = me.windMph; var o = RD.Prepare(b.x, b.y, buried, windA, windMph); aim = (float)o.aim; ci = o.club; stype = o.stype;
                PrepareShot(false); camPos = Vector3.zero;
            }
            SaveDaily(false, pend);
            if (!PendResume(pend)) hud.Toast("WELCOME BACK", "Daily round · hole " + (h0 + 1), Hud.Mint);
        }
        else LoadHole(h0);
    }
    void DailyFinish()
    {
        var d = LoadDaily(); if (d == null || d.day != dailyDayCur) return;
        d.scores = (int[])scores.Clone(); d.pars = (int[])pars.Clone(); d.done = true; d.mid = false; d.total = Total(); d.toPar = roundDiff; StoreDaily(d);
        StartCoroutine(DailyPost(d, "daily", ok => { if (ok) hud.Toast("POSTED", "Today’s leaderboard", Hud.Mint); }));
    }
    // dailySend / dailyPost: posted, or already there (409: this player has today's round); a 4xx other than that drops an owed round
    IEnumerator DailyPost(DailySave d, string key, Action<bool> done = null)
    {
        string Body(string shots)
        {
            var o = new Online.Obj().S("day", d.day).S("course", d.cid).S("player_id", Online.Pid).S("name", Online.Name == "" ? "Golfer" : Online.Name)
                .N("strokes", d.total).N("to_par", d.toPar).Ints("holes", d.scores);
            if (shots != null) o.Raw("shots", shots); return o.ToString();
        }
        string sh = ShotsBody(key == "daily-owed" ? "owed" : "daily", "d:" + d.day, golferId);
        long code = 0; yield return Online.Rest("POST", "daily_scores", Body(sh), (c, t) => { code = c; if (c >= 400 && c != 409) Debug.Log("[daily] post " + c + " " + t); });
        if (sh != null && code != 0 && !(code >= 200 && code < 300) && code != 409) yield return Online.Rest("POST", "daily_scores", Body(null), (c, t) => { code = c; });   // (the shots turned down: the score alone)
        bool ok = code >= 200 && code < 300 || code == 409; if (ok) { tallyOld = true; clubAt = -9999; }   // (a daily round can set a course record: Records.cs)
        if (ok || (key == "daily-owed" && code >= 400 && code < 500))
        {
            var cur = LoadDaily(key); if (cur != null && cur.day == d.day) { if (key == "daily-owed") StoreDaily(null, key); else { cur.posted = true; StoreDaily(cur, key); } }
        }
        done?.Invoke(ok);
    }
    // on launch: post anything finished but not yet posted (the web's dailyOwed)
    void DailyOwed()
    {
        var d = DailyToday(); if (d != null && d.done && !d.posted) StartCoroutine(DailyPost(d, "daily"));
        var o = LoadDaily("daily-owed"); if (o != null) StartCoroutine(DailyPost(o, "daily-owed"));
    }

    // ---- the name card (#dName) ----
    void NameForm(Action then)
    {
        string day = DailyDay(), cid = DailyCourse(day);
        var f = new Hud.Form
        {
            eyebrow = "Daily round · " + DayNice(day), title = CourseOf(cid)?.name ?? "Daily round",
            note = "Pick the name for the leaderboard. Everyone plays the same course, pins and wind today.",
            fields = { new Hud.Field { label = "Your name", placeholder = "Your name", value = Online.Name, max = 16 } }, buttons = new[] { "!Tee off", "_Back" }
        };
        hud.ShowForm(f, (k, v) =>
        {
            if (k == 1) { hud.HidePaper(); if (homeUp) RefreshHome(true); return; }
            var n = Online.Clean(v.Value(0), 16); if (n == "") { v.Status("Add a name first.", -1); return; }
            Online.Name = n; hud.HidePaper(); then?.Invoke();
        });
    }

    // ---- the leaderboard (#dBoard): a day's scores, best first, each golfer once ----
    class Row { public string name, pid, course; public int strokes, toPar; public int[] holes; }
    string boardDay; List<Row> boardRows; int boardTok;
    /* back: opened from the pause card in the middle of the daily (Pappa, Dec 31). That day's scores only: no other days or tabs, no golfer's
       card and no replay (a replay would take the place of the round being played), and every way out goes back to the pause card. */
    Action boardBack;
    void OpenBoard(string day, Action back = null) { boardBack = back; boardDay = day; boardRows = null; ShowBoardNow(); StartCoroutine(BoardFetch(day, ++boardTok)); }
    IEnumerator BoardFetch(string day, int tok)
    {
        var me = DailyToday(); if (me != null && me.done && !me.posted) yield return DailyPost(me, "daily");
        List<Row> rows = null; long code = 0;
        yield return Online.Rest("GET", "daily_scores?select=name,strokes,to_par,player_id,holes,course&day=eq." + day + "&order=strokes.asc,created_at.asc&limit=300", null, (c, t) =>
        {
            code = c; if (c != 200) return;
            try
            {
                rows = new List<Row>(); var seen = new HashSet<string>();
                foreach (var o in (List<object>)GolfGo.Sim.MiniJson.Parse(t))
                {
                    var j = (Dictionary<string, object>)o; var r = new Row { name = j.TryGetValue("name", out var n) && n != null ? n.ToString() : "Golfer", pid = j.TryGetValue("player_id", out var p) && p != null ? p.ToString() : "", course = j.TryGetValue("course", out var cc) && cc != null ? cc.ToString() : null };
                    r.strokes = j.TryGetValue("strokes", out var s) && s != null ? Convert.ToInt32(s) : 0; r.toPar = j.TryGetValue("to_par", out var tp) && tp != null ? Convert.ToInt32(tp) : 0;
                    if (j.TryGetValue("holes", out var h) && h is List<object> hl) { r.holes = new int[18]; for (int i = 0; i < 18 && i < hl.Count; i++) r.holes[i] = hl[i] == null ? 0 : Convert.ToInt32(hl[i]); }
                    string key = PKey(r); if (seen.Add(key)) rows.Add(r);   // pBest: rows come best first
                }
            }
            catch (Exception e) { Debug.Log("[daily] board parse " + e.Message); rows = null; }
        });
        if (tok != boardTok || boardDay != day || !hud.ChoiceOpen) yield break;
        boardRows = rows ?? new List<Row>(); boardErr = rows == null; ShowBoardNow();
    }
    bool boardErr;
    static string PKey(Row r) { var n = (r.name ?? "").Trim().ToLowerInvariant(); return Array.IndexOf(PlayerMerge, n) >= 0 ? "n:" + n : r.pid; }
    static bool PMine(Row r) { if (r.pid == Online.Pid) return true; var me = Online.Name.Trim().ToLowerInvariant(); return Array.IndexOf(PlayerMerge, me) >= 0 && PKey(r) == "n:" + me; }
    void ShowBoardNow()
    {
        string today = DailyDay(), day = boardDay ?? today, cid = DailyCourse(day); bool isToday = day == today; var me = DailyToday();
        if (boardRows != null && boardRows.Count > 0 && boardRows[0].course != null) cid = boardRows[0].course;
        var bd = new Hud.Board
        {
            eyebrow = "Daily round · " + DayNice(day), title = cid != null ? CourseOf(cid)?.name ?? CourseTitle(cid) : "Daily round",
            tabs = DailyTabs, tabOn = 0, date = isToday ? "Today · " + DayNice(day) : DayLong(day), prevOn = string.CompareOrdinal(day, DailyStart) > 0, nextOn = string.CompareOrdinal(day, today) < 0
        };
        bool canSee = !isToday || (me != null && me.done); int myRank = 0;
        if (boardRows == null) bd.empty = "Loading…";
        else if (boardErr) bd.empty = "Couldn’t load the leaderboard. Check your connection.";
        else
        {
            int rank = 0, prevS = int.MinValue;
            for (int i = 0; i < boardRows.Count; i++)
            {
                var r = boardRows[i]; if (r.strokes != prevS) { rank = i + 1; prevS = r.strokes; }
                bool mine = PMine(r); if (mine && myRank == 0) myRank = rank;
                bd.rows.Add((rank.ToString(), r.name, DiffStr(r.toPar), r.strokes.ToString(), mine, (mine || canSee) && r.holes != null));
            }
            bd.empty = isToday ? "No scores yet today. Be the first." : "Nobody played this day.";
            if (boardRows.Count > 0)
            {
                int n = boardRows.Count; string st = (canSee ? "Tap a golfer for their card · " : "Finish today’s round to see the other cards · ") + n + (n == 1 ? " golfer" : " golfers");
                if (myRank > 0) { int ties = 0; foreach (var r in boardRows) if (r.strokes == boardRows[myRank - 1].strokes) ties++; st += " · you " + (isToday ? "are " : "were ") + (ties > 1 ? "tied " : "") + Ordinal(myRank); }
                bd.status = st;
            }
        }
        var btn = new List<string>();
        if (boardBack != null)
        {
            bd.tabs = null; bd.nav = false; bd.buttons = new[] { "!Back to my round" };
            for (int i = 0; i < bd.rows.Count; i++) { var r = bd.rows[i]; r.tap = false; bd.rows[i] = r; }
            if (boardRows != null && boardRows.Count > 0) bd.status = boardRows.Count + (boardRows.Count == 1 ? " golfer has" : " golfers have") + " finished";
            hud.ShowBoard(bd, e => { SFX?.Tick(); var back = boardBack; boardBack = null; boardTok++; hud.HidePaper(); back?.Invoke(); });
            return;
        }
        if (isToday && !(me != null && me.done)) btn.Add(me != null && (me.hi > 0 || me.mid) ? "!Continue today’s round" : "!Play today’s round");
        if (isToday && me != null && me.done) btn.Add("~Share my score");
        btn.Add("_Back"); bd.buttons = btn.ToArray();
        hud.ShowBoard(bd, e =>
        {
            SFX?.Tick();
            if (e.StartsWith("tab:")) { DailyTab(int.Parse(e.Substring(4)), day); return; }
            if (e == "prev" || e == "next") { OpenBoard(DayShift(day, e == "prev" ? -1 : 1)); return; }
            if (e.StartsWith("row:")) { int i = int.Parse(e.Substring(4)); if (boardRows != null && i < boardRows.Count) TheirCard(boardRows[i], cid, day); return; }
            var a = btn[int.Parse(e.Substring(4))].Substring(1);
            if (a == "Share my score") { DailyShare(); return; }
            hud.HidePaper(); boardTok++;
            if (a.EndsWith("round")) DailyPlay();
            else if (homeUp) RefreshHome(true); else ShowHome();   // (from the round's last card: home)
        });
    }
    // a golfer's card from the board (the web's dcTable): their 18 against the course's pars
    void TheirCard(Row r, string cid, string day, Spec S = null, bool loaded = false)
    {
        int[] par = new int[18]; int tp = 0;
        try { var ta = Resources.Load<TextAsset>(cid + "/tips"); var T = ta ? JsonUtility.FromJson<TipsData>(ta.text) : null; if (T?.par != null) for (int k = 0; k < 18 && k < T.par.Length; k++) { par[k] = T.par[k]; tp += par[k]; } } catch { }
        Action back = () => TheirCard(r, cid, day, S, true);
        var c = new Hud.Paper { eyebrow = (CourseOf(cid)?.name ?? CourseTitle(cid)) + " · " + DayNice(day), title = r.name, pars = par, scores = r.holes, totalPar = tp,
            note = r.strokes + " strokes · " + DiffStr(r.toPar) + (!loaded ? " · loading replays…" : S != null ? " · tap a gold hole number to watch it" : " · no replays for this round"),
            legend = "Circle birdie · double circle eagle or better · square bogey · double square double or worse",
            buttons = S != null ? new[] { "!Watch the round", "~" + StatsBtn, "_Back to the leaderboard" } : new[] { "~" + StatsBtn, "!Back to the leaderboard" } };
        if (S != null) { c.watch = new bool[18]; foreach (var h in S.holes) c.watch[h] = true; c.onHole = h => { hud.HidePaper(); SpecFrom(S, h, cid, day, r.name, r.holes, back); }; }
        int tok = ++cardTok; var bl = c.buttons;
        hud.ShowPaper(c, k =>
        {
            cardTok++; string a = k >= 0 && k < bl.Length ? bl[k].Substring(1) : "";
            if (S != null && k == 0) SpecFrom(S, S.holes[0], cid, day, r.name, r.holes, back);
            else if (a == StatsBtn) OpenTheirStats(r, () => TheirCard(r, cid, day, S, loaded));   // (TheirStats.cs)
            else ShowBoardNow();
        });
        if (!loaded) StartCoroutine(SpecFetch("daily_scores?select=shots&day=eq." + day + "&player_id=eq." + Uri.EscapeDataString(r.pid) + "&limit=1", S2 => { if (tok == cardTok) TheirCard(r, cid, day, S2, true); }));
    }
    int cardTok;
    const string StatsBtn = "Player card";   // (any golfer's card, yours too)
    void SpecFrom(Spec S, int h, string cid, string day, string name, int[] sc, Action back)
    {
        var S2 = new Spec { pin = S.pin, pv = S.pv, wx = S.wx, s = S.s, holes = S.holes.FindAll(x => x >= h) };   // (watch from that hole on)
        if (S2.holes.Count == 0) S2.holes = S.holes;
        SpecStart(S2, cid, day, name, sc, back);
    }
}
