using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/* The web game's online side (daily-round.js DAILY, dailyHdr, dailyPid, dailyName): the same Supabase project and its public
   (anon) key, so the app's daily scores, feedback and course requests land in the same tables as the web's. Only the public key is
   here: the server's own rules decide what it may do (post a score, read the board, send a note). */
public static class Online
{
    public const string Url = "https://rgzpfjstfgygqdfmiqdh.supabase.co";
    public const string Key = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6InJnenBmanN0Zmd5Z3FkZm1pcWRoIiwicm9sZSI6ImFub24iLCJpYXQiOjE3OTA4NjE1OTMsImV4cCI6MjEwNjQzNzU5M30._G3yxO9ssvNKkMymv7WWZOd2wiG-OB8dvRfm_ZLu3ig";
    // dailyPid: this phone's player id (made once; the web keeps its own in the browser)
    public static string Pid
    {
        get
        {
            var id = PlayerPrefs.GetString("pid", "");
            if (id == "")
            {
                const string al = "abcdefghijklmnopqrstuvwxyz0123456789"; var sb = new StringBuilder("p");
                for (int i = 0; i < 8; i++) sb.Append(al[UnityEngine.Random.Range(0, al.Length)]);
                sb.Append(Base36(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())); id = sb.ToString(); PlayerPrefs.SetString("pid", id); PlayerPrefs.Save();
            }
            return id;
        }
    }
    static string Base36(long v) { const string al = "0123456789abcdefghijklmnopqrstuvwxyz"; var s = ""; do { s = al[(int)(v % 36)] + s; v /= 36; } while (v > 0); return s; }
    // the name on the leaderboard (16 characters, as the web's #dNameIn)
    public static string Name { get => PlayerPrefs.GetString("name", ""); set { PlayerPrefs.SetString("name", Clean(value, 16)); PlayerPrefs.Save(); } }
    public static string Clean(string s, int max) { s = System.Text.RegularExpressions.Regex.Replace(s ?? "", @"\s+", " ").Trim(); return s.Length > max ? s.Substring(0, max).Trim() : s; }
    public static string Ver => "unity " + Application.version;
    // a REST call: method, path under /rest/v1/, an optional JSON body; done(status, text): status 0 when the server couldn't be reached
    public static IEnumerator Rest(string method, string path, string json, Action<long, string> done)
    {
        using (var r = new UnityWebRequest(Url + "/rest/v1/" + path, method))
        {
            r.downloadHandler = new DownloadHandlerBuffer();
            if (json != null) { r.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)); r.SetRequestHeader("Content-Type", "application/json"); r.SetRequestHeader("Prefer", "return=minimal"); }
            r.SetRequestHeader("apikey", Key); r.SetRequestHeader("Authorization", "Bearer " + Key); r.timeout = 25;
            yield return r.SendWebRequest();
            long code = r.result == UnityWebRequest.Result.ConnectionError || r.result == UnityWebRequest.Result.DataProcessingError ? 0 : r.responseCode;
            done?.Invoke(code, r.downloadHandler != null ? r.downloadHandler.text : "");
        }
    }
    // ---- a small JSON writer (the bodies are a handful of fields) ----
    public static string Q(string s)
    {
        if (s == null) return "null"; var sb = new StringBuilder("\"");
        foreach (char c in s)
        {
            if (c == '"') sb.Append("\\\""); else if (c == '\\') sb.Append("\\\\"); else if (c == '\n') sb.Append("\\n"); else if (c == '\r') sb.Append("\\r"); else if (c == '\t') sb.Append("\\t");
            else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
        }
        return sb.Append('"').ToString();
    }
    public class Obj
    {
        readonly List<string> p = new List<string>();
        public Obj S(string k, string v) { p.Add(Q(k) + ":" + Q(v)); return this; }
        public Obj N(string k, double v) { p.Add(Q(k) + ":" + v.ToString(System.Globalization.CultureInfo.InvariantCulture)); return this; }
        public Obj B(string k, bool v) { p.Add(Q(k) + ":" + (v ? "true" : "false")); return this; }
        public Obj Raw(string k, string json) { p.Add(Q(k) + ":" + (json ?? "null")); return this; }
        public Obj Ints(string k, IList<int> v) { var sb = new StringBuilder("["); for (int i = 0; i < v.Count; i++) { if (i > 0) sb.Append(','); sb.Append(v[i]); } p.Add(Q(k) + ":" + sb.Append(']')); return this; }
        public override string ToString() => "{" + string.Join(",", p) + "}";
    }
}
