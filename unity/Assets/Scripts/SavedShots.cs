using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/* Saved shots (saved-shots.js hlSave / openHl / hlPlay / hlDelete): during a replay of your own shot, ☆ Save keeps it on this phone
   (up to 40, newest first) in the same packed form the web posts with scores (ShotLog.cs ShotPack). Saved shots on the home screen
   lists them; each one can be watched (the hole loads with that round's pins, the golfer swings from where they stood and the ball
   follows its saved path, as when watching a round) or deleted. */
public partial class HoleTest
{
    const int HL_MAX = 40;
    [Serializable] class HlItem { public long id; public string cid, title, sub, day, ch, s; public int hi, seed, pv; }
    [Serializable] class HlFile { public List<HlItem> a = new List<HlItem>(); }
    static string HlPath => Path.Combine(Application.persistentDataPath, "saved-shots.json");
    static HlFile HlLoad() { try { if (File.Exists(HlPath)) return JsonUtility.FromJson<HlFile>(File.ReadAllText(HlPath)) ?? new HlFile(); } catch { } return new HlFile(); }
    static bool HlStore(HlFile f) { try { File.WriteAllText(HlPath, JsonUtility.ToJson(f)); return true; } catch (Exception e) { Debug.Log("[saved] " + e.Message); return false; } }
    static int HlCount => HlLoad().a.Count;

    // what the last shot was, kept when it finished (EndRec): its packed path and the line for the list
    string lastPack, lastSub; bool lastSaved; int lastHi;
    void HlNote()
    {
        lastSaved = false; lastHi = hi; lastPack = null; try { lastPack = ShotPack(); } catch { }
        var R = last?.rec; if (R == null || R.Count < 2) { lastSub = ""; return; }
        float d = Vector2.Distance(new Vector2(R[0].y, R[0].z), new Vector2(R[R.Count - 1].y, R[R.Count - 1].z));
        string res = last.holed ? Cap1(ScoreName(strokes, D.par).Replace("!", "").ToLowerInvariant()) : "";
        lastSub = (last.putt ? Mathf.RoundToInt(d * 3) + " ft putt" : C.name + " · " + Mathf.RoundToInt(d) + " yds") + (res != "" ? " · " + res : "");
    }
    bool HlCanSave => st == S.Replay && !spec && lastPack != null && !lastSaved;
    void HlSave()
    {
        if (!HlCanSave) return;
        var f = HlLoad();
        f.a.Insert(0, new HlItem { id = DateTime.UtcNow.Ticks, cid = CourseId, hi = lastHi, seed = roundSeed, pv = pinV, day = daily ? dailyDayCur : null, ch = golferId, title = CourseName + " · hole " + (lastHi + 1), sub = lastSub, s = lastPack });
        while (f.a.Count > HL_MAX) f.a.RemoveAt(f.a.Count - 1);
        if (HlStore(f)) { lastSaved = true; SFX?.Tick(); hud.Toast("SHOT SAVED", "Find it under Saved shots on the home screen", Hud.Mint); }
        else hud.Toast("COULD NOT SAVE", "This phone is out of space for saved shots", Hud.Hex("#ff9b6a"));
    }
    void OpenHl()
    {
        var f = HlLoad(); var bd = new Hud.Board { eyebrow = "Replays", title = "Saved shots", nav = false, date = f.a.Count == 0 ? "" : f.a.Count + (f.a.Count == 1 ? " shot" : " shots") + " · tap one to watch it",
            empty = "No saved shots yet. During a replay, tap Save shot to keep it here.", buttons = new[] { "_Back" } };
        for (int i = 0; i < f.a.Count; i++)
        {
            var x = f.a[i]; string when = new DateTime(x.id, DateTimeKind.Utc).ToLocalTime().ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture);
            bd.rows.Add(((i + 1).ToString(), x.title + "  · " + x.sub + " · " + when, "›", "", false, true));
        }
        hud.ShowBoard(bd, ev =>
        {
            if (ev.StartsWith("row:") && int.TryParse(ev.Substring(4), out int k) && k < f.a.Count) { SFX?.Tick(); HlCard(f.a[k]); return; }
            if (ev.StartsWith("btn:")) { SFX?.Tick(); hud.HidePaper(); if (homeUp) RefreshHome(true); }
        });
    }
    void HlCard(HlItem x)
    {
        // (Delete is held to confirm: HudCraft 2; Share video: ShotVideo.cs, iPhone only)
        void Show() => hud.ShowPaper(new Hud.Paper { eyebrow = "Saved shot", title = x.title, note = x.sub, buttons = VidCan ? new[] { "!Watch", "~Share video", "#Hold to delete", "_Back" } : new[] { "!Watch", "#Hold to delete", "_Back" } }, k =>
        {
            SFX?.Tick();
            if (VidCan) { if (k == 1) { HlVideo(x); return; } if (k > 1) k--; }   // (ShotVideo.cs)
            if (k == 0) HlPlay(x);
            else if (k == 1) { var f = HlLoad(); f.a.RemoveAll(q => q.id == x.id); HlStore(f); hud.Toast("DELETED", x.title, Hud.Coral); OpenHl(); }
            else OpenHl();
        });
        Show();
    }
    void HlPlay(HlItem x)
    {
        if (CourseOf(x.cid) == null) { hud.Toast("NOT IN THE APP", "That course isn’t in this version", Hud.Coral); return; }
        var S = SpecParse("{\"pin\":" + x.seed + ",\"pv\":" + (x.pv > 0 ? x.pv : 2) + ",\"s\":[" + x.s + "]}"); if (S == null) { hud.Toast("CAN’T PLAY", "That saved shot couldn’t be read", Hud.Coral); return; }
        foreach (var q in S.s) q.h = x.hi; S.holes.Clear(); S.holes.Add(x.hi);
        hud.HidePaper(); SpecStart(S, x.cid, x.day, x.title, null, () => OpenHl());
    }
}
