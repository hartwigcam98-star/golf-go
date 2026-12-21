using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/* Swing lab (Dec 20 2026; step 1 of claude/motion-swing design, Cam: "let's start with it").
   A test screen, opened from Settings → "Swing lab (test)". It records the phone's motion sensors while you swing it like a club,
   finds the parts of each swing (address, top, impact, finish), shows the trace with its readings, and sends each swing's
   readings to the feedback table (kind 'other', message "[SwingLab] …", the readings in ctx) so they can be measured.
   Nothing here touches a round: no shot is played, nothing is saved but a swing counter.
   Readings: GGMotion.mm (device motion ~100 Hz, raw gyroscope as fast as the phone allows). */
public class SwingLab : MonoBehaviour
{
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int GGMotionStart(float dmHz, float rawHz);
    [DllImport("__Internal")] static extern void GGMotionStop();
    [DllImport("__Internal")] static extern int GGMotionRead(float[] o, int max);
    [DllImport("__Internal")] static extern int GGMotionReadRaw(float[] o, int max);
#else
    static int GGMotionStart(float a, float b) => 0;
    static void GGMotionStop() { }
    static int GGMotionRead(float[] o, int max) => 0;
    static int GGMotionReadRaw(float[] o, int max) => 0;
#endif

    static readonly string[] Kinds = { "Smooth full", "Rushed", "Slow and lazy", "Face open", "Face closed", "Half swing", "Chip", "Putt", "Wrist flick", "Anything" };
    const float Rad = 57.29578f;

    Action onClose; MonoBehaviour host;
    Canvas cv; RectTransform root, bKindL, bKindR, bClose; Text tTitle, tStatus, tKind, tRead, tSent;
    Texture2D tex; Color32[] px; const int TW = 640, TH = 300;
    bool sensors; int kind; int sent, failed, sending;

    // all readings since the lab opened (trimmed to the last 40 s)
    readonly List<float[]> dm = new List<float[]>(), raw = new List<float[]>();
    readonly float[] rb = new float[11 * 512], rr = new float[4 * 1024];

    // the swing finder
    enum St { Settle, Ready, Swing, Done }
    St st = St.Settle; float stillSince = -1, swingT0, lastT, quietSince = -1, peak;
    int addrIdx = -1, startIdx = -1;
    Vector3 axis; bool axisSet;
    float topT = -1, impT = -1, impT0 = -1, swEnd = -1;   // impT: the downswing's fastest moment; impT0: back at the address angle
    string lastLine = "";

    public static void Open(MonoBehaviour host, Action onClose)
    {
        var go = new GameObject("SwingLab"); var s = go.AddComponent<SwingLab>(); s.host = host; s.onClose = onClose; s.Build();
    }

    void Build()
    {
        kind = Mathf.Clamp(PlayerPrefs.GetInt("swlabKind", 0), 0, Kinds.Length - 1);
        cv = gameObject.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 900;
        var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(390, 844); sc.matchWidthOrHeight = 0;
        gameObject.AddComponent<GraphicRaycaster>();
        Font fBody = Resources.Load<Font>("Fonts/BarlowSemiCondensed-Medium"), fBold = Resources.Load<Font>("Fonts/BarlowSemiCondensed-Bold"), fDisp = Resources.Load<Font>("Fonts/LilitaOne-Regular");
        var legacy = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); fBody = fBody ? fBody : legacy; fBold = fBold ? fBold : legacy; fDisp = fDisp ? fDisp : fBold;
        var mat = Resources.Load<Material>("Mats/GGUI");

        root = (RectTransform)new GameObject("root", typeof(RectTransform)).transform; root.SetParent(transform, false);
        Stretch(root, 0, 0, 0, 0);
        var bg = root.gameObject.AddComponent<Image>(); bg.color = new Color32(15, 34, 51, 250); bg.raycastTarget = true;   // blocks taps to the game underneath
        if (mat) bg.material = mat;

        float y = 54;
        tTitle = Txt("title", fDisp, 26, new Color32(255, 226, 122, 255), TextAnchor.UpperLeft, mat); Place(tTitle.rectTransform, 20, y, 350, 34); tTitle.text = "Swing lab"; y += 36;
        var sub = Txt("sub", fBody, 14, new Color32(200, 214, 226, 255), TextAnchor.UpperLeft, mat); Place(sub.rectTransform, 20, y, 350, 60);
        sub.text = "A test for Motion swing. Hold the phone in both hands like the top of a club, top of the phone down. Keep still until it says Ready, then swing. Every swing is sent for measuring."; y += 66;
        var warn = Txt("warn", fBold, 13, new Color32(255, 160, 120, 255), TextAnchor.UpperLeft, mat); Place(warn.rectTransform, 20, y, 350, 36);
        warn.text = "Grip tight, clear space all round, nobody nearby. A compact swing is plenty."; y += 40;

        tStatus = Txt("status", fDisp, 30, Color.white, TextAnchor.MiddleCenter, mat); Place(tStatus.rectTransform, 20, y, 350, 40); y += 46;

        tex = new Texture2D(TW, TH, TextureFormat.RGBA32, false); tex.filterMode = FilterMode.Bilinear; px = new Color32[TW * TH];
        var ri = new GameObject("trace", typeof(RectTransform)).AddComponent<RawImage>(); ri.transform.SetParent(root, false); ri.texture = tex; ri.raycastTarget = false; if (mat) ri.material = mat;
        Place(ri.rectTransform, 20, y, 350, 164); y += 170;
        var key = Txt("key", fBody, 12, new Color32(160, 180, 196, 255), TextAnchor.UpperLeft, mat); Place(key.rectTransform, 20, y, 350, 18);
        key.text = "Gold: turning speed along the swing · Grey: raw gyroscope · Lines: top and impact"; y += 22;

        tRead = Txt("read", fBody, 15, Color.white, TextAnchor.UpperLeft, mat); Place(tRead.rectTransform, 20, y, 350, 150); tRead.text = "Readings appear after each swing."; y += 154;
        tSent = Txt("sent", fBody, 13, new Color32(160, 180, 196, 255), TextAnchor.UpperLeft, mat); Place(tSent.rectTransform, 20, y, 350, 36);

        // bottom: ‹ kind › and Close
        bKindL = Btn("kL", "‹", fBold, mat, 20, -150, 56, 52); bKindR = Btn("kR", "›", fBold, mat, 314, -150, 56, 52);
        tKind = Txt("kind", fBold, 18, Color.white, TextAnchor.MiddleCenter, mat); Place(tKind.rectTransform, 80, -150, 230, 52, true);
        var kl = Txt("kindLbl", fBody, 12, new Color32(160, 180, 196, 255), TextAnchor.MiddleCenter, mat); Place(kl.rectTransform, 80, -172, 230, 18, true); kl.text = "What kind of swing is next? (sent with it)";
        bClose = Btn("close", "Close", fBold, mat, 20, -88, 350, 52);
        ShowKind();

        sensors = GGMotionStart(100, 500) == 1;
        tStatus.text = sensors ? "Hold still…" : "No motion sensors here";
        if (!sensors) tRead.text = "This screen needs the iPhone app's motion sensors.";
    }

    void ShowKind() { tKind.text = Kinds[kind]; }

    void Update()
    {
        // taps (the game's own buttons are under the blocking background)
        if (Input.GetMouseButtonDown(0))
        {
            Vector2 p = Input.mousePosition;
            if (Hit(bClose, p)) { Close(); return; }
            if (Hit(bKindL, p)) { kind = (kind + Kinds.Length - 1) % Kinds.Length; PlayerPrefs.SetInt("swlabKind", kind); ShowKind(); }
            else if (Hit(bKindR, p)) { kind = (kind + 1) % Kinds.Length; PlayerPrefs.SetInt("swlabKind", kind); ShowKind(); }
        }
        if (!sensors) return;
        int n;
        while ((n = GGMotionRead(rb, 512)) > 0) for (int i = 0; i < n; i++) { var s = new float[11]; Array.Copy(rb, i * 11, s, 0, 11); dm.Add(s); Step(dm.Count - 1); }
        while ((n = GGMotionReadRaw(rr, 1024)) > 0) for (int i = 0; i < n; i++) { var s = new float[4]; Array.Copy(rr, i * 4, s, 0, 4); raw.Add(s); }
        Trim();
        Draw();
    }

    static Vector3 W(float[] s) => new Vector3(s[1], s[2], s[3]);
    static Quaternion Q(float[] s) => new Quaternion(s[7], s[8], s[9], s[10]);

    // one reading through the swing finder
    void Step(int i)
    {
        var s = dm[i]; float t = s[0], w = W(s).magnitude; lastT = t;
        switch (st)
        {
            case St.Settle:
            case St.Done:
                if (w < .5f) { if (stillSince < 0) stillSince = t; if (t - stillSince >= .5f) { st = St.Ready; addrIdx = i; tStatus.text = "Ready"; tStatus.color = new Color32(140, 230, 150, 255); } }
                else stillSince = -1;
                break;
            case St.Ready:
                if (w < .5f) addrIdx = i;   // the address is the last still moment before the swing
                if (w > 2f) { st = St.Swing; startIdx = i; swingT0 = t; axisSet = false; topT = impT = impT0 = swEnd = -1; peak = 0; quietSince = -1; tStatus.text = "Swinging"; tStatus.color = Color.white; }
                break;
            case St.Swing:
            {
                var v = W(s);
                if (!axisSet) { if (t - swingT0 >= .12f) { Vector3 a = Vector3.zero; for (int k = startIdx; k <= i; k++) a += W(dm[k]); axis = a.normalized; axisSet = true; } break; }
                float sp = Vector3.Dot(v, axis);
                if (topT < 0) { if (sp <= 0 && t - swingT0 > .15f) topT = t; }
                else
                {
                    if (-sp > peak) { peak = -sp; impT = t; }
                    if (impT0 < 0) { float th = Angle(startIdx, i); if (th <= 0) impT0 = t; }
                }
                if (w < .8f) { if (quietSince < 0) quietSince = t; if (t - quietSince >= .4f) { swEnd = t; Finish(i); } } else quietSince = -1;
                if (t - swingT0 > 6f) { st = St.Settle; stillSince = -1; tStatus.text = "Hold still…"; }   // not a swing
                break;
            }
        }
    }

    // the angle turned along the swing axis since the swing began (degrees; positive = back)
    float Angle(int from, int to)
    {
        float a = 0; for (int k = Mathf.Max(from, 1); k <= to; k++) { float dt = dm[k][0] - dm[k - 1][0]; a += Vector3.Dot(W(dm[k]), axis) * dt; }
        return a * Rad;
    }

    void Finish(int endIdx)
    {
        st = St.Done; stillSince = -1;
        if (topT < 0 || impT < 0) { tStatus.text = "Hold still…"; tRead.text = "That didn't look like a swing (no top found)."; return; }
        int iTop = Find(topT), iImp = Find(impT), iImp0 = impT0 > 0 ? Find(impT0) : iImp;
        float back = topT - swingT0, down = (impT0 > 0 ? impT0 : impT) - topT, ratio = down > 0 ? back / down : 0;
        float bAng = Angle(startIdx, iTop), atAddr = impT0 > 0 ? Mathf.Abs(Vector3.Dot(W(dm[iImp0]), axis)) * Rad : 0;
        // the hands' roll at impact against address: the twist about the phone's long (y) axis
        float roll = 0;
        if (addrIdx >= 0) { var rel = Quaternion.Inverse(Q(dm[addrIdx])) * Q(dm[iImp0]); roll = Twist(rel, Vector3.up); }
        // the sample rates and the raw gyroscope's top speed through the swing
        float dmHz = (endIdx - startIdx) / Mathf.Max(.01f, dm[endIdx][0] - dm[startIdx][0]);
        int r0 = raw.FindIndex(x => x[0] >= swingT0), r1 = raw.FindLastIndex(x => x[0] <= dm[endIdx][0]);
        float rawHz = 0, rawMax = 0; bool sat = false;
        if (r0 >= 0 && r1 > r0) { rawHz = (r1 - r0) / Mathf.Max(.01f, raw[r1][0] - raw[r0][0]); for (int k = r0; k <= r1; k++) { var x = raw[k]; rawMax = Mathf.Max(rawMax, new Vector3(x[1], x[2], x[3]).magnitude); if (Mathf.Abs(x[1]) > 34f || Mathf.Abs(x[2]) > 34f || Mathf.Abs(x[3]) > 34f) sat = true; } }

        var ci = CultureInfo.InvariantCulture;
        lastLine = Kinds[kind] + ": back " + back.ToString("0.00", ci) + " s, down " + down.ToString("0.00", ci) + " s, tempo " + ratio.ToString("0.0", ci) + " to 1";
        tRead.text = "<b>" + Kinds[kind] + "</b>\n"
            + "Backswing " + back.ToString("0.00", ci) + " s · downswing " + down.ToString("0.00", ci) + " s · tempo " + ratio.ToString("0.0", ci) + " to 1\n"
            + "Backswing turn " + bAng.ToString("0", ci) + "° · fastest " + (peak * Rad).ToString("0", ci) + "°/s · at address " + atAddr.ToString("0", ci) + "°/s\n"
            + "Hands rolled " + (roll >= 0 ? "+" : "") + roll.ToString("0", ci) + "° at impact\n"
            + "Readings " + dmHz.ToString("0", ci) + " a second · raw " + rawHz.ToString("0", ci) + " · raw top " + (rawMax * Rad).ToString("0", ci) + "°/s" + (sat ? " · <color=#ff9a78>maxed out</color>" : "");
        tRead.supportRichText = true;
        tStatus.text = "Hold still…"; tStatus.color = Color.white;

        // send it: from 0.6 s before the swing to 0.3 s after
        float a = swingT0 - .6f, b = dm[endIdx][0] + .3f;
        StartCoroutine(Send(Kinds[kind], a, b, new[] { back, down, ratio, bAng, peak * Rad, atAddr, roll, dmHz, rawHz, rawMax * Rad, sat ? 1 : 0, topT - a, impT - a, (impT0 > 0 ? impT0 : impT) - a }));
    }

    int Find(float t) { int i = dm.FindIndex(x => x[0] >= t); return i < 0 ? dm.Count - 1 : i; }

    // the twist angle of q about the axis (degrees, signed)
    static float Twist(Quaternion q, Vector3 ax)
    {
        var r = new Vector3(q.x, q.y, q.z); var p = Vector3.Project(r, ax);
        var tw = new Quaternion(p.x, p.y, p.z, q.w); float m = Mathf.Sqrt(tw.x * tw.x + tw.y * tw.y + tw.z * tw.z + tw.w * tw.w);
        if (m < 1e-6f) return 0;
        float ang = 2 * Mathf.Atan2(new Vector3(tw.x, tw.y, tw.z).magnitude / m, tw.w / m) * Rad; if (ang > 180) ang -= 360;
        return Vector3.Dot(p, ax) < 0 ? -ang : ang;
    }

    IEnumerator Send(string k, float a, float b, float[] f)
    {
        sending++; ShowSent();
        var ci = CultureInfo.InvariantCulture; var sb = new StringBuilder(64000);
        sb.Append("{\"lab\":\"swing\",\"kind\":").Append(Online.Q(k)).Append(",\"n\":").Append(PlayerPrefs.GetInt("swlabN", 0) + 1)
          .Append(",\"device\":").Append(Online.Q(SystemInfo.deviceModel)).Append(",\"ver\":").Append(Online.Q(Online.Ver))
          .Append(",\"sum\":["); for (int i = 0; i < f.Length; i++) { if (i > 0) sb.Append(','); sb.Append(f[i].ToString("0.####", ci)); }
        sb.Append("],\"sumKeys\":\"back,down,ratio,backDeg,peakDps,atAddrDps,rollDeg,dmHz,rawHz,rawPeakDps,saturated,topAt,peakAt,impactAt\"");
        sb.Append(",\"dmKeys\":\"t,gx,gy,gz,ax,ay,az,qx,qy,qz,qw\",\"dm\":[");
        bool first = true;
        foreach (var s in dm) { if (s[0] < a || s[0] > b) continue; if (!first) sb.Append(','); first = false; sb.Append('['); for (int j = 0; j < 11; j++) { if (j > 0) sb.Append(','); sb.Append((j == 0 ? s[j] - a : s[j]).ToString(j == 0 ? "0.0000" : "0.#####", ci)); } sb.Append(']'); }
        sb.Append("],\"rawKeys\":\"t,gx,gy,gz\",\"raw\":["); first = true;
        foreach (var s in raw) { if (s[0] < a || s[0] > b) continue; if (!first) sb.Append(','); first = false; sb.Append('['); for (int j = 0; j < 4; j++) { if (j > 0) sb.Append(','); sb.Append((j == 0 ? s[j] - a : s[j]).ToString(j == 0 ? "0.0000" : "0.####", ci)); } sb.Append(']'); }
        sb.Append("]}");
        string body = new Online.Obj().S("player_id", Online.Pid).S("name", Online.Name).S("kind", "other").S("message", "[SwingLab] " + lastLine).Raw("ctx", sb.ToString()).ToString();
        long code = 0;
        yield return Online.Rest("POST", "feedback", body, (c, t) => { code = c; if (!(c >= 200 && c < 300)) Debug.Log("[swinglab] " + c + " " + t); });
        sending--;
        if (code >= 200 && code < 300) { sent++; PlayerPrefs.SetInt("swlabN", PlayerPrefs.GetInt("swlabN", 0) + 1); PlayerPrefs.Save(); } else failed++;
        ShowSent();
    }

    void ShowSent()
    {
        tSent.text = (sent > 0 ? sent + (sent == 1 ? " swing" : " swings") + " sent" : "Nothing sent yet") + (sending > 0 ? " · sending…" : "") + (failed > 0 ? " · " + failed + " couldn't send (check the connection)" : "")
            + " · " + PlayerPrefs.GetInt("swlabN", 0) + " in all";
    }

    void Trim()
    {
        if (dm.Count > 0 && lastT - dm[0][0] > 40f && st != St.Swing)
        {
            float cut = lastT - 30f; int k = dm.FindIndex(x => x[0] >= cut); if (k > 0) { dm.RemoveRange(0, k); addrIdx -= k; startIdx -= k; }
            int r = raw.FindIndex(x => x[0] >= cut); if (r > 0) raw.RemoveRange(0, r);
        }
    }

    // the last 3 s: gold = speed along the swing axis (or |ω| before an axis is known), grey = raw |ω|; full scale ±2,000°/s
    void Draw()
    {
        var bgc = new Color32(10, 24, 37, 255); for (int i = 0; i < px.Length; i++) px[i] = bgc;
        Color32 grid = new Color32(40, 64, 84, 255), gold = new Color32(255, 214, 92, 255), grey = new Color32(150, 160, 170, 255), mark = new Color32(120, 220, 255, 255);
        float t1 = lastT, t0 = t1 - 3f, full = 2000f / Rad;
        int Y(float v) => Mathf.Clamp(Mathf.RoundToInt(TH / 2 + v / full * (TH / 2 - 4)), 0, TH - 1);
        int X(float t) => Mathf.RoundToInt((t - t0) / 3f * (TW - 1));
        for (int x = 0; x < TW; x++) { px[Y(0) * TW + x] = grid; px[Y(full * .5f) * TW + x] = grid; px[Y(-full * .5f) * TW + x] = grid; }
        int px0 = -1, py0 = 0;
        for (int k = raw.Count - 1; k >= 0 && raw[k][0] >= t0; k--) { var s = raw[k]; int x = X(s[0]); if (x < 0 || x >= TW) continue; int yy = Y(new Vector3(s[1], s[2], s[3]).magnitude); px[yy * TW + x] = grey; }
        px0 = -1;
        int from = dm.Count - 1; while (from > 0 && dm[from - 1][0] >= t0) from--;
        for (int k = from; k < dm.Count; k++)
        {
            var s = dm[k]; float v = axisSet && (st == St.Swing || st == St.Done) && s[0] >= swingT0 ? Vector3.Dot(W(s), axis) : W(s).magnitude;
            int x = X(s[0]), yy = Y(v);
            if (px0 >= 0) Line(px0, py0, x, yy, gold); px0 = x; py0 = yy;
        }
        if (topT >= t0) VLine(X(topT), mark); if (impT0 >= t0) VLine(X(impT0), mark); else if (impT >= t0) VLine(X(impT), mark);
        tex.SetPixels32(px); tex.Apply(false);
    }
    void VLine(int x, Color32 c) { if (x < 0 || x >= TW) return; for (int y = 0; y < TH; y += 2) px[y * TW + x] = c; }
    void Line(int x0, int y0, int x1, int y1, Color32 c)
    {
        int dx = Mathf.Abs(x1 - x0), dy = -Mathf.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, e = dx + dy;
        for (int g = 0; g < 4000; g++)
        {
            if (x0 >= 0 && x0 < TW && y0 >= 0 && y0 < TH) { px[y0 * TW + x0] = c; if (y0 + 1 < TH) px[(y0 + 1) * TW + x0] = c; }
            if (x0 == x1 && y0 == y1) break; int e2 = 2 * e; if (e2 >= dy) { e += dy; x0 += sx; } if (e2 <= dx) { e += dx; y0 += sy; }
        }
    }

    void Close()
    {
        GGMotionStop(); var a = onClose; Destroy(gameObject); if (tex) Destroy(tex); a?.Invoke();
    }
    void OnDestroy() { GGMotionStop(); }

    // ---- layout helpers: positions in the 390-wide reference, from the top (or from the bottom when y < 0 or fromBottom) ----
    static void Stretch(RectTransform r, float l, float t, float rt, float b) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-rt, -t); }
    static void Place(RectTransform r, float x, float y, float w, float h, bool fromBottom = false)
    {
        bool bottom = fromBottom || y < 0;
        r.anchorMin = r.anchorMax = new Vector2(0, bottom ? 0 : 1); r.pivot = new Vector2(0, bottom ? 0 : 1);
        r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(x, bottom ? -y - h : -y);
    }
    Text Txt(string n, Font f, float size, Color c, TextAnchor a, Material m)
    {
        var t = new GameObject(n, typeof(RectTransform)).AddComponent<Text>(); t.transform.SetParent(root, false);
        t.font = f; t.fontSize = Mathf.RoundToInt(size); t.color = c; t.alignment = a; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
        if (m) t.material = m; return t;
    }
    RectTransform Btn(string n, string label, Font f, Material m, float x, float y, float w, float h)
    {
        var im = new GameObject(n, typeof(RectTransform)).AddComponent<Image>(); im.transform.SetParent(root, false); im.color = new Color32(38, 62, 84, 255); im.raycastTarget = false; if (m) im.material = m;
        Place(im.rectTransform, x, y, w, h, true);
        var t = Txt(n + "T", f, 20, Color.white, TextAnchor.MiddleCenter, m); t.transform.SetParent(im.transform, false); Stretch(t.rectTransform, 0, 0, 0, 0); t.text = label;
        return im.rectTransform;
    }
    static bool Hit(RectTransform r, Vector2 p) => r && RectTransformUtility.RectangleContainsScreenPoint(r, p, null);
}
