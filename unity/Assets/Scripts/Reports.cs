using System;
using System.Collections.Generic;
using UnityEngine;

/* Reporting a golfer from their card, and the Privacy & credits page (Dec 25 2026). Reports and "delete my data" go to the same
   feedback table as notes, marked [Report] and [Delete], for a person to act on. */
public partial class HoleTest
{
    // from a golfer's card: back returns to it, gone to the board after hiding them
    void ReportGolfer(string name, string pid, string where, Action back, Action gone)
    {
        hud.HidePaper(); bool busy = false;
        var opts = new List<(string, string, bool)> { ("Report and hide", "We’ll take a look; you won’t see them here", true),
            ("Just hide", "On this phone. Settings brings them back", false), ("Cancel", "", false) };
        hud.ShowChoice("Report a golfer", name, "Is the name offensive, or the round not real?", opts, k =>
        {
            if (busy) return; SFX?.Tick();
            if (k == 2) { hud.HideChoice(); back(); return; }
            busy = true; Names.Hide(pid); BoardsForget(pid); hud.HideChoice(); gone();
            if (k == 1) { hud.Toast("HIDDEN", name, Hud.Mint); return; }
            string ctx = new Online.Obj().Raw("report", new Online.Obj().S("pid", pid).S("name", name).S("where", where).ToString()).S("ver", Online.Ver).B("app", true).ToString();
            StartCoroutine(SendFeedback("other", "[Report] " + name + " (" + pid + ") · " + where, ctx, null, (ok, err) =>
                hud.Toast(ok ? "REPORTED" : "HIDDEN", ok ? "Thanks. We’ll take a look" : "The report didn’t send. Check your connection", ok ? Hud.Mint : Hud.Coral)));
        });
    }
    void BoardsForget(string pid) { boardRows?.RemoveAll(r => r.pid == pid); recRows?.RemoveAll(r => r.pid == pid); calRows.Clear(); }

    // ---------- Privacy & credits (Resources/legal.json; the privacy part matches privacy.html) ----------
    void OpenLegal(int open = -1)
    {
        var L = new List<(string, string)>();
        try { var ta = Resources.Load<TextAsset>("legal"); foreach (var x in JsonUtility.FromJson<FaqList>(ta.text).faq) L.Add((x.q, x.a)); } catch (Exception e) { Debug.Log("[legal] " + e.Message); }
        hud.ShowFaq(L, open, k => OpenLegal(k), AskDelete, () => { if (homeUp) RefreshHome(true); }, "ABOUT", "Privacy & credits", "Close", "Delete my online data");
    }
    void AskDelete()
    {
        bool busy = false;
        var opts = new List<(string, string, bool)> { ("Ask for it to be deleted", "This can’t be undone", false), ("Keep it", "", true) };
        hud.ShowChoice("Your data", "Delete my online data?", "We’ll delete the scores, replays, notes and\nreports sent from this phone. Rounds in\nprogress and settings stay on the phone.", opts, k =>
        {
            if (busy) return; SFX?.Tick();
            if (k == 1) { hud.HideChoice(); OpenLegal(); return; }
            busy = true; string pid = Online.Pid;
            StartCoroutine(SendFeedback("other", "[Delete] " + pid, new Online.Obj().S("delete", pid).S("ver", Online.Ver).B("app", true).ToString(), null, (ok, err) =>
            {
                hud.HideChoice(); hud.Toast(ok ? "REQUEST SENT" : "NOT SENT", ok ? "We’ll delete it" : "Check your connection and try again", ok ? Hud.Mint : Hud.Coral); OpenLegal();
            }));
        });
    }
}
