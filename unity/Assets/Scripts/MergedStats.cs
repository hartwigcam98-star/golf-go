using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using GolfGo.Sim;

/* The Me tab for a golfer who plays on more than one id (Cam: Pappa, OgTwig and Cam): their stats are this phone's rounds and the rounds
   posted under their name (the web, another phone, and this one: its rounds from before the stats began get their greens and putts
   from their replays, Stats.Merge). The posted ones are kept in a file of their own (posted2-<name>/stats.json),
   never in this phone's: a different name on this phone puts its stats back as they were. Read in once per launch, when the Me tab
   opens: the scores of every round, then the replays (greens, putts, drives) of the new ones only, ReplayPage at a time. A page that
   can't be had is left for the next launch. */
public partial class HoleTest
{
    static readonly string[] WebMerge = { "cam", "pappa", "ogtwig" };
    static Stats webD; static string webName, webAsked;
    static Stats WebD
    {
        get
        {
            string n = Online.Name.Trim().ToLowerInvariant(); if (Array.IndexOf(WebMerge, n) < 0) return null;
            if (webD != null && webName == n) return webD;
            string dir = null; try { dir = Path.Combine(Application.persistentDataPath, "posted2-" + n); Directory.CreateDirectory(dir); foreach (var o in new[] { "stats-", "posted-" }) { var old = Path.Combine(Application.persistentDataPath, o + n); if (Directory.Exists(old)) Directory.Delete(old, true); }   // (builds 153 and 154: gimmes read as penalties; no lies)
                } catch (Exception e) { Debug.Log("[web stats] " + e.Message); dir = null; }
            webD = new Stats(dir); webD.Load(); webName = n; return webD;
        }
    }
    void WebImport() { var W = WebD; if (W == null || webAsked == webName) return; webAsked = webName; StartCoroutine(WebFetch(W, webName)); }
    IEnumerator WebFetch(Stats W, string name)
    {
        string who = "&name=ilike." + name; int got = 0; bool failed = false;
        foreach (bool day in new[] { true, false })
        {
            string tb = day ? "daily_scores" : "course_scores", text = null;
            yield return Online.Rest("GET", tb + "?select=course,strokes,to_par,holes,created_at,name,player_id" + (day ? ",day" : "") + who + "&order=" + (day ? "strokes.asc,created_at.asc" : "created_at.desc") + "&limit=1000", null, (c, t) => { if (c == 200) text = t; });
            if (text == null) { failed = true; continue; }
            // the rounds that aren't here yet: into a set of their own first, then a page of them at a time with their replays
            var fresh = new List<(StatRound R, string at)>();
            Try("web stats", () =>
            {
                var had = new HashSet<string>(); foreach (var x in W.rounds) had.Add(x.key);
                var all = new Stats(null); all.rounds.AddRange(W.rounds);
                TheirRows(all, new Row { name = name }, text, day, new Dictionary<string, Dictionary<string, object>>(), (R, j) => { if (!had.Contains(R.key)) fresh.Add((R, (string)j["created_at"])); });
            });
            for (int i = 0; i < fresh.Count; i += ReplayPage)
            {
                var pg = fresh.GetRange(i, Math.Min(ReplayPage, fresh.Count - i)); string shots = null;
                string ats = string.Join(",", pg.ConvertAll(x => "\"" + x.at + "\""));
                yield return Online.Rest("GET", tb + "?select=created_at,shots&shots=not.is.null" + who + "&created_at=in.(" + Uri.EscapeDataString(ats) + ")", null, (c, t) => { if (c == 200) shots = t; });
                if (shots == null) { failed = true; break; }
                Try("web replays", () =>
                {
                    var reps = new Dictionary<string, Dictionary<string, object>>(); TheirReplays(shots, "x", reps);
                    foreach (var x in pg)
                    {
                        if (reps.TryGetValue("x|" + x.at, out var S)) try { TheirHoles(x.R, S); } catch (Exception e) { Debug.Log("[web stats] a replay was skipped: " + e.Message); }
                        W.rounds.Add(x.R); got++;
                    }
                    W.Save();
                });
            }
        }
        if (failed && webAsked == name) webAsked = null;   // (the next time the Me tab opens asks again)
        if (got > 0) { Debug.Log("[web stats] read in " + got + " rounds"); if (homeUp && homeTab == "me" && !hud.OverHome) RefreshHome(true); }
    }
}
