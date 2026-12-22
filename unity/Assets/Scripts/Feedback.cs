using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

/* Feedback and course requests (pause-screen-and-feedback.js, course-requests.js): both go to the same Supabase table as the web's
   (feedback: player id, name, kind bug / idea / course / other, the note, what was going on, and a screenshot as a JPEG data URL).
     the screenshot   taken as the pause menu opens (pauseShot: the game as it was, at most 640 px), offered with an Attach box
     a request        kind "course", the message "[Request] <course> — <town>" and the note; several can wait (the nightly build
                      takes one of a player's at a time and saves the rest for later; up to 5 in line, the same course not twice);
                      your requests are kept on the phone; a name that matches a course
                      already in the game offers it instead (reqMatch) */
public partial class HoleTest
{
    Texture2D menuShot; string menuShotUrl;
    // pauseShot, then the pause menu (the web's includes its 2D layer; this is the 3D view alone)
    IEnumerator ShotThenMenu()
    {
        if (hud.ChoiceOpen || !(st == S.Aim || st == S.Holed)) { Menu(); yield break; }
        yield return null;
        try
        {   // the 3D view as it is, drawn again at most 640 px (the screen's shape, so the same framing)
            float k = Mathf.Min(1, 640f / Mathf.Max(Screen.width, Screen.height)); int w = Mathf.Max(1, Mathf.RoundToInt(Screen.width * k)), h = Mathf.Max(1, Mathf.RoundToInt(Screen.height * k));
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var keep = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = keep;
            var was = RenderTexture.active; RenderTexture.active = rt;
            if (menuShot) Destroy(menuShot); menuShot = new Texture2D(w, h, TextureFormat.RGB24, false); menuShot.ReadPixels(new Rect(0, 0, w, h), 0, 0); menuShot.Apply();
            RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt);
            menuShotUrl = "data:image/jpeg;base64," + Convert.ToBase64String(menuShot.EncodeToJPG(72));
        }
        catch (Exception e) { Debug.Log("[feedback] screenshot " + e.Message); menuShot = null; menuShotUrl = null; }
        Menu();
    }
    // Help & FAQ (v107-help-and-faq.js; Resources/faq.json: the web's answers, minus VS and Tournaments, worded for the app)
    [Serializable] class FaqItem { public string q, a; } [Serializable] class FaqList { public List<FaqItem> faq; }
    void OpenFaq(int open = -1, Action back = null)
    {
        var L = new List<(string, string)>();
        try { var ta = Resources.Load<TextAsset>("faq"); foreach (var x in JsonUtility.FromJson<FaqList>(ta.text).faq) L.Add((x.q, x.a)); } catch { }
        Action home = () => { if (back != null) back(); else if (homeUp) RefreshHome(true); };
        hud.ShowFaq(L, open, k => OpenFaq(k, back), () => FeedbackForm(null, back), home);
    }
    // pauseCtx: what was going on, for whoever reads the note
    string FeedbackCtx()
    {
        bool round = !homeUp && D != null;
        var o = new Online.Obj().S("course", CourseId).N("hole", round ? hi + 1 : 0).S("mode", homeUp ? "home" : daily ? "daily" : practice ? "practice" : "round")
            .N("stroke", strokes + 1).S("state", st.ToString()).N("thru", holesDone).S("ver", Online.Ver).S("gfx", GfxLow ? "low" : GolfGoLook.Enhanced || HeatDown ? "enhanced" : "web")
            .S("screen", Screen.width + "x" + Screen.height).S("ua", "Unity " + Application.platform + " · " + SystemInfo.deviceModel + " · " + SystemInfo.operatingSystem).B("app", true);
        if (round) { try { o.S("lie", Lie0); } catch { } }
        if (holesDone > 0) o.N("toPar", roundDiff); else o.Raw("toPar", "null");
        return o.ToString();
    }
    static readonly string[] FbKinds = { "bug", "idea", "course", "other" };
    // #pFbView: the kind, the note, the screenshot; back: where Back goes (null: the home screen)
    void FeedbackForm(Texture2D shot, Action back)
    {
        string shotUrl = shot != null ? menuShotUrl : null;
        var f = new Hud.Form
        {
            eyebrow = "Send feedback", title = "Feedback", note = "Bugs, ideas, anything that looks off. Every note gets read.",
            seg = new[] { "Bug", "Idea", "Course", "Other" }, segOn = 0,
            fields = { new Hud.Field { placeholder = "What happened, or what would make it better?", multi = true, max = 2000 } },
            shot = shot, shotOn = shot != null, buttons = new[] { "!Send", "_Back" }
        };
        bool busy = false;
        hud.ShowForm(f, (k, v) =>
        {
            if (k == 1) { if (busy) return; hud.HidePaper(); if (back != null) back(); else if (homeUp) RefreshHome(true); return; }
            if (busy) return;
            var msg = v.Value(0).Trim(); if (msg == "") { v.Status("Write a quick note first.", -1); return; }
            busy = true; v.Busy(true); v.Status("Sending…");
            StartCoroutine(SendFeedback(FbKinds[Mathf.Clamp(v.seg, 0, 3)], msg, FeedbackCtx(), v.shotOn ? shotUrl : null, (ok, err) =>
            {
                busy = false; if (!v.Alive) return; v.Busy(false);
                if (!ok) { v.Status(err, -1); return; }
                v.Status("Thanks! Your feedback was sent.", 1); v.Clear(0);
                StartCoroutine(After(1.4f, () => { if (v.Alive) { hud.HidePaper(); if (back != null) back(); else if (homeUp) RefreshHome(true); } }));
            }));
        });
    }
    static IEnumerator After(float s, Action a) { yield return new WaitForSecondsRealtime(s); a(); }
    IEnumerator SendFeedback(string kind, string msg, string ctx, string shot, Action<bool, string> done)
    {
        string Body(string sh) => new Online.Obj().S("player_id", Online.Pid).S("name", Online.Name).S("kind", kind).S("message", msg.Length > 2000 ? msg.Substring(0, 2000) : msg)
            .Raw("ctx", ctx).S("shot", sh).ToString();
        long code = 0; string text = "";
        yield return Online.Rest("POST", "feedback", Body(shot), (c, t) => { code = c; text = t; });
        if (!(code >= 200 && code < 300) && code != 404 && code != 0 && shot != null) yield return Online.Rest("POST", "feedback", Body(null), (c, t) => { code = c; text = t; });   // (too big? without the picture)
        if (code >= 200 && code < 300) done(true, null);
        else { if (code != 0) Debug.Log("[feedback] " + code + " " + text); done(false, code == 0 ? "Couldn’t send it. Check your connection and try again." : code == 404 ? "Feedback isn’t switched on yet." : "Couldn’t send it (error " + code + "). Try again in a bit."); }
    }

    // ---------- course requests ----------
    [Serializable] class Req { public string course, town, date; public long t; }
    [Serializable] class ReqList { public List<Req> L = new List<Req>(); }
    static ReqList Reqs() { try { var j = PlayerPrefs.GetString("requests", ""); return j == "" ? new ReqList() : JsonUtility.FromJson<ReqList>(j) ?? new ReqList(); } catch { return new ReqList(); } }
    static string ReqNorm(string t)
    {
        t = (t ?? "").ToLowerInvariant().Replace("&", " and ").Replace("’", "").Replace("'", "");
        t = Regex.Replace(t, @"\b(the|golf|club|course|country|cc|gc|links|at)\b", " "); t = Regex.Replace(t, "[^a-z0-9]+", " "); return t.Trim();
    }
    static string ReqMatch(string name)
    {
        var n = ReqNorm(name); if (n.Length < 3) return null;
        foreach (var c in Courses) { var cn = ReqNorm(c.name); if (cn != "" && (cn == n || (cn.Length >= 4 && n.Contains(cn)) || (n.Length >= 4 && cn.Contains(n)))) return c.id; }
        return null;
    }
    static long NowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    // requests queue (course-requests.js): several can wait, built one of yours at a time; up to ReqMax in line (requests older
    // than 30 days that never got added don't count), and the same course isn't sent twice
    const int ReqMax = 5;
    static List<Req> ReqQueue() { var q = new List<Req>(); foreach (var r in Reqs().L) if (ReqMatch(r.course) == null && (r.t == 0 || NowMs - r.t < 30L * 864e5)) q.Add(r); return q; }
    static Req ReqDup(string course) { var n = ReqNorm(course); if (n.Length < 3) return null; foreach (var r in ReqQueue()) if (ReqNorm(r.course) == n) return r; return null; }
    static string ReqLine(int n) => n >= ReqMax ? "You have " + n + " requests in line. You can ask for more once one is added."
        : "You have " + n + " request" + (n > 1 ? "s" : "") + " in line. Courses are built one of yours at a time, so new ones are saved for a later day.";
    static string ReqMine()
    {
        var L = Reqs().L; if (L.Count == 0) return null; var sb = new System.Text.StringBuilder("<b>Your requests</b>");
        var q = ReqQueue(); var first = q.Count > 0 ? q[q.Count - 1] : null;
        for (int i = 0; i < L.Count && i < 8; i++)
        {
            var r = L[i]; string id = ReqMatch(r.course);
            sb.Append("\n").Append(r.course).Append(string.IsNullOrEmpty(r.town) ? "" : " · " + r.town).Append("  <color=#6d7f8c>").Append(id != null ? "Added ✓" : (first != null && r.t == first.t && r.course == first.course ? "Requested " : "In line · ") + r.date).Append("</color>");
        }
        return sb.ToString();
    }
    void RequestForm()
    {
        int waiting = ReqQueue().Count;
        Hud.FormView view = null;
        void Check(string s)
        {
            if (view == null) return; var id = ReqMatch(s); var c = id != null ? CourseOf(id) : null;
            if (c == null) { view.Hint("", null); return; }
            view.Hint(c.name + " (" + c.town + ") is already in the game. Tap here to play it ›", () =>
            {
                hud.HidePaper(); homeTab = "courses"; homeHoles = false; homeState = c.state;
                if (!CourseStore.Ready(id)) AskDownload(id, () => { SetCourse(id); newArmed = false; RefreshHome(true); });
                else { SetCourse(id); newArmed = false; RefreshHome(false); }
            });
        }
        var f = new Hud.Form
        {
            eyebrow = "Courses", title = "Request a course",
            note = "Tell us the course you want to play. Courses are built from real maps, aerial photos and lidar; the most-requested come first.",
            fields = {
                new Hud.Field { label = "Course name", placeholder = "e.g. Hidden Creek Golf Club", max = 80, changed = Check },
                new Hud.Field { label = "Town and state", placeholder = "e.g. Rochester, MN", max = 60 },
                new Hud.Field { label = "Anything else? (optional)", placeholder = "Which tees you play, why you want it, a website…", multi = true, max = 400 } },
            buttons = new[] { "!Send request", "_Close" }, info = ReqMine()
        };
        bool busy = false;
        view = hud.ShowForm(f, (k, v) =>
        {
            if (k == 1) { if (busy) return; hud.HidePaper(); if (homeUp) RefreshHome(true); return; }
            if (busy) return;
            int nq = ReqQueue().Count; if (nq >= ReqMax) { v.Status(ReqLine(nq), 0); return; }
            string course = v.Value(0).Trim(), town = v.Value(1).Trim(), note = v.Value(2).Trim();
            if (course.Length < 3) { v.Status("Add the course name.", -1); return; }
            if (town.Length < 2) { v.Status("Add the town and state so we find the right one.", -1); return; }
            var dup = ReqDup(course); if (dup != null) { v.Status("You already asked for " + dup.course + ". It’s in line.", 0); return; }
            string msg = "[Request] " + course + " — " + town + (note != "" ? "\n" + note : ""); if (msg.Length > 2000) msg = msg.Substring(0, 2000);
            string ctx = new Online.Obj().Raw("request", new Online.Obj().S("course", course).S("town", town).S("note", note).ToString()).S("have", CourseId).S("ver", Online.Ver).B("app", true).ToString();
            busy = true; v.Busy(true); v.Status("Sending…");
            StartCoroutine(SendFeedback("course", msg, ctx, null, (ok, err) =>
            {
                busy = false; if (!v.Alive) return; v.Busy(false);
                if (!ok) { v.Status(err, -1); return; }
                var L = Reqs(); L.L.Insert(0, new Req { course = course, town = town, t = NowMs, date = DateTime.Now.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture) });
                if (L.L.Count > 20) L.L.RemoveRange(20, L.L.Count - 20); PlayerPrefs.SetString("requests", JsonUtility.ToJson(L)); PlayerPrefs.Save();
                int n = ReqQueue().Count;
                v.Status(n > 1 ? "Thanks! It’s saved. You have " + n + " requests in line; we build one of yours at a time." : "Thanks! Your request is in.", 1); v.Clear(0); v.Clear(1); v.Clear(2);
            }));
        });
        if (waiting > 0) view.Status(ReqLine(waiting), 0);
    }
}

/* What's new (index.html UPDATES, #newsM): the app's own updates, newest first (Resources/news.json). Shown once after an update,
   with only what's new since this phone last looked; the whole list any time from What's new on the home screen. */
public partial class HoleTest
{
    [System.Serializable] class NewsItem { public string id, date, title; public string[] items; }
    [System.Serializable] class NewsList { public NewsItem[] news; }
    bool newsChecked;
    static NewsItem[] NewsAll() { try { return JsonUtility.FromJson<NewsList>(Resources.Load<TextAsset>("news").text).news ?? new NewsItem[0]; } catch { return new NewsItem[0]; } }
    void NewsCheck()
    {
        if (newsChecked) return; newsChecked = true; var N = NewsAll(); if (N.Length == 0) return;
        if (PlayerPrefs.GetString("news-seen", "") != N[0].id) StartCoroutine(After(1.2f, () => { if (homeUp && !hud.OverHome) OpenNews(true, 0); }));
    }
    void OpenNews(bool onlyNew, int open)
    {
        var N = NewsAll(); if (N.Length == 0) return; string seen = PlayerPrefs.GetString("news-seen", "");
        int idx = System.Array.FindIndex(N, u => u.id == seen), unread = idx < 0 ? N.Length : idx, n = onlyNew ? Mathf.Max(1, unread) : N.Length;
        var L = new System.Collections.Generic.List<(string, string)>();
        for (int i = 0; i < n; i++) L.Add((N[i].date + (i < unread ? " · New" : "") + " · " + N[i].title, "• " + string.Join("\n• ", N[i].items ?? new string[0])));
        hud.ShowFaq(L, open, k => OpenNews(onlyNew, k == open ? -1 : k), null, () => { PlayerPrefs.SetString("news-seen", N[0].id); PlayerPrefs.Save(); if (homeUp) RefreshHome(true); },
            "UPDATES", onlyNew ? "New in this update" : "What’s new", "Got it");
    }
}
