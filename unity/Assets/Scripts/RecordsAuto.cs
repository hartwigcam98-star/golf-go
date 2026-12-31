using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using GolfGo.Sim;

/* A finished round posts itself to the course records (Dec 31 2026, Cam; daily-round.js recOwed): a full Quick play round from the back
   tees, as the daily round already does. The round is written to rec-owed.json before it is sent, so one with no signal (or with the
   app closed on it) posts later: on the next launch, after the next round, or when the records are opened. A round that has been sent
   once is looked up first (its course, this phone's id, its seed), so it can't be posted twice. With no name yet the card still has
   its Post button, which asks for one (Records.cs RecPost). */
public partial class HoleTest
{
    [Serializable] class OwedRec { public string cid, shots; public int seed, strokes, toPar; public int[] holes; public bool tried; }
    [Serializable] class OwedFile { public List<OwedRec> list = new List<OwedRec>(); }
    const int OwedMax = 20;
    static string OwedPath => Path.Combine(Application.persistentDataPath, "rec-owed.json");
    static OwedFile OwedLoad() { try { if (File.Exists(OwedPath)) return JsonUtility.FromJson<OwedFile>(File.ReadAllText(OwedPath)) ?? new OwedFile(); } catch (Exception e) { Debug.Log("[records] owed " + e.Message); } return new OwedFile(); }
    static void OwedStore(OwedFile f) { try { if (f.list.Count == 0) File.Delete(OwedPath); else File.WriteAllText(OwedPath, JsonUtility.ToJson(f)); } catch (Exception e) { Debug.Log("[records] owed " + e.Message); } }
    static bool OwedSame(OwedRec a, OwedRec b) => a.cid == b.cid && a.seed == b.seed;
    static void OwedDrop(OwedRec o) { var f = OwedLoad(); if (f.list.RemoveAll(x => OwedSame(x, o)) > 0) OwedStore(f); }
    static void OwedAdd(OwedRec o)
    {
        var f = OwedLoad(); if (f.list.Exists(x => OwedSame(x, o))) return;
        f.list.Add(o); while (f.list.Count > OwedMax) f.list.RemoveAt(0); OwedStore(f);
    }
    // the round just finished: kept, then sent
    void RecAuto(RecPend P)
    {
        P.auto = true; OwedAdd(new OwedRec { cid = P.cid, shots = P.shots, seed = P.seed, strokes = P.strokes, toPar = P.toPar, holes = P.holes });
        StartCoroutine(RecOwed());
    }
    bool owedBusy;
    // everything owed, one at a time (a round finished while this runs is picked up too)
    IEnumerator RecOwed()
    {
        if (owedBusy || Online.Name == "") yield break; owedBusy = true;
        var seen = new HashSet<string>();
        while (true)
        {
            var o = OwedLoad().list.Find(x => !seen.Contains(x.cid + "|" + x.seed)); if (o == null) break;
            seen.Add(o.cid + "|" + o.seed); yield return RecOwedSend(o);
        }
        owedBusy = false;
    }
    IEnumerator RecOwedSend(OwedRec o)
    {
        bool Mine() => recPend != null && recPend.auto && recPend.cid == o.cid && recPend.seed == o.seed; bool first = !o.tried;
        void Done(bool say)
        {
            OwedDrop(o); tallyOld = true; clubAt = -9999; if (Mine()) recPend.done = true;
            if (say) hud.Toast("POSTED", (CourseOf(o.cid)?.name ?? CourseTitle(o.cid)) + " records", Hud.Mint);
        }
        if (o.tried)
        {   // sent before: is it there?
            long c0 = 0; string was = null;
            yield return Online.Rest("GET", "course_scores?select=holes,pin:shots->pin&course=eq." + Uri.EscapeDataString(o.cid) + "&player_id=eq." + Uri.EscapeDataString(Online.Pid) + "&order=created_at.desc&limit=1000", null, (c, t) => { c0 = c; if (c == 200) was = t; });
            if (was == null) { Debug.Log("[records] owed check " + c0); yield break; }
            bool there = false, read = false; try { there = OwedThere(was, o.seed, o.holes); read = true; } catch (Exception e) { Debug.Log("[records] owed check " + e.Message); }
            if (!read) yield break; if (there) { Done(false); yield break; }
        }
        else { var f = OwedLoad(); var k = f.list.Find(x => OwedSame(x, o)); if (k != null) { k.tried = true; OwedStore(f); } }
        string Body(string shots) { var b2 = new Online.Obj().S("course", o.cid).S("player_id", Online.Pid).S("name", Online.Name).N("strokes", o.strokes).N("to_par", o.toPar).Ints("holes", o.holes); if (!string.IsNullOrEmpty(shots)) b2.Raw("shots", shots); return b2.ToString(); }
        long code = 0; string text = "";
        yield return Online.Rest("POST", "course_scores", Body(o.shots), (c, t) => { code = c; text = t; });
        if (!string.IsNullOrEmpty(o.shots) && code >= 400 && code < 500 && code != 404) yield return Online.Rest("POST", "course_scores", Body(null), (c, t) => { code = c; text = t; });   // (the shots turned down: the score alone)
        if (code >= 200 && code < 300) { Done(true); yield break; }
        Debug.Log("[records] owed post " + code + " " + text);
        if (code == 400 || code == 409 || code == 422) { OwedDrop(o); if (Mine()) recPend.auto = false; }   // (turned down for good: the card's button is there to try by hand)
        else if (first && Mine()) hud.Toast("ROUND SAVED", "It posts when you’re back online", Hud.Cream);
    }
    // is this round among the player's posted ones (by its seed; one posted without its shots, by the same score on every hole)
    static bool OwedThere(string text, int seed, int[] holes)
    {
        foreach (var x in (List<object>)MiniJson.Parse(text))
        {
            var j = (Dictionary<string, object>)x; j.TryGetValue("pin", out var pin);
            if (pin != null) { if (Convert.ToInt64(pin) == seed) return true; continue; }
            if (!(j.TryGetValue("holes", out var h) && h is List<object> hl) || hl.Count != holes.Length) continue;
            bool same = true; for (int i = 0; i < holes.Length && same; i++) same = hl[i] != null && Convert.ToInt32(hl[i]) == holes[i]; if (same) return true;
        }
        return false;
    }
    /* the rounds finished on this phone before rounds posted themselves and never posted (Cam's at Lely, Dec 31). Their scores are in the
       stats; the shots only of the last one played (shots-round.json holds one round), so the others post without a replay. Once, only
       rounds finished since Dec 31 2026, and each is looked up first (tried), so one that was posted by hand isn't posted again. */
    static void OwedRescue()
    {
        if (PlayerPrefs.GetInt("rec-rescue2", 0) == 1) return; PlayerPrefs.SetInt("rec-rescue2", 1); PlayerPrefs.Save();
        long since = new DateTimeOffset(2026, 12, 31, 6, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds(); string gol = PlayerPrefs.GetString("golfer", "ch06");
        foreach (var R in StatsD.rounds)
        {
            if (R.daily || !R.done || R.tee != 0 || R.n != 18 || R.t < since || !R.key.StartsWith("r:") || Array.Exists(R.score, s => s <= 0)) continue;
            int bar = R.key.LastIndexOf('|'); if (bar < 0 || !int.TryParse(R.key.Substring(bar + 1), out int seed)) continue;
            OwedAdd(new OwedRec { cid = R.cid, seed = seed, strokes = R.Strokes, toPar = R.ToPar, holes = (int[])R.score.Clone(), tried = true, shots = ShotsBody("round", R.key, gol, seed, -1, 4) });
        }
    }
}
