using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/* Course records (daily-round.js recOffer / recPost / recFetch / openRecords, v85): a finished 18-hole Quick play round is posted
   to that course's all-time board (course_scores) by itself (RecordsAuto.cs); daily rounds played on the course count too (daily_scores, v2026-10-08). The
   board shows each golfer once with their best round (fewest strokes, earliest first), the top 100; tap one for their card.
   Home: Course records (the course picked); the round's last card: See <course> records (Post to <course> records when there's no name yet). */
public partial class HoleTest
{
    class RecPend { public string cid, shots; public int seed, strokes, toPar; public int[] holes; public bool done, auto; }   // auto: it posts itself (RecordsAuto.cs)
    RecPend recPend;
    // recCanPost: a Quick play round with all 18 played (not practice, not the daily)
    void RecOffer(int tot)
    {
        if (practice || daily || TEE != 0 || RoundPuttTest) { recPend = null; return; }   // (recCanPost: the back tees only)
        for (int k = 0; k < NH; k++) if (scores[k] <= 0) { recPend = null; return; }
        if (recPend != null && recPend.cid == CourseId && recPend.seed == roundSeed && recPend.strokes == tot && System.Linq.Enumerable.SequenceEqual(recPend.holes, scores)) return;   // (the same round's card again, after a replay)
        recPend = new RecPend { cid = CourseId, seed = roundSeed, strokes = tot, toPar = roundDiff, holes = (int[])scores.Clone(), shots = ShotsBody("round", "r:" + CourseId + "|" + roundSeed, golferId, roundSeed, gLook != null ? gLook.wx : -1, pinV) };   // (recOffer: the round's shots, its pins' seed and weather)
        if (Online.Name != "") RecAuto(recPend);
    }
    void RecPost()
    {
        var P = recPend; if (P == null) return;
        if (P.done || P.auto) { OpenRecords(P.cid, true); return; }
        if (Online.Name == "") { hud.PaperBtnDone(false, "Post to " + CourseName + " records", null); RecName(); return; }
        if (!hud.PaperBtnBusy) hud.Toast("POSTING…", CourseName + " records", Hud.Cream);   // (from the round's card the button itself shows it: HudCraft 6)
        string Body(string shots) { var o = new Online.Obj().S("course", P.cid).S("player_id", Online.Pid).S("name", Online.Name).N("strokes", P.strokes).N("to_par", P.toPar).Ints("holes", P.holes); if (shots != null) o.Raw("shots", shots); return o.ToString(); }
        StartCoroutine(RecSend(P, Body));
    }
    IEnumerator RecSend(RecPend P, Func<string, string> Body)
    {
        long code = 0; string text = "";
        yield return Online.Rest("POST", "course_scores", Body(P.shots), (c, t) => { code = c; text = t; });
        if (P.shots != null && code != 0 && code != 404 && !(code >= 200 && code < 300)) yield return Online.Rest("POST", "course_scores", Body(null), (c, t) => { code = c; text = t; });   // (the shots turned down: the score alone)
        if (code >= 200 && code < 300)
        {
            P.done = true; tallyOld = true; clubAt = -9999;
            if (hud.PaperBtnBusy) hud.PaperBtnDone(true, "✓ Posted as " + Online.Name, () => OpenRecords(P.cid, true));
            else { hud.Toast("POSTED", "as " + Online.Name, Hud.Mint); OpenRecords(P.cid, true); }
            yield break;
        }
        if (code != 0) Debug.Log("[records] post " + code + " " + text);
        string why = code == 404 ? "Course records aren’t switched on yet." : "Couldn’t post your score. Check your connection and try again.";
        if (hud.PaperBtnBusy) { hud.PaperBtnDone(false, code == 404 ? "Records aren’t on yet" : "Couldn’t post · tap to try again", null); yield break; }
        hud.ShowPaper(new Hud.Paper { eyebrow = "Course records", title = "Not posted", note = why, buttons = new[] { "!Try again", "_Back" } }, k => { if (k == 0) RecPost(); else HoleDone(); });
    }
    // the name for the board (the card's #cardName when there's no name yet)
    void RecName()
    {
        var f = new Hud.Form
        {
            eyebrow = "Course records", title = CourseName, note = "Pick the name for the records. It’s the same name as on the daily leaderboard.",
            fields = { new Hud.Field { label = "Your name", placeholder = "Your name", value = Online.Name, max = 16 } }, buttons = new[] { "!Post my round", "_Back" }
        };
        hud.ShowForm(f, (k, v) =>
        {
            if (k == 1) { hud.HidePaper(); HoleDone(); return; }
            var n = Online.Clean(v.Value(0), 16); if (n == "") { v.Status("Add a name first.", -1); return; }
            Online.Name = n; hud.HidePaper(); RecPost();
        });
    }

    // ---- the board ----
    class RecRow { public string name, pid, day, at, id; public int strokes, toPar; public int[] holes; }
    string recCid; List<RecRow> recRows; int recAll, recTok; bool recErr, recFromCard;
    void OpenRecords(string cid, bool fromCard = false)
    {
        recCid = CourseOf(cid) != null ? cid : CourseId; recRows = null; recErr = false; recFromCard = fromCard;
        ShowRecords(); StartCoroutine(RecFetch(recCid, ++recTok)); int tk = recTok; StartCoroutine(RecTally(() => { if (tk == recTok && recRows != null && hud.ChoiceOpen) ShowRecords(); }));
    }
    static List<RecRow> RecParse(string t, bool fromDaily)
    {
        var L = new List<RecRow>();
        foreach (var o in (List<object>)GolfGo.Sim.MiniJson.Parse(t))
        {
            var j = (Dictionary<string, object>)o; string Str(string k) => j.TryGetValue(k, out var v) && v != null ? v.ToString() : null;
            var r = new RecRow { name = Str("name") ?? "Golfer", pid = Str("player_id") ?? "", day = fromDaily ? Str("day") : null, at = Str("created_at") ?? "", id = fromDaily ? null : Str("id") };
            r.strokes = j.TryGetValue("strokes", out var s) && s != null ? Convert.ToInt32(s) : 0; r.toPar = j.TryGetValue("to_par", out var tp) && tp != null ? Convert.ToInt32(tp) : 0;
            if (j.TryGetValue("holes", out var h) && h is List<object> hl) { r.holes = new int[18]; for (int i = 0; i < 18 && i < hl.Count; i++) r.holes[i] = hl[i] == null ? 0 : Convert.ToInt32(hl[i]); if (fromDaily && hl.Count < 18) r.holes = null; }
            if (fromDaily && (r.strokes <= 0 || r.holes == null)) continue;   // (a daily round counts when it's a full 18)
            L.Add(r);
        }
        return L;
    }
    IEnumerator RecFetch(string cid, int tok)
    {
        // (a round of yours still on its way: sent first, so the board has it)
        if (!owedBusy && OwedLoad().list.Count > 0) StartCoroutine(RecOwed());
        for (float t0 = Time.realtimeSinceStartup; owedBusy && Time.realtimeSinceStartup - t0 < 8;) yield return null;
        List<RecRow> all = null; long code = 0; string q = Uri.EscapeDataString(cid);
        yield return Online.Rest("GET", "course_scores?select=id,name,player_id,strokes,to_par,holes,created_at&course=eq." + q + "&order=strokes.asc,created_at.asc&limit=2000", null, (c, t) =>
        { code = c; if (c == 200) try { all = RecParse(t, false); } catch (Exception e) { Debug.Log("[records] parse " + e.Message); } });
        if (all != null)
            yield return Online.Rest("GET", "daily_scores?select=name,player_id,strokes,to_par,holes,day,created_at&course=eq." + q + "&order=strokes.asc,created_at.asc&limit=2000", null, (c, t) =>
            { if (c == 200) try { all.AddRange(RecParse(t, true)); } catch { } });
        if (tok != recTok || !hud.ChoiceOpen) yield break;
        if (all == null) { recErr = true; recRows = new List<RecRow>(); recCode = code; ShowRecords(); yield break; }
        all.Sort((a, b) => a.strokes != b.strokes ? a.strokes.CompareTo(b.strokes) : string.CompareOrdinal(a.at, b.at));
        var seen = new HashSet<string>(); recRows = new List<RecRow>(); recAll = all.Count;
        foreach (var r in all) { var k = PKey(new Row { name = r.name, pid = r.pid }); if (seen.Add(k)) recRows.Add(r); }
        ShowRecords();
    }
    long recCode;

    /* How many course records you have set and still hold (daily-round.js recTally, Dec 2026): every counted round in the order it was
       played; one that beats the course's best at that moment (or is the first there) sets the record, a tie doesn't take it. */
    class Holder { public string name; public bool me; public int set; public List<HeldRec> held = new List<HeldRec>(); }
    class HeldRec { public string at, cid, name, pid; public int s, toPar; public bool me; }
    static List<Holder> holders = new List<Holder>();
    static int recSet = -1, recHeld; static bool tallyBusy, tallyOld;
    static string TallyText => recSet < 0 ? null : (recSet == 0 ? "You haven’t set a course record yet" : "You hold " + recHeld + " course record" + (recHeld == 1 ? "" : "s") + " · " + recSet + " set all-time") + "  ›";
    IEnumerator RecTally(Action done)
    {
        if (tallyBusy || (recSet >= 0 && !tallyOld)) yield break; tallyBusy = true;
        var all = new List<HeldRec>(); bool ok = true;
        foreach (var q in new[] { "course_scores?select=course,name,player_id,strokes,to_par,created_at&order=created_at.asc,id.asc", "daily_scores?select=course,name,player_id,strokes,to_par,created_at&holes->17=not.is.null&order=created_at.asc,player_id.asc" })
            for (int o = 0; ok && o < 40000; o += 1000)
            {
                int n = -1;
                yield return Online.Rest("GET", q + "&limit=1000&offset=" + o, null, (c, t) =>
                {
                    if (c != 200) return;
                    try
                    {
                        var L = (List<object>)GolfGo.Sim.MiniJson.Parse(t);
                        foreach (var x in L)
                        {
                            var j = (Dictionary<string, object>)x; string Str(string k) => j.TryGetValue(k, out var v) && v != null ? v.ToString() : ""; int Num(string k) => j.TryGetValue(k, out var v) && v != null ? Convert.ToInt32(v) : 0;
                            var r = new HeldRec { at = Str("created_at"), cid = Str("course"), name = Str("name"), pid = Str("player_id"), s = Num("strokes"), toPar = Num("to_par") };
                            if (r.s <= 0 || r.cid == "") continue; r.me = PMine(new Row { name = r.name, pid = r.pid }); all.Add(r);
                        }
                        n = L.Count;
                    }
                    catch (Exception e) { Debug.Log("[records] tally " + e.Message); }
                });
                if (n < 0) ok = false; if (n < 1000) break;
            }
        tallyBusy = false; if (!ok) yield break;
        all.Sort((a, b2) => string.CompareOrdinal(a.at, b2.at));
        string Key(HeldRec r) => PKey(new Row { name = r.name, pid = r.pid }) ?? "";
        var cur = new Dictionary<string, HeldRec>(); var who = new Dictionary<string, Holder>();
        foreach (var r in all)
        {
            if (cur.TryGetValue(r.cid, out var b0) && r.s >= b0.s) continue; var k = Key(r);
            if (!who.TryGetValue(k, out var w)) who[k] = w = new Holder(); w.name = r.name; w.set++; w.me |= r.me; cur[r.cid] = r;
        }
        foreach (var r in cur.Values) who[Key(r)].held.Add(r);
        var H = new List<Holder>(who.Values);
        H.Sort((a, b2) => a.held.Count != b2.held.Count ? b2.held.Count.CompareTo(a.held.Count) : a.set != b2.set ? b2.set.CompareTo(a.set) : string.Compare(a.name, b2.name, StringComparison.OrdinalIgnoreCase));
        foreach (var w in H) w.held.Sort((a, b2) => a.toPar != b2.toPar ? a.toPar.CompareTo(b2.toPar) : string.Compare(CourseTitle(a.cid), CourseTitle(b2.cid), StringComparison.OrdinalIgnoreCase));
        holders = H; var mine = H.Find(w => w.me); recSet = mine?.set ?? 0; recHeld = mine?.held.Count ?? 0; tallyOld = false; done?.Invoke();
    }
    /* the record holders: every golfer with a record, most held first; tap one to unfold the records they hold, tap a record for its board */
    void ShowHolders(int open)
    {
        recTok++;   // (a board still loading must not take this one's place)
        var bd = new Hud.Board { eyebrow = "Course records", title = "Record holders", date = "Tap a golfer to see their records", nav = false, empty = "No course records yet." };
        var act = new List<Action>();
        for (int i = 0; i < holders.Count; i++)
        {
            var w = holders[i]; int k = i; bool on = i == open;
            bd.rows.Add(((i + 1).ToString(), w.name + (on ? "  ▾" : "  ›"), w.held.Count.ToString(), "of " + w.set, w.me, true)); act.Add(() => ShowHolders(k == open ? -1 : k));
            if (!on) continue;
            foreach (var r in w.held)
            {
                string cid = r.cid; bool can = CourseOf(cid) != null;
                bd.rows.Add(("", (CourseOf(cid)?.name ?? CourseTitle(cid)) + (r.at.Length >= 10 ? "  · " + DayNice(r.at.Substring(0, 10)) : ""), DiffStr(r.toPar), r.s.ToString(), false, can)); act.Add(can ? () => OpenRecords(cid, recFromCard) : (Action)null);
            }
            int more = w.set - w.held.Count; if (more > 0) { bd.rows.Add(("", more + " more set, since beaten", "", "", false, false)); act.Add(null); }
        }
        bd.status = "Holds now, of all the records they have set"; bd.buttons = new[] { "_Back" };
        hud.ShowBoard(bd, e =>
        {
            SFX?.Tick();
            if (e.StartsWith("row:")) { int i = int.Parse(e.Substring(4)); if (i < act.Count) act[i]?.Invoke(); return; }
            if (e.StartsWith("btn:")) OpenRecords(recCid, recFromCard);
        });
    }
    void ShowRecords()
    {
        var ci = CourseOf(recCid); int par = 0;
        try { var ta = Resources.Load<TextAsset>(recCid + "/tips"); var T = ta ? JsonUtility.FromJson<TipsData>(ta.text) : null; if (T?.par != null) foreach (var p in T.par) par += p; } catch { }
        var bd = new Hud.Board { eyebrow = "Course records" + (par > 0 ? " · par " + par : ""), title = ci?.name ?? recCid, date = ci?.town ?? "", prevOn = true, nextOn = true };   // (‹ ›: recStep, the courses by state then name)
        int myRank = 0, mineAt = -1;
        if (recRows == null) bd.empty = "Loading…";
        else if (recErr) bd.empty = recCode == 404 ? "Course records aren’t switched on yet." : "Couldn’t load the records. Check your connection.";
        else
        {
            int rank = 0, prevS = int.MinValue;
            for (int i = 0; i < recRows.Count; i++)
            {
                var r = recRows[i]; bool me = PMine(new Row { name = r.name, pid = r.pid }); if (me && mineAt < 0) mineAt = i;
                if (i >= 100) continue;
                if (r.strokes != prevS) { rank = i + 1; prevS = r.strokes; }
                if (me && myRank == 0) myRank = rank;
                bd.rows.Add((rank.ToString(), r.name + (r.day != null ? "  · Daily " + DayNice(r.day) : ""), DiffStr(r.toPar), r.strokes.ToString(), me, r.holes != null));
            }
            bd.empty = "No rounds yet. Finish a Quick play round here, or play this course when it comes up as the daily round.";
            int n = recRows.Count;
            if (n > 0)
            {
                string st = n + (n == 1 ? " golfer" : " golfers") + " · best round each";
                if (myRank > 0) { int ties = 0; foreach (var r in recRows) if (r.strokes == recRows[myRank - 1].strokes) ties++; st += " · you’re " + (ties > 1 ? "tied " : "") + Ordinal(myRank); }
                else if (mineAt >= 0) st += " · you’re outside the top 100";
                bd.status = "Tap a golfer for their card · " + st;
            }
        }
        bd.tally = TallyText;
        bd.buttons = new[] { "_Back" };
        hud.ShowBoard(bd, e =>
        {
            SFX?.Tick();
            if (e == "tally") { if (holders.Count > 0) ShowHolders(-1); return; }
            if (e == "prev" || e == "next")
            {
                var L = new List<CourseInfo>(Courses); L.Sort((a, b2) => a.state != b2.state ? string.CompareOrdinal(a.state, b2.state) : string.Compare(a.name, b2.name, StringComparison.OrdinalIgnoreCase));
                int i = L.FindIndex(x => x.id == recCid), n = L.Count; OpenRecords(L[((i < 0 ? 0 : i) + (e == "prev" ? -1 : 1) + n) % n].id, recFromCard); return;
            }
            if (e.StartsWith("row:")) { int i = int.Parse(e.Substring(4)); if (recRows != null && i < recRows.Count) RecCard(recRows[i]); return; }
            if (e.StartsWith("btn:")) { hud.HidePaper(); recTok++; if (homeUp) RefreshHome(true); else if (recFromCard) HoleDone(); else ShowHome(); }
        });
    }
    void RecCard(RecRow r, Spec S = null, bool loaded = false)
    {
        int[] par = new int[18]; int tp = 0; string cid = recCid;
        try { var ta = Resources.Load<TextAsset>(cid + "/tips"); var T = ta ? JsonUtility.FromJson<TipsData>(ta.text) : null; if (T?.par != null) for (int k = 0; k < 18 && k < T.par.Length; k++) { par[k] = T.par[k]; tp += par[k]; } } catch { }
        string when = r.day != null ? " · daily round " + DayNice(r.day) : r.at.Length >= 10 ? " · " + DayNice(r.at.Substring(0, 10)) : "";
        bool can = r.id != null || r.day != null; if (!can) loaded = true;
        Action back = () => { recCid = cid; RecCard(r, S, true); };
        var c = new Hud.Paper { eyebrow = (CourseOf(cid)?.name ?? cid) + " · course records", title = r.name, pars = par, scores = r.holes, totalPar = tp,
            note = r.strokes + " strokes · " + DiffStr(r.toPar) + when + (!loaded ? " · loading replay…" : S != null ? " · tap a gold hole number to watch it" : " · no replay for this round"),
            legend = "Circle birdie · double circle eagle or better · square bogey · double square double or worse",
            buttons = S != null ? new[] { "!Watch the round", "_Back to the records" } : new[] { "!Back to the records" } };
        if (S != null) { c.watch = new bool[18]; foreach (var h in S.holes) c.watch[h] = true; c.onHole = h => { hud.HidePaper(); SpecFrom(S, h, cid, r.day, r.name, r.holes, back); }; }
        int tok = ++cardTok;
        hud.ShowPaper(c, k => { cardTok++; if (S != null && k == 0) SpecFrom(S, S.holes[0], cid, r.day, r.name, r.holes, back); else ShowRecords(); });
        if (!loaded) StartCoroutine(SpecFetch(r.day != null ? "daily_scores?select=shots&day=eq." + r.day + "&player_id=eq." + Uri.EscapeDataString(r.pid) + "&limit=1" : "course_scores?select=shots&id=eq." + Uri.EscapeDataString(r.id) + "&limit=1",
            S2 => { if (tok == cardTok) RecCard(r, S2, true); }));
    }
}
