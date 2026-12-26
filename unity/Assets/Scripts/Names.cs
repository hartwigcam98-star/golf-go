using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

/* Names on the leaderboards (Dec 25 2026, for the App Store's rules on what players post): a rude name can't be picked, one that is
   already on a board shows as "Golfer", and any golfer can be reported and hidden from their card (Reports.cs).
   The check looks through look-alike characters (sh1t, $hit), dots and spaces between letters, and stretched letters. The short words
   count only as a whole word, so Takeshita, Hancock and Cassidy are fine. The lists are in rot13 to keep them out of plain sight. */
public static class Names
{
    const string Any = "shpx shx zbgures avtt snttbg phag ovgpu juber chffl cravf intvan pbpxfhpx nffubyr wnpxbss wrexbss ohyyfuvg fuvgurnq fuvgsnpr ergneq uvgyre qvyqb wvmm oybjwbo unaqwbo jrgonpx ornare gbjryurnq genaal crqbcu";
    const string Word = "fuvg fuvggl nff nefr pbpx phz gvgf gvggvrf anmv anmvf xxx encr encvfg xvxr fcvp puvax tbbx pbba snt sntf qlxr cnxv fyhg fyhgf cbea jnax jnaxre gjng cevpx nany nahf obare avt avtn phpx crqb cnrqb vfvf";
    static HashSet<string> word; static string[] any;
    static string Rot(string s) { var b = new StringBuilder(s.Length); foreach (char c in s) b.Append(c >= 'a' && c <= 'z' ? (char)('a' + (c - 'a' + 13) % 26) : c); return b.ToString(); }
    static char Look(char c) { int i = "01345$@!7|".IndexOf(c); return i < 0 ? c : "oieassaitl"[i]; }
    static bool BadToken(string t)
    {
        foreach (var u in new[] { t, Regex.Replace(t, @"(.)\1+", "$1"), Regex.Replace(t, @"(.)\1{2,}", "$1$1") })
        {
            if (word.Contains(u) || (u != t && Rot(u) == "avtre")) return true;   // (stretched only: Niger itself is a place)
            foreach (var a in any) if (u.Contains(a)) return true;
        }
        return false;
    }
    public static bool Ok(string name)
    {
        if (string.IsNullOrEmpty(name)) return true;
        if (any == null) { any = Rot(Any).Split(' '); word = new HashSet<string>(Rot(Word).Split(' ')); }
        var run = new StringBuilder();   // (letters on their own, joined: "f u n")
        foreach (var part in name.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var b = new StringBuilder(); foreach (char c0 in part) { char c = Look(c0); if (c >= 'a' && c <= 'z') b.Append(c); }
            if (b.Length == 1) { run.Append(b); continue; }
            if (run.Length > 0) { if (BadToken(run.ToString())) return false; run.Clear(); }
            if (b.Length > 0 && BadToken(b.ToString())) return false;
        }
        return run.Length == 0 || !BadToken(run.ToString());
    }
    // the name as a board shows it
    public static string Shown(string name) => string.IsNullOrWhiteSpace(name) || !Ok(name) ? "Golfer" : name;

    // ---- golfers this phone has hidden (by their player id) ----
    static HashSet<string> hid;
    static HashSet<string> Hid => hid ??= new HashSet<string>(PlayerPrefs.GetString("hidden", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
    public static int HiddenCount => Hid.Count;
    public static bool Hidden(string pid) => !string.IsNullOrEmpty(pid) && pid != Online.Pid && Hid.Contains(pid);
    public static void Hide(string pid) { if (string.IsNullOrEmpty(pid) || pid == Online.Pid) return; Hid.Add(pid); Keep(); }
    public static void ShowAll() { Hid.Clear(); Keep(); }
    static void Keep() { PlayerPrefs.SetString("hidden", string.Join(",", Hid)); PlayerPrefs.Save(); }
}
