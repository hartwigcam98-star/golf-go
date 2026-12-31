using System.Collections.Generic;
using UnityEngine;

/* The home screen's side in the game (home-screen.js, save-file.js): what it shows (the golfer, the course, the map or a state's
   courses, the saved round) and what its taps do: pick a course, start a new round or carry on the saved one, play one hole
   (practice: no score kept, the saved round untouched). While it's up the 3D view stops drawing. */
public partial class HoleTest
{
    bool practice, homeUp, newArmed; string homeState, homeTab = "play"; bool homeHoles;
    void ShowHome() { PfSend(); if (drop != null) DropEnd(); if (rangeOn) { rangeOn = false; hud.SetTm(null, null); hud.SetRangeLabels(null); hud.SetRangeBar(false, false, false); } homeUp = true; newArmed = false; homeHoles = false; homeState = null; RefreshHome(false); NewsCheck(); }
    void RefreshHome(bool keep)
    {
        CancelInvoke(); hud.AimHide(); hud.HideStats();
        if (cam) cam.enabled = false;
        string gName = System.Array.Find(Golfers, g => g[0] == golferId)?[1] ?? golferId;
        var ci = CourseOf(CourseId); var T = Tips; var sv = LoadSave(CourseId); var all = AllSaves();
        var d = new Hud.HomeData
        {
            golferName = gName, golferSub = TraitShort(golferId) + " · change golfer", bagLine = BagRowLine(), golferPic = Resources.Load<Texture2D>("golfers/" + golferId + "_pic"),
            hero = Resources.Load<Texture2D>(CourseId + "/hero"), heroLine = T?.line ?? ci?.name, heroName = ci?.name ?? CourseId,
            curState = ci?.state, dreamN = System.Array.FindAll(Courses, c => c.state == "DR").Length, hasSave = sv != null,
            saved = HlCount,
            footer = "Golf Go · Unity · " + Courses.Length + (Courses.Length == 1 ? " course" : " courses")
        };
        if (sv != null)
        {
            d.saveNote = SaveLine(sv, true); d.heroLine = "Round in progress · " + SaveLine(sv, false);
            if (newArmed) d.warn = "Tap New round again to start over: this round at " + (ci?.name ?? CourseId) + " ends.";
        }
        // every round going, a row each to jump back in or end it (the picked course's too: with only that one, there was no End to hold)
        d.rounds = new List<(string, string, string)>();
        foreach (var o in all) d.rounds.Add((o.course, CourseOf(o.course)?.name ?? o.course, SaveLine(o, false)));
        if (homeTab == "me") Try("stats", () => { d.stats = StatsNow(); StatsImport(); WebImport(); StartCoroutine(RecTally(() => { if (homeUp && homeTab == "me" && !hud.OverHome) RefreshHome(true); })); });   // (StatsFlow.cs; the records count: Records.cs)
        if (homeTab == "club") Try("clubhouse", () => { d.club = ClubView(); StartCoroutine(ClubOpen()); });   // (Clubhouse.cs)
        d.tab = homeTab; DailyHome(d);   // (the Play tab shows today's daily too)
        {   // (HudCraft 8 + 10) every course for the search; the favourites
            hud.favs = Favs(); hud.onFav = (id, on) => { var f = Favs(); if (on) f.Add(id); else f.Remove(id); PlayerPrefs.SetString("favs", string.Join(",", f)); PlayerPrefs.Save(); };
            d.all = new List<Hud.SearchItem>(); d.favRows = new List<(string, string, string)>();
            foreach (var c in Courses)
            {
                string town = c.town == null ? "" : c.town.Contains(",") ? c.town.Substring(0, c.town.LastIndexOf(',')) : c.town, line = (town.Length > 0 ? town + " · " : "") + StateName(c.state);
                d.all.Add(new Hud.SearchItem { id = c.id, name = c.name, town = line, state = c.state });
                if (hud.favs.Contains(c.id)) d.favRows.Add((c.id, c.name, line));
            }
            d.search = homeSearch && !homeHoles && homeState == null; d.searchAnim = homeSearchAnim; homeSearchAnim = false; d.query = homeQuery;
        }
        if (homeHoles) { var pf = ParsFull(); d.holePars = new int[NH]; System.Array.Copy(pf, d.holePars, NH); d.holeYards = YardsNow(); }
        else if (homeState != null)
        {
            d.state = StateName(homeState); d.courses = new List<(string, string, string, Texture, bool, string)>();
            foreach (var c in Courses) if (c.state == homeState)
                {
                    string town = c.town.Contains(",") ? c.town.Substring(0, c.town.LastIndexOf(',')) : c.town;
                    if (!CourseStore.Ready(c.id)) town = CourseStore.Known(c.id) ? "↓ " + CourseStore.MB(CourseStore.Size(c.id)) + " · " + town : "Coming in a later build";
                    var cs = all.Find(o => o.course == c.id);
                    d.courses.Add((c.id, c.name, town, Resources.Load<Texture2D>(c.id + "/hero"), c.id == CourseId, cs != null ? "Hole " + (cs.hi + 1) : null));
                }
        }
        hud.ShowHome(d, keep);
    }
    bool homeSearch, homeSearchAnim; string homeQuery = "";
    static HashSet<string> Favs() { var h = new HashSet<string>(); foreach (var x in PlayerPrefs.GetString("favs", "").Split(',')) if (x.Length > 0) h.Add(x); return h; }
    // a saved round in a line: "Hole 14 · +2 thru 13" (long: "Hole 14, stroke 2 · +2 through 13")
    static string SaveLine(Save sv, bool lng)
    {
        int thru = 0, diff = 0; for (int k = 0; k < 18; k++) if (sv.scores[k] > 0) { thru++; diff += sv.scores[k] - sv.pars[k]; }
        return lng ? "Hole " + (sv.hi + 1) + ", stroke " + (sv.mid ? sv.strokes + 1 : 1) + (thru > 0 ? " · " + DiffStr(diff) + " through " + thru : "")
                   : "Hole " + (sv.hi + 1) + (thru > 0 ? " · " + DiffStr(diff) + " thru " + thru : "");
    }
    void HideHome() { homeUp = false; hud.HideHome(); if (cam) cam.enabled = true; }
    static string StateName(string st) => st == "WI" ? "Wisconsin" : st == "MN" ? "Minnesota" : st == "SC" ? "South Carolina" : st == "AL" ? "Alabama" : st == "AZ" ? "Arizona" : st == "FL" ? "Florida" : st == "FR" ? "France" : st == "DR" ? "Dream courses" : st;
    static string TraitShort(string id) => id == "ch06" ? "Pure striker" : id == "ch28" ? "Pro swing" : id == "ch42" ? "Range rat" : "Golfer";
    void HomeEvent(string e)
    {
        if (e.StartsWith("club:q:")) { ClubEvent(e); return; }   // (typing: no tick)
        SFX?.Tick(); if (ClubEvent(e)) return;
        if (e == "golfer") { PickGolfer(); return; }
        if (e == "bag") { BagMenu(); return; }
        if (e.StartsWith("tab:")) { homeTab = e.Substring(4); homeHoles = false; newArmed = false; if (homeTab == "club") { clubQuery = ""; clubPage = ""; clubErr = false; } RefreshHome(false); return; }
        // (HudCraft) the search, the held buttons
        if (e == "search:open") { homeTab = "courses"; homeState = null; homeHoles = false; homeSearch = true; homeSearchAnim = true; homeQuery = ""; RefreshHome(false); return; }
        if (e == "search:close") { homeSearch = false; RefreshHome(true); return; }
        if (e.StartsWith("search-q:")) { homeQuery = e.Substring(9); return; }
        if (e.StartsWith("hold-hint:")) { hud.Toast("HOLD TO CONFIRM", "Hold " + e.Substring(10) + " until it fills", Hud.Coral); return; }
        if (e == "new!") { PickTees(() => { ClearSave(CourseId); HideHome(); NewRound(); }); return; }
        if (e.StartsWith("endround!:"))
        {
            string id = e.Substring(10); string nm = CourseOf(id)?.name ?? id; ClearSave(id); hud.Toast("ROUND ENDED", nm, Hud.Coral); RefreshHome(true); return;
        }
        if (e == "daily") { DailyPlay(); return; }
        if (e == "daily-hold") { DailyReset(); return; }
        if (e == "board") { OpenBoard(DailyDay()); return; }
        if (e == "settings") { Settings(true); return; }
        if (e == "feedback") { FeedbackForm(null, null); return; }
        if (e == "help") { OpenFaq(); return; }
        if (e == "request") { RequestForm(); return; }
        if (e == "saved") { OpenHl(); return; }
        if (e == "stats") { OpenStats(); return; }
        if (e == "news") { OpenNews(false, 0); return; }
        if (e == "records") { OpenRecords(CourseId); return; }
        if (e.StartsWith("state:")) { homeState = e.Substring(6); homeHoles = false; }
        else if (e == "map") homeState = null;
        else if (e.StartsWith("course:"))
        {
            string id = e.Substring(7); homeSearch = false; homeTab = "play";
            if (!CourseStore.Ready(id)) { AskDownload(id, () => { SetCourse(id); newArmed = false; RefreshHome(true); }); return; }
            if (id != CourseId) { SetCourse(id); newArmed = false; }
        }
        else if (e == "holes") homeHoles = true;
        else if (e == "holes-back") homeHoles = false;
        else if (e.StartsWith("hole:")) { PlayHole(int.Parse(e.Substring(5))); return; }
        else if (e.StartsWith("endround:"))
        {   // a round in progress, ended from the list: asked first, then its save goes
            string id = e.Substring(9); var sv = LoadSave(id); string nm = CourseOf(id)?.name ?? id;
            var opts = new List<(string, string, bool)> { ("End round", "It can't be continued after this", false), ("Keep playing it later", "", true) };
            hud.ShowChoice("Round in progress", nm, sv != null ? "Hole " + (sv.hi + 1) + ". End this round?" : "End this round?", opts, k =>
            {
                if (k == 0) { ClearSave(id); hud.Toast("ROUND ENDED", nm, Hud.Coral); }
                RefreshHome(true);
            });
            return;
        }
        else if (e.StartsWith("resume:"))
        {   // a round at another course: that course, then carry on there
            string id = e.Substring(7); if (!CourseStore.Ready(id)) { AskDownload(id, () => HomeEvent(e)); return; }
            SetCourse(id); newArmed = false; HomeEvent("continue"); return;
        }
        else if (e == "continue")
        {
            var sv = LoadSave(CourseId); if (sv == null) return;
            if (!CourseStore.Ready(sv.course)) { AskDownload(sv.course, () => HomeEvent("continue")); return; }
            HideHome(); ResumeRound(sv); if (!pendRes) hud.Toast("WELCOME BACK", CourseName + " · hole " + (hi + 1), Hud.Mint); return; }
        else if (e == "new")
        {
            if (LoadSave(CourseId) != null && !newArmed) { newArmed = true; RefreshHome(true); return; }
            PickTees(() => { ClearSave(CourseId); HideHome(); NewRound(); }); return;
        }
        RefreshHome(e == "holes" || e == "holes-back");
    }
    // a course not on the phone yet: its size, then the download with a bar (the web's courseGate / #cdlM)
    void AskDownload(string id, System.Action then, System.Action back = null)
    {
        var ci = CourseOf(id); string nm = ci?.name ?? id;
        if (!CourseStore.Known(id)) { hud.Toast("COMING SOON", nm + " comes in a later build", Hud.Coral); return; }
        // (HudCraft 6: the Download button itself becomes the progress bar, then a check)
        hud.ShowDownload(nm, "First time on this course: download it to play. It’s kept on this phone after this.", "Download · " + CourseStore.MB(CourseStore.Size(id)), () =>
        {
            CourseStore.Download(id, (ok, err) =>
            {
                if (ok) hud.LoadDone(then);
                else { hud.HideLoad(); hud.Toast("NOT DOWNLOADED", err ?? "Try again", Hud.Coral); if (back != null) back(); else RefreshHome(true); }
            });
        }, () => { if (back != null) back(); else RefreshHome(true); }, () => CourseStore.Cancel());
    }
    // Play a hole (the web's practice mode): one hole of the current course, a fresh seed and weather, no score kept
    void PlayHole(int i)
    {
        HideHome(); practice = true; daily = false; roundSeed = Random.Range(1, 1000000000); pinV = 4; roundDiff = 0; NewWeather();
        LoadHole(Mathf.Clamp(i, 0, NH - 1));
    }
    void PracticeDone()
    {
        cardUp = true; var btn = new List<string>(); if (canReplay) btn.Add("~▶ Watch replay");
        btn.Add("!Play it again"); if (hi < NH - 1) btn.Add("~Next hole"); btn.Add("_Home");
        var c = new Hud.Paper { eyebrow = "Practice · " + CourseName + " · Hole " + (hi + 1), title = Cap1(ScoreName(strokes, D.par)), note = strokes + (strokes == 1 ? " stroke" : " strokes") + " on a par " + D.par + ".", buttons = btn.ToArray() };
        hud.ShowPaper(c, k =>
        {
            var a = btn[k].Substring(1); cardUp = false;
            if (a.EndsWith("Watch replay")) { StartReplay(PracticeDone); return; }
            if (a == "Play it again") LoadHole(hi); else if (a == "Next hole") LoadHole(hi + 1); else ShowHome();
        });
    }
}
