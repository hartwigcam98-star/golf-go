using System.Runtime.InteropServices;
using UnityEngine;

/* Share my score (a-golfer-s-daily.js dailyShare): the day, the course, the score and a coloured square per hole
   (🟨 eagle or better, 🟩 birdie, ⬜ par, 🟧 bogey, 🟥 double or worse), front nine over back nine, and the game's link.
   On the phone the share sheet (Plugins/iOS/GGShare.mm); elsewhere it's copied. */
public partial class HoleTest
{
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void GGShareText(string text);
#endif
    const string WebLink = "https://hartwigcam98-star.github.io/golf-go/";
    void DailyShare()
    {
        var me = DailyToday(); if (me == null || !me.done) return;
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 18; i++)
        {
            int d = me.scores[i] - me.pars[i];
            sb.Append(d <= -2 ? "\U0001F7E8" : d == -1 ? "\U0001F7E9" : d == 0 ? "⬜" : d == 1 ? "\U0001F7E7" : "\U0001F7E5");
            if (i == 8) sb.Append('\n');
        }
        string txt = "Golf Go daily · " + DayNice(me.day) + "\n" + (CourseOf(me.cid)?.name ?? me.cid) + ": " + me.total + " (" + DiffStr(me.toPar) + ")\n" + sb + "\n" + WebLink;
        SFX?.Tick();
#if UNITY_IOS && !UNITY_EDITOR
        try { GGShareText(txt); return; } catch (System.Exception e) { Debug.Log("[share] " + e.Message); }
#endif
        GUIUtility.systemCopyBuffer = txt; hud.Toast("COPIED", "Paste it to your friends", Hud.Mint);
    }
}
