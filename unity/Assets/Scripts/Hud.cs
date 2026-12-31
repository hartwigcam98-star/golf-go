using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/* The web game's on-screen HUD, rebuilt in uGUI to look the same: the default HUD style of index.html (the "top hud" and "bottom
   hud" CSS blocks, hud.js). Sizes are the web game's CSS pixels: the canvas is scaled so one unit is one CSS pixel on the phone
   (3 screen pixels on most iPhones), so the numbers below are the stylesheet's own. Rounded boxes, gradients, the meter's
   cursor and the icons are drawn once at start into small textures at the screen's resolution (anti-aliased edges), and
   rounded boxes are 9-sliced so they stretch without blurring their corners.
   Fonts: Lilita One (the .disp headings and buttons) and Barlow Semi Condensed (everything else), the same Google Fonts the web
   game loads; the build workflow fetches them into Resources/Fonts (the legacy font stands in if they are missing). */
public partial class Hud
{
    // ---- the stylesheet's colours ----
    public static readonly Color Ink = Hex("#0f2233"), Cream = Hex("#fff6dc"), Sun = Hex("#ffc93c"), Coral = Hex("#ff6a48"), Mint = Hex("#8ee6a8"), SkyC = Hex("#6cc8ff");
    static readonly Color Panel = new Color(12 / 255f, 30 / 255f, 46 / 255f, .88f), Panel2 = new Color(1, 1, 1, .08f);
    public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    static Color A(Color c, float a) { c.a *= a; return c; }

    public float K;                    // screen pixels per CSS pixel
    public float W, Hh;                // the canvas in CSS pixels
    public float TopH, BotH, STop;     // the web's topH (the top plate's bottom + 6) and botH (screen bottom to the panel's inner top + 8), in CSS px; the safe-area top
    public float BottomFrac;           // the share of the screen's height the bottom panel (club, shots, meter, buttons) covers
    RectTransform root, safe;
    Font fDisp, fBody, fBold;

    // what the game wires up
    public Action onSwing, onMeter, onMap, onMenu, onSpin, onPower;
    public Action<int> onClub;           // -1 longer, +1 shorter (the web's ‹ ›)
    public Action onBag;                 // the club's name: the whole bag (#clubName → openBag)
    public Action<string> onShotType;
    public int aimHold;                // -1 / 0 / +1 while an aim arrow is held
    public Action<int> onAimTap;

    // ---- textures ----
    Texture2D Tex(float wCss, float hCss, Func<float, float, Color> f)
    {
        int w = Mathf.Max(1, Mathf.CeilToInt(wCss * K)), h = Mathf.Max(1, Mathf.CeilToInt(hCss * K));
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
        var px = new Color[w * h];
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
                px[j * w + i] = f((i + .5f) / w * wCss, (1 - (j + .5f) / h) * hCss);   // CSS-style: x right, y DOWN from the top-left (rows run bottom-up)
        t.SetPixels(px); t.Apply(false, true); return t;
    }
    float Cov(float d) => Mathf.Clamp01(.5f - d * K);   // coverage of a pixel by a shape at signed distance d (CSS px)
    static Color Over(Color dst, Color src, float cov)
    {
        float a = src.a * cov; if (a <= 0) return dst; float oa = a + dst.a * (1 - a);
        if (oa <= 0) return Color.clear;
        return new Color((src.r * a + dst.r * dst.a * (1 - a)) / oa, (src.g * a + dst.g * dst.a * (1 - a)) / oa, (src.b * a + dst.b * dst.a * (1 - a)) / oa, oa);
    }
    // signed distance to a rounded box (centre cx,cy, half size hw,hh, corner r)
    static float SdBox(float x, float y, float cx, float cy, float hw, float hh, float r)
    {
        float qx = Mathf.Abs(x - cx) - hw + r, qy = Mathf.Abs(y - cy) - hh + r;
        return Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0)) + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
    }
    static float SdSeg(float x, float y, float ax, float ay, float bx, float by)
    {
        float px = x - ax, py = y - ay, dx = bx - ax, dy = by - ay; float h = Mathf.Clamp01((px * dx + py * dy) / Mathf.Max(1e-6f, dx * dx + dy * dy));
        float ex = px - dx * h, ey = py - dy * h; return Mathf.Sqrt(ex * ex + ey * ey);
    }
    static float SdPoly(float x, float y, Vector2[] v)
    {
        float d = float.MaxValue, s = 1;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
        {
            d = Mathf.Min(d, SdSeg(x, y, v[j].x, v[j].y, v[i].x, v[i].y));
            bool c1 = y >= v[i].y, c2 = y < v[j].y, c3 = (v[j].x - v[i].x) * (y - v[i].y) > (v[j].y - v[i].y) * (x - v[i].x);
            if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
        }
        return s * d;
    }
    static float SdPolyline(float x, float y, Vector2[] v) { float d = float.MaxValue; for (int i = 1; i < v.Length; i++) d = Mathf.Min(d, SdSeg(x, y, v[i - 1].x, v[i - 1].y, v[i].x, v[i].y)); return d; }
    // a CSS linear-gradient(90deg, ...) with hard stops allowed: (position 0..1, colour) pairs in order
    static Color Grad((float p, Color c)[] st, float t)
    {
        if (t <= st[0].p) return st[0].c;
        for (int i = 1; i < st.Length; i++) if (t <= st[i].p) { float u = st[i].p > st[i - 1].p ? (t - st[i - 1].p) / (st[i].p - st[i - 1].p) : 1; return Color.Lerp(st[i - 1].c, st[i].c, u); }
        return st[st.Length - 1].c;
    }
    // the normal distribution's CDF (Abramowitz & Stegun 7.1.26 for erf, error < 1.5e-7): a CSS box-shadow blur is a Gaussian
    static float Phi(float z)
    {
        float x = Mathf.Abs(z) / 1.41421356f, t = 1 / (1 + .3275911f * x);
        float e = 1 - (((((1.061405429f * t - 1.453152027f) * t) + 1.421413741f) * t - .284496736f) * t + .254829592f) * t * Mathf.Exp(-x * x);
        return .5f * (1 + (z < 0 ? -e : e));
    }

    readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
    // a white rounded box (optionally with a border) 9-sliced: tinted by the Image's colour, any size
    Sprite Round(float r, float bw, Color bc, Color fill)
    {
        string key = r + "/" + bw + "/" + bc + "/" + fill; if (sprites.TryGetValue(key, out var s)) return s;
        float sz = 2 * r + 2;
        var t = Tex(sz, sz, (x, y) =>
        {
            float d = SdBox(x, y, sz / 2, sz / 2, sz / 2, sz / 2, r);
            var c = Over(Color.clear, fill, Cov(d));
            if (bw > 0) { float cb = Cov(d) * (1 - Cov(d + bw)); if (cb > 0) c = Over(c, bc, cb); }
            return c;
        });
        float b = Mathf.Max(1, r) * K;
        s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        sprites[key] = s; return s;
    }

    // ---- building blocks ----
    static RectTransform RT(string n, Transform p)
    {
        var o = new GameObject(n, typeof(RectTransform)); o.transform.SetParent(p, false); var r = (RectTransform)o.transform;
        r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); return r;
    }
    // place in CSS terms: x,y of the top-left corner from the parent's top-left, y down
    static RectTransform At(RectTransform r, float x, float y, float w, float h) { r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); return r; }
    Image Box(Transform p, string n, float r, Color c, float bw = 0, Color bc = default)
    {
        var im = RT(n, p).gameObject.AddComponent<Image>(); // a bordered box is drawn in its own colours (a tint would darken the border too); a plain one is white, tinted
        im.sprite = bw > 0 ? Round(r, bw, bc, c) : Round(r, 0, default, Color.white); im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = K; im.color = bw > 0 ? Color.white : c; im.raycastTarget = false; im.material = UiMat; return im;
    }
    /* every HUD picture, box and text draws with GolfGo/UI (Shaders/GolfGoUI.shader): see-through pixels mix with what's under
       them the way the browser does, not in linear light (null: Unity's default UI material) */
    static Material uiMat; static bool uiMatTried;
    static Material UiMat { get { if (!uiMatTried) { uiMatTried = true; uiMat = Resources.Load<Material>("Mats/GGUI"); } return uiMat; } }
    RawImage Pic(Transform p, string n, Texture2D t)
    {
        var im = RT(n, p).gameObject.AddComponent<RawImage>(); im.texture = t; im.raycastTarget = false; im.material = UiMat; return im;
    }
    Text Txt(Transform p, string n, Font f, float size, Color c, TextAnchor a = TextAnchor.MiddleLeft)
    {
        var t = RT(n, p).gameObject.AddComponent<Text>(); t.font = f; t.fontSize = Mathf.RoundToInt(size); t.color = c; t.alignment = a; t.raycastTarget = false; t.material = UiMat;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = false; return t;
    }
    // a pressable area that reacts on touch-down (PressHandler), like the web game's pointerdown
    PressHandler Press(Graphic g, Action down, Action up = null)
    {
        g.raycastTarget = true; var ph = g.gameObject.AddComponent<PressHandler>(); ph.onPress = down; ph.onRelease = up; return ph;
    }
    // the web's box-shadow:0 Npx 0 colour: the same shape, offset down, behind
    Image Drop(Transform p, RectTransform of, float r, float dy, Color c)
    {
        var im = Box(p, of.name + "Drop", r, c); var rt = im.rectTransform; rt.anchorMin = of.anchorMin; rt.anchorMax = of.anchorMax; rt.pivot = of.pivot;
        rt.anchoredPosition = of.anchoredPosition + new Vector2(0, -dy); rt.sizeDelta = of.sizeDelta; rt.SetSiblingIndex(of.GetSiblingIndex()); return im;
    }

    // ---- the elements the game updates ----
    Text courseT, holeN, parT, strokeT, windV, clubId, clubInfo, lieT, pinT, spinT, swingT, hintT, toastA, toastB, fpsT;
    readonly Text[] mLab = new Text[5];
    RectTransform windArrow, clubPanel, clubNameRT, chipsRT, plateL, swingRT, swingDropRT, toastRT;
    Image lieDot, swingImg, swingDrop, powerBtn, clubPrevBg, clubNextBg;
    Text clubPrevT, clubNextT;
    RawImage powerOn, bolt;
    readonly Dictionary<string, (Image bg, Text t)> shotBtns = new Dictionary<string, (Image, Text)>();
    // meter
    RectTransform meter, fillBody, fillCap, cursor, sweet, lockM, tapM; RawImage fillImg; Image sweetImg;
    float meterW, fillMax;
    CanvasGroup toastCG; float toastT = -1;

    public static readonly string[] ShotTypes = { "full", "punch", "pitch", "chip", "flop", "spin", "splash", "pick", "blast" };
    static readonly string[] ShotNames = { "Full", "Punch", "Pitch", "Chip", "Flop", "Spin", "Splash", "Pick", "Blast" };
    RectTransform shotsRT; float shotsIW; bool bunkerRow = true;   // (the row is laid out on the first SetShot)

    public Hud(float impact)
    {
        fDisp = Resources.Load<Font>("Fonts/LilitaOne-Regular"); fBody = Resources.Load<Font>("Fonts/BarlowSemiCondensed-Medium"); fBold = Resources.Load<Font>("Fonts/BarlowSemiCondensed-Bold");
        var legacy = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (!fDisp) fDisp = legacy; if (!fBody) fBody = legacy; if (!fBold) fBold = fBody;

        // one canvas unit = one CSS pixel: iPhones are 2x or 3x (Screen.dpi ~326 or ~460); keep the page 320-500 CSS px wide
        K = Screen.dpi > 0 ? Mathf.Round(Screen.dpi / 150f) : 3; if (K < 1) K = 1;
        if (Screen.width / K < 320 || Screen.width / K > 500) K = Screen.width / 393f;
        var cv = new GameObject("HUD", typeof(RectTransform)).AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.pixelPerfect = false;
        var sc = cv.gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; sc.scaleFactor = K; sc.referencePixelsPerUnit = 100;
        cv.gameObject.AddComponent<GraphicRaycaster>();
        if (!UnityEngine.Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>())
        { var es = new GameObject("Events"); es.AddComponent<UnityEngine.EventSystems.EventSystem>(); es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>(); }
        root = (RectTransform)cv.transform;
        W = Screen.width / K; Hh = Screen.height / K;
        var sa = Screen.safeArea; float sTop = (Screen.height - sa.yMax) / K, sBot = sa.yMin / K;

        BuildAim();   // first: under everything else
        BuildTop(sTop);
        BuildFlagChip(sTop);
        BuildToast();
        BuildBottom(sBot, impact);
        BuildLook();
        BuildImp();
        BuildTopPills();
        BuildMini();
        fpsT = Txt(root, "Fps", fBold, 14, A(Mint, .95f)); At(fpsT.rectTransform, 14, sTop + 10 + 67 + 6, 400, 40); fpsT.horizontalOverflow = HorizontalWrapMode.Overflow;   // (two lines: the FPS, then what of the look is running)
    }

    // ---------- top hud: the hole plate (left), wind, menu, sound (right) ----------
    void BuildTop(float sTop)
    {
        float y = sTop + 10, x = 12;
        // right side first (the left plate gives way to it)
        float rx = W - 12;
        var snd = Box(root, "Sound", 12, Panel); rx -= 40; At(snd.rectTransform, rx, y, 40, 40); Drop(root, snd.rectTransform, 12, 3, new Color(0, 0, 0, .28f));
        var sndIco = Pic(snd.transform, "Ico", Icon("sound")); At(sndIco.rectTransform, 10, 10, 20, 20);
        AudioListener.volume = PlayerPrefs.GetInt("sound", 1); sndIco.texture = Icon(AudioListener.volume > 0 ? "sound" : "mute"); soundRefresh = () => sndIco.texture = Icon(AudioListener.volume > 0 ? "sound" : "mute");   // (the sound setting is remembered)
        Press(snd, () => { AudioListener.volume = AudioListener.volume > 0 ? 0 : 1; PlayerPrefs.SetInt("sound", AudioListener.volume > 0 ? 1 : 0); sndIco.texture = Icon(AudioListener.volume > 0 ? "sound" : "mute"); });
        var men = Box(root, "Menu", 12, Panel); rx -= 48; At(men.rectTransform, rx, y, 40, 40); Drop(root, men.rectTransform, 12, 3, new Color(0, 0, 0, .28f));
        At(Pic(men.transform, "Ico", Icon("menu")).rectTransform, 10, 10, 20, 20); Press(men, () => onMenu?.Invoke());
        // wind plate: padding 8 12, dial 40, gap 8, value
        var wp = Box(root, "Wind", 14, Panel); float ww = 12 + 40 + 8 + 30 + 12; rx -= 8 + ww; At(wp.rectTransform, rx, y, ww, 56); Drop(root, wp.rectTransform, 14, 3, new Color(0, 0, 0, .28f));
        var dial = Box(wp.transform, "Dial", 20, Panel2, 2, new Color(1, 1, 1, .15f)); At(dial.rectTransform, 12, 8, 40, 40);
        var ar = Pic(dial.transform, "Arrow", Icon("arrow")); windArrow = ar.rectTransform; windArrow.anchorMin = windArrow.anchorMax = windArrow.pivot = new Vector2(.5f, .5f); windArrow.anchoredPosition = Vector2.zero; windArrow.sizeDelta = new Vector2(26, 26);
        windV = Txt(wp.transform, "V", fDisp, 22, Cream); At(windV.rectTransform, 60, 9, 40, 24);
        var u = Txt(wp.transform, "U", fBold, 11, A(Cream, .75f)); At(u.rectTransform, 60, 33, 40, 14); u.text = "MPH";
        // the hole plate
        float lw = Mathf.Min(rx - 8 - x, 260);
        TopH = y + 67 + 6; STop = sTop;
        var pl = Box(root, "Plate", 14, Panel); plateL = At(pl.rectTransform, x, y, lw, 67); Drop(root, plateL, 14, 3, new Color(0, 0, 0, .28f));
        courseT = Txt(pl.transform, "Course", fBold, 11, A(Sun, .9f)); At(courseT.rectTransform, 12, 7, lw - 24, 15); courseW = lw - 24;   // (one line, ended in an ellipsis like the web's text-overflow)
        holeN = Txt(pl.transform, "N", fDisp, 34, Cream, TextAnchor.MiddleCenter); At(holeN.rectTransform, 12, 23, 26, 36);
        parT = Txt(pl.transform, "L1", fBold, 15, Cream); At(parT.rectTransform, 48, 23, lw - 60, 18);
        strokeT = Txt(pl.transform, "L2", fBody, 13, A(Cream, .8f)); At(strokeT.rectTransform, 48, 41, lw - 60, 16);
    }

    // ---------- toast: the big PERFECT! / BIRDIE pop at 30% down ----------
    void BuildToast()
    {
        toastRT = RT("Toast", root); At(toastRT, 0, Hh * .3f, W, 100); toastRT.pivot = new Vector2(.5f, .5f); toastRT.anchoredPosition = new Vector2(W / 2, -(Hh * .3f) - 50); toastCG = toastRT.gameObject.AddComponent<CanvasGroup>(); toastCG.alpha = 0; toastCG.blocksRaycasts = false;
        float fs = Mathf.Clamp(W * .11f, 38, 64);
        toastA = Txt(toastRT, "T1", fDisp, fs, Sun, TextAnchor.UpperCenter); At(toastA.rectTransform, 16, 0, W - 32, fs);
        var o = toastA.gameObject.AddComponent<Outline>(); o.effectColor = Ink; o.effectDistance = new Vector2(2, -2);
        var s = toastA.gameObject.AddComponent<Shadow>(); s.effectColor = Ink; s.effectDistance = new Vector2(0, -4);
        toastB = Txt(toastRT, "T2", fBold, 17, Cream, TextAnchor.UpperCenter); At(toastB.rectTransform, 16, fs + 6, W - 32, 22);
        var s2 = toastB.gameObject.AddComponent<Shadow>(); s2.effectColor = Ink; s2.effectDistance = new Vector2(0, -2);
    }
    // ---------- the choice sheet (the web game's #reliefM: an eyebrow, a heading, option buttons with a sub line, the best one marked) ----------
    RectTransform sheet;
    public bool ChoiceOpen => sheet != null || paper != null || home != null || load != null || setup != null;
    public bool SetupOpen => setup != null;
    public bool OverHome => sheet != null || paper != null || load != null || setup != null;
    public void HideChoice() { if (sheet) UnityEngine.Object.Destroy(sheet.gameObject); sheet = null; }
    // body: optional text above the buttons (the scorecard); opts: (label, sub line, marked best)
    public void ShowChoice(string eyebrow, string title, string body, IList<(string a, string b, bool best)> opts, Action<int> pick)
    {
        HideChoice();
        var dim = Box(root, "Sheet", 0, new Color(0, 0, 0, .45f)); sheet = At(dim.rectTransform, 0, 0, W, Hh); dim.raycastTarget = true;   // (swallows taps behind it)
        // (Dec 2026: the paper card's look, as the hole card, pause and settings: cream, ink type, light tiles; the suggested one dark)
        float pw = Mathf.Min(W - 32, 380), gap = 8, bodyH = string.IsNullOrEmpty(body) ? 0 : 18 * (body.Split('\n').Length) + 12, head = 20 + 16 + 6 + 30 + 12 + bodyH;
        float bh = Mathf.Clamp((Hh - STop - 40 - head - 12) / Mathf.Max(1, opts.Count) - gap, 44, 58);
        float ph = head + opts.Count * (bh + gap) + 12;
        var holder = RT("Holder", sheet); At(holder, (W - pw) / 2, Mathf.Max(STop + 8, (Hh - ph) / 2 - 20), pw, ph);
        var pnl = Box(holder, "Panel", 22, PaperC); At(pnl.rectTransform, 0, 0, pw, ph); pnl.raycastTarget = true; Drop(holder, pnl.rectTransform, 22, 8, new Color(0, 0, 0, .28f));
        var eb = Txt(pnl.transform, "Eb", fBold, 12, PCoral); At(eb.rectTransform, 18, 20, pw - 36, 16); eb.text = (eyebrow ?? "").ToUpperInvariant();
        var hd = Txt(pnl.transform, "H", fDisp, 26, PInk); At(hd.rectTransform, 18, 40, pw - 36, 30); hd.text = title; hd.resizeTextForBestFit = true; hd.resizeTextMinSize = 16; hd.resizeTextMaxSize = 26;
        float y = 82;
        if (bodyH > 0) { var bt = Txt(pnl.transform, "Body", fBody, 14, PInk, TextAnchor.UpperLeft); At(bt.rectTransform, 18, y, pw - 36, bodyH); bt.text = body; bt.supportRichText = true; y += bodyH; }
        for (int i = 0; i < opts.Count; i++)
        {
            int k = i; var o = opts[i]; bool hasB = !string.IsNullOrEmpty(o.b);
            var bb = Box(pnl.transform, "Opt" + i, 14, o.best ? PInk : new Color(1, 1, 1, .55f), o.best ? 0 : 2, A(PInk, .16f)); At(bb.rectTransform, 14, y, pw - 28, bh);
            var ta = Txt(bb.transform, "A", hasB ? fBold : fDisp, hasB ? 16 : 18, o.best ? Sun : PInk, hasB ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter); ta.text = o.a;
            if (hasB)
            {
                float ty = (bh - 38) / 2; At(ta.rectTransform, 14, ty, pw - 56, 20);
                var tb = Txt(bb.transform, "B", fBody, 12, o.best ? A(Cream, .8f) : PMuted); At(tb.rectTransform, 14, ty + 21, pw - 56, 17); tb.text = o.b; tb.resizeTextForBestFit = true; tb.resizeTextMinSize = 9; tb.resizeTextMaxSize = 12;
            }
            else At(ta.rectTransform, 14, 0, pw - 56, bh);
            var chev = Txt(bb.transform, "Chev", fBody, 22, o.best ? Sun : A(PInk, .45f), TextAnchor.MiddleCenter); chev.text = "›"; At(chev.rectTransform, pw - 28 - 30, 0, 24, bh);
            Press(bb, () => { HideChoice(); pick?.Invoke(k); });
            y += bh + gap;
        }
    }

    public void Toast(string a, string b, Color c) { toastA.text = a; toastA.color = c; toastB.text = (b ?? "").ToUpperInvariant(); toastT = 0; }

    // ---------- bottom hud ----------
    void BuildBottom(float sBot, float impact)
    {
        float iw = Mathf.Min(540, W - 24), ix = (W - iw) / 2;
        // rows from the bottom up (CSS: .inner grid, gap 9): hint 15, controls 56, labels 14 (margin-top -4), meter 34, shots 36, club row 48
        float bottom = Hh - sBot - 12;
        float yHint = bottom - 15, yCtl = yHint - 9 - 56, yLab = yCtl - 9 - 14, yMet = yLab + 4 - 9 - 34, yShots = yMet - 9 - 36, yClub = yShots - 9 - 48, top = yClub - 28;
        // the dark fade behind it: linear-gradient(to top, rgba(9,24,36,.94) 62%, transparent)
        var bgC = new Color(9 / 255f, 24 / 255f, 36 / 255f, .94f);
        var bg = Pic(root, "BottomFade", Tex(4, 64, (x, y) => { float t = y / 64f; return A(bgC, t >= .62f ? 1 : t / .62f); }));   // (the texture's rows run bottom up: solid at the foot, clear at the top, as the web's)
        At(bg.rectTransform, 0, top, W, Hh - top); BottomFrac = (Hh - top) / Hh; BotH = Hh - yClub + 8;
        var inner = At(RT("Inner", root), ix, 0, iw, Hh); ctlInner = inner; ctlRowY = yCtl; hintRowY = yHint;

        // club row: [‹ name ›] [lie / pin chips] [strike point]
        clubPanel = At(Box(inner, "Club", 14, Panel2).rectTransform, 0, yClub, 150, 48);
        clubPrevBg = Box(clubPanel, "Prev", 0, Color.clear); At(clubPrevBg.rectTransform, 0, 0, 28, 48);
        clubPrevT = Txt(clubPrevBg.transform, "T", fBody, 24, A(Cream, .9f), TextAnchor.MiddleCenter); At(clubPrevT.rectTransform, 0, 0, 28, 46); clubPrevT.text = "‹";
        Press(clubPrevBg, () => onClub?.Invoke(-1));
        var nm = Box(clubPanel, "Name", 0, Color.clear); clubNameRT = nm.rectTransform;
        Press(nm, () => onBag?.Invoke());
        clubId = Txt(nm.transform, "Id", fDisp, 24, Sun, TextAnchor.UpperCenter); clubInfo = Txt(nm.transform, "Info", fBody, 12, A(Cream, .85f), TextAnchor.UpperCenter);
        clubNextBg = Box(clubPanel, "Next", 0, Color.clear);
        clubNextT = Txt(clubNextBg.transform, "T", fBody, 24, A(Cream, .9f), TextAnchor.MiddleCenter); clubNextT.text = "›";
        Press(clubNextBg, () => onClub?.Invoke(1));
        var spin = Box(inner, "Spin", 14, Panel2); At(spin.rectTransform, iw - 70, yClub, 70, 48);
        At(Pic(spin.transform, "Ico", Icon("ballN")).rectTransform, 24, 6, 22, 22);
        spinDot = Pic(spin.transform, "Dot", Tex(8, 8, (x, y) => A(Color.white, Cov(Mathf.Sqrt((x - 4) * (x - 4) + (y - 4) * (y - 4)) - 3.5f)))); spinDot.color = Coral; spinDot.rectTransform.pivot = new Vector2(.5f, .5f); spinDot.rectTransform.sizeDelta = new Vector2(5.5f, 5.5f);
        spinDot.rectTransform.anchoredPosition = new Vector2(35, -17);
        spinT = Txt(spin.transform, "T", fBold, 10.5f, Cream, TextAnchor.MiddleCenter); At(spinT.rectTransform, 0, 30, 70, 13); spinT.text = "CENTRE";
        Press(spin, () => onSpin?.Invoke());
        chipsRT = At(RT("Chips", inner), 158, yClub, iw - 158 - 78, 48);
        lieDot = Box(chipsRT, "Dot", 3, Hex("#6db14a")); At(lieDot.rectTransform, 0, 8, 10, 10);
        lieT = Txt(chipsRT, "Lie", fBold, 14, Cream); At(lieT.rectTransform, 16, 4, 200, 18);
        pinT = Txt(chipsRT, "Pin", fBold, 14, Cream); At(pinT.rectTransform, 0, 26, 220, 18);

        // shot types: panel2, radius 12, padding 3; six 1fr cells and a .7fr power cell, gap 4
        var shots = Box(inner, "Shots", 12, Panel2); At(shots.rectTransform, 0, yShots, iw, 36); shotsRT = shots.rectTransform; shotsIW = iw;
        // (Dec 21: the gliding shot pill was taken out again: Cam wants the round HUD exactly as it was)
        float cw = (iw - 6 - 6 * 4) / 6.7f;
        for (int i = 0; i < ShotTypes.Length; i++)
        {
            string id = ShotTypes[i];
            var b = Box(shots.transform, id, 9, Color.clear); At(b.rectTransform, 3 + i * (cw + 4), 3, cw, 30);
            var t = Txt(b.transform, "T", fBold, 14, A(Cream, .85f), TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, cw, 30); t.text = ShotNames[i];
            Press(b, () => onShotType?.Invoke(id)); shotBtns[id] = (b, t);
        }
        powerBtn = Box(shots.transform, "Power", 9, Color.clear); At(powerBtn.rectTransform, 3 + 6 * (cw + 4), 3, cw * .7f, 30);
        float pbw = cw * .7f;   // .psbtn.on: linear-gradient(180deg, #ff9a3c, #ff5a2a), radius 9, white bolt
        powerOn = Pic(powerBtn.transform, "On", Tex(pbw, 30, (x, y) => A(Color.Lerp(Hex("#ff9a3c"), Hex("#ff5a2a"), y / 30f), Cov(SdBox(x, y, pbw / 2, 15, pbw / 2, 15, 9)))));
        At(powerOn.rectTransform, 0, 0, pbw, 30); powerOn.enabled = false;
        bolt = Pic(powerBtn.transform, "Bolt", Icon("bolt")); At(bolt.rectTransform, pbw / 2 - 8, 7, 16, 16);
        Press(powerBtn, () => onPower?.Invoke());

        BuildMeter(inner, yMet, iw, impact);
        string[] ln = { "Impact", "25", "50", "75", "Max" };
        for (int i = 0; i < 5; i++)
        {
            var t = Txt(inner, "L" + i, fBold, 11, A(Cream, .6f), i == 0 ? TextAnchor.MiddleLeft : i == 4 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter);
            float lw = iw - 8; At(t.rectTransform, i == 0 ? 4 : i == 4 ? iw - 4 - 80 : 4 + lw * i / 4f - 40, yLab, 80, 14); t.text = ln[i].ToUpperInvariant(); mLab[i] = t;
        }
        // controls: map, ‹ aim, SWING, aim ›
        var map = Box(inner, "Map", 16, Panel2); At(map.rectTransform, 0, yCtl, 52, 56); At(Pic(map.transform, "Ico", Icon("map")).rectTransform, 15, 17, 22, 22); Press(map, () => onMap?.Invoke());
        var al = Box(inner, "AimL", 16, Panel2); At(al.rectTransform, 60, yCtl, 52, 56); At(Pic(al.transform, "Ico", Icon("chevL")).rectTransform, 15, 17, 22, 22);
        Press(al, () => { aimHold = -1; onAimTap?.Invoke(-1); }, () => aimHold = 0);
        var arr = Box(inner, "AimR", 16, Panel2); At(arr.rectTransform, iw - 52, yCtl, 52, 56); At(Pic(arr.transform, "Ico", Icon("chevR")).rectTransform, 15, 17, 22, 22);
        Press(arr, () => { aimHold = 1; onAimTap?.Invoke(1); }, () => aimHold = 0);
        float sw = iw - 2 * (52 + 8) - 52 - 8;
        swingDrop = Box(inner, "SwingDrop", 18, Hex("#b8860f")); swingDropRT = At(swingDrop.rectTransform, 120, yCtl + 5, sw, 56);
        swingImg = Box(inner, "Swing", 18, Sun); swingRT = At(swingImg.rectTransform, 120, yCtl, sw, 56);
        ctlRow = new[] { map.gameObject, al.gameObject, arr.gameObject, swingDrop.gameObject, swingImg.gameObject };   // (the swing row: hidden while watching)
        swingT = Txt(swingImg.transform, "T", fDisp, 26, Ink, TextAnchor.MiddleCenter); At(swingT.rectTransform, 0, 0, sw, 56); swingT.text = "SWING";
        Press(swingImg, () => { onSwing?.Invoke(); swingRT.anchoredPosition = new Vector2(120, -(yCtl + 3)); }, () => swingRT.anchoredPosition = new Vector2(120, -yCtl));
        hintT = Txt(inner, "Hint", fBody, 12, A(Cream, .7f), TextAnchor.MiddleCenter); At(hintT.rectTransform, 0, yHint, iw, 15);
    }

    // ---------- the swing meter (.meter, .track, .fill, .tick, .sweet, .impact, .lock, .tapmark, .cursor) ----------
    void BuildMeter(RectTransform inner, float y, float w, float impact)
    {
        meterW = w;
        // .meter: 30 px high inside a 2 px border (34 overall), radius 15, #081723, border rgba(255,255,255,.14)
        var m = Box(inner, "Meter", 15, Hex("#081723"), 2, new Color(1, 1, 1, .14f)); meter = At(m.rectTransform, 0, y, w, 34);
        Press(m, () => onMeter?.Invoke());   // the web meter takes the taps too once the swing has started
        float pw = w - 4;                    // the padding box (inside the border): CSS's insets are measured from here
        var pad = At(RT("Pad", meter), 2, 2, pw, 30);
        // .track: inset 4, radius 11, the five-stop gradient at opacity .5
        var stops = new (float, Color)[] { (0, Hex("#2a4d63")), (.12f, Hex("#2a4d63")), (.12f, Hex("#274d3a")), (.45f, Hex("#3d8b4a")), (.8f, Hex("#e0b53a")), (1, Hex("#ff6a48")) };
        float tw = pw - 8;
        /* Dec 5 2026 (Cam: the app's meter looked thicker than the web's): the cursor's glow is the browser's box-shadow blur (a
           Gaussian, sigma = blur / 2), and the track is drawn already mixed over the meter's body, opaque, as the browser shows it.
           (Every other see-through layer is mixed the browser's way by the HUD's shader, GolfGo/UI.) */
        Color body = Hex("#081723");
        Color TrackAt(float u) => Color.Lerp(body, Grad(stops, u), .5f);
        var track = Pic(pad, "Track", Tex(tw, 22, (x, yy) => A(TrackAt(x / tw), Cov(SdBox(x, yy, tw / 2, 11, tw / 2, 11, 11)))));
        At(track.rectTransform, 4, 4, tw, 22);
        // .fill: from the impact line, gradient #7fe0a8 → #ffc93c 70% → #ff6a48 stretched over its own length, rounded right end (11)
        float fx = pw * impact; fillMax = pw * (1 - impact);
        var fstops = new (float, Color)[] { (0, Hex("#7fe0a8")), (.7f, Hex("#ffc93c")), (1, Hex("#ff6a48")) };
        fillImg = Pic(pad, "Fill", Tex(256, 22, (x, yy) => { var c = Grad(fstops, x / 256f); return yy < 2 ? Color.Lerp(c, Color.white, .35f) : c; }));   // inset 0 2px 0 rgba(255,255,255,.35)
        fillBody = At(fillImg.rectTransform, fx, 4, 0, 22);
        var cap = Pic(pad, "FillCap", Tex(11, 22, (x, yy) => { var c = Hex("#ff6a48"); if (yy < 2) c = Color.Lerp(c, Color.white, .35f); return A(c, Cov(SdBox(x, yy, 0, 11, 11, 11, 11))); }));
        fillCap = At(cap.rectTransform, fx, 4, 11, 22);
        // .tick: 2 px, rgba(255,255,255,.28), top/bottom 6, at 34 / 56 / 78 % and 6 px from the end
        foreach (float tx in new[] { pw * .34f, pw * .56f, pw * .78f, pw - 6 })
        {
            var t = Box(pad, "Tick", 0, new Color(1, 1, 1, .28f)); At(t.rectTransform, tx, 6, 2, 18);
        }
        // .sweet: rgba(255,201,60,.45) over the perfect window, with a 2 px centre line rgba(255,236,160,.9)
        sweetImg = Box(pad, "Sweet", 0, new Color(1, 201 / 255f, 60 / 255f, .45f)); sweet = At(sweetImg.rectTransform, fx, 0, 0, 30);
        var sl = Box(sweet, "Line", 0, new Color(1, 236 / 255f, 160 / 255f, .9f)); sl.rectTransform.anchorMin = new Vector2(.5f, 0); sl.rectTransform.anchorMax = new Vector2(.5f, 1);
        sl.rectTransform.pivot = new Vector2(.5f, .5f); sl.rectTransform.sizeDelta = new Vector2(2, -6); sl.rectTransform.anchoredPosition = Vector2.zero;
        // .impact: the white line, 3 px, top/bottom -4, radius 2, a 2 px rgba(15,34,51,.6) ring
        var imp = Pic(pad, "Impact", Tex(7, 42, (x, yy) => { float d = SdBox(x, yy, 3.5f, 21, 1.5f, 19, 2); return Over(Over(Color.clear, A(Ink, .6f), Cov(d - 2)), Color.white, Cov(d)); }));
        At(imp.rectTransform, fx - 3.5f, -6, 7, 42);
        // .lock: the power you set, a 6 px sun triangle pointing down from above the bar
        lockM = At(Pic(pad, "Lock", Tex(12, 6, (x, yy) => A(Sun, Cov(SdPoly(x, yy, new[] { new Vector2(0, 0), new Vector2(12, 0), new Vector2(6, 6) }))))).rectTransform, 0, -6, 12, 6);
        // .tapmark: where the last strike tap landed (mint when it was in the window)
        var tm = Pic(pad, "Tap", Tex(10, 7, (x, yy) => A(Color.white, Cov(SdPoly(x, yy, new[] { new Vector2(0, 0), new Vector2(10, 0), new Vector2(5, 5) })))));
        tapM = At(tm.rectTransform, 0, -8, 10, 7); tapRaw = tm;
        // .cursor: 6 px white bar, top/bottom -7 (44 high), radius 3, a 2 px ink ring and a 12 px white glow
        // (the glow: box-shadow 0 0 12px rgba(255,255,255,.7) is the 6 x 44 bar blurred with sigma 6, so it reaches ~18 px out)
        var cur = Pic(pad, "Cursor", Tex(42, 80, (x, yy) =>
        {
            float d = SdBox(x, yy, 21, 40, 3, 22, 3), dx = x - 21, dy = yy - 40;
            float g = .7f * (Phi((dx + 3) / 6f) - Phi((dx - 3) / 6f)) * (Phi((dy + 22) / 6f) - Phi((dy - 22) / 6f));
            var c = A(Color.white, g);
            c = Over(c, Ink, Cov(d - 2)); return Over(c, Color.white, Cov(d));
        }));
        cursor = At(cur.rectTransform, 0, -25, 42, 80);
        // .pflag: the pin on the meter (short game and putts): a red pennant on a white pole above the bar, the pole down through it,
        // the distance beside it (amber when it's beyond the meter's reach)
        flagRT = RT("Flag", pad); At(flagRT, 0, -26, 2, 54);
        Texture2D Pennant(Color fill) => Tex(20, 24, (x, yy) =>
        {
            var c = Over(Color.clear, Color.white, Cov(SdSeg(x, yy, 2, 1, 2, 23) - 1.1f));
            float d = SdPoly(x, yy, new[] { new Vector2(3.2f, 1.5f), new Vector2(18.2f, 6.7f), new Vector2(3.2f, 11.9f) });
            return Over(Over(c, Ink, Cov(d - .5f)), fill, Cov(d + .5f));
        });
        flagTex = Pennant(Hex("#ff4d4d")); flagTexOver = Pennant(Hex("#ffb03a"));
        flagPic = Pic(flagRT, "Pennant", flagTex); At(flagPic.rectTransform, 0, 0, 20, 24);
        var pole = Box(flagRT, "Pole", 0, Color.white); At(pole.rectTransform, 1, 22, 2, 30);
        var ring = Box(pole.transform, "Ring", 0, A(Ink, .6f)); ring.transform.SetAsFirstSibling(); At(ring.rectTransform, -1, -1, 4, 32);
        flagT = Txt(flagRT, "Txt", fBold, 11, Color.white); At(flagT.rectTransform, 21, 0, 120, 14);
        flagRT.gameObject.SetActive(false);
    }
    RectTransform flagRT; RawImage flagPic; Texture2D flagTex, flagTexOver; Text flagT;
    // pos: where on the meter (0..1) the planned power sits, < 0 hides it; over: the pin is beyond the meter's reach
    public void SetFlag(float pos, string txt, bool over)
    {
        flagRT.gameObject.SetActive(pos >= 0); if (pos < 0) return;
        float pw = meterW - 4; flagRT.anchoredPosition = new Vector2(pos * pw - 2, 26);
        flagPic.texture = over ? flagTexOver : flagTex; Set(flagT, txt);
        bool flip = pos > .8f; flagT.alignment = flip ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        At(flagT.rectTransform, flip ? -124 : 21, 0, 120, 14);
    }
    RawImage tapRaw;

    // ---------- updates ----------
    static void Set(Text t, string s) { if (t.text != s) t.text = s; }
    float courseW;
    // text-overflow: ellipsis: the longest start of the text that fits, then …
    readonly Dictionary<Text, string> fitFor = new Dictionary<Text, string>();
    void Fit(Text t, string v, float w)
    {
        if (fitFor.TryGetValue(t, out var was) && was == v) return; fitFor[t] = v;
        t.text = v; if (t.preferredWidth <= w) return;
        for (int n = v.Length - 1; n > 0; n--) { t.text = v.Substring(0, n).TrimEnd() + "\u2026"; if (t.preferredWidth <= w) return; }
    }
    public void SetTop(string course, int hole, string l1, string l2) { Fit(courseT, course.ToUpperInvariant(), courseW); Set(holeN, hole.ToString()); Set(parT, l1); Set(strokeT, l2); }
    public void SetWind(int mph, float deg) { Set(windV, mph.ToString()); windArrow.localEulerAngles = new Vector3(0, 0, -deg); }
    public void SetClub(string id, string info, bool prevOK, bool nextOK)
    {
        Set(clubId, id); Set(clubInfo, info);
        float nw = Mathf.Max(84, Mathf.Max(clubId.preferredWidth, clubInfo.preferredWidth) + 12);
        At(clubNameRT, 28, 0, nw, 48); At(clubId.rectTransform, 0, 4, nw, 26); At(clubInfo.rectTransform, 0, 28, nw, 16);
        At(clubNextBg.rectTransform, 28 + nw, 0, 28, 48); At(clubNextT.rectTransform, 0, 0, 28, 46);
        float cw = 28 + nw + 28; clubPanel.sizeDelta = new Vector2(cw, 48);
        At(chipsRT, cw + 8, chipsRT.anchoredPosition.y * -1, chipsRT.sizeDelta.x, 48);
        clubPrevT.color = A(Cream, prevOK ? .9f : .25f); clubNextT.color = A(Cream, nextOK ? .9f : .25f);
    }
    public void SetLie(string name, Color c, string pin) { Set(lieT, name); lieDot.color = c; Set(pinT, pin); }
    // .shots: six 1fr cells and a .7fr power cell; .shots.bunker (in the sand by the green): Full, Splash, Pick, Blast and power
    void ShotRow(bool bunker)
    {
        if (bunker == bunkerRow) return; bunkerRow = bunker; shotSelX = -1;
        string[] row = bunker ? new[] { "full", "splash", "pick", "blast" } : new[] { "full", "punch", "pitch", "chip", "flop", "spin" };
        float n = row.Length, cw = (shotsIW - 6 - n * 4) / (n + .7f);
        foreach (var kv in shotBtns) kv.Value.bg.gameObject.SetActive(Array.IndexOf(row, kv.Key) >= 0);
        for (int i = 0; i < row.Length; i++) { var b = shotBtns[row[i]]; At(b.bg.rectTransform, 3 + i * (cw + 4), 3, cw, 30); At(b.t.rectTransform, 0, 0, cw, 30); }
        float pbw = cw * .7f; At(powerBtn.rectTransform, 3 + n * (cw + 4), 3, pbw, 30); At(powerOn.rectTransform, 0, 0, pbw, 30); At(bolt.rectTransform, pbw / 2 - 8, 7, 16, 16);
    }
    // enabled: which shot types this club and lie allow (hud.js greys the rest out)
    public void SetShot(string stype, bool putter, bool aiming, bool pshot, Func<string, bool> enabled = null, bool bunker = false)
    {
        ShotRow(bunker); shotSelTarget = null;
        foreach (var kv in shotBtns)
        {
            bool on = !putter && kv.Key == stype, en = aiming && !putter && (enabled == null || enabled(kv.Key));
            kv.Value.bg.color = on ? Sun : Color.clear; kv.Value.t.color = on ? Ink : A(Cream, en ? .85f : .22f);
        }
        powerOn.enabled = pshot; bolt.texture = Icon(pshot ? "boltW" : "bolt");
    }
    public void SetSwing(string label, int style, bool enabled)   // style 0 sun, 1 power (orange), 2 impact (white)
    {
        Set(swingT, label);
        swingImg.color = A(style == 1 ? Hex("#ff8a4a") : style == 2 ? Color.white : Sun, enabled ? 1 : .45f);
        swingDrop.color = A(style == 1 ? Hex("#b44f1e") : style == 2 ? Hex("#9aa7b0") : Hex("#b8860f"), enabled ? 1 : .45f);
        swingT.color = A(Ink, enabled ? 1 : .45f);
    }
    public void SetHint(string s) => Set(hintT, s);
    public void SetFps(string s) => Set(fpsT, s);
    public void SetLabels(string a, string b, string c, string d) { Set(mLab[1], a.ToUpperInvariant()); Set(mLab[2], b.ToUpperInvariant()); Set(mLab[3], c.ToUpperInvariant()); Set(mLab[4], d.ToUpperInvariant()); }
    // pos: the cursor (0..1 of the meter), fillTo: where the fill ends, lockAt: the power mark (or <0), win: the perfect window
    // (meter units either side of the impact line), tap: the last strike's mark (or <0) and whether it was good
    public void SetMeter(float impact, float pos, float fillTo, float lockAt, float win, float tap, bool tapGood)
    {
        float pw = meterW - 4;
        cursor.anchoredPosition = new Vector2(pos * pw - 21, 25);
        float w = Mathf.Max(0, (fillTo - impact) * pw); w = Mathf.Min(w, fillMax);
        bool small = w < 11;
        fillCap.gameObject.SetActive(w > .5f && !small);
        if (small) { fillBody.sizeDelta = new Vector2(w, 22); fillImg.uvRect = new Rect(0, 0, 1, 1); }
        else
        {
            fillBody.sizeDelta = new Vector2(w - 11, 22); fillImg.uvRect = new Rect(0, 0, (w - 11) / w, 1);
            fillCap.anchoredPosition = new Vector2(impact * pw + w - 11, -4);
        }
        fillBody.gameObject.SetActive(w > .5f);
        lockM.gameObject.SetActive(lockAt >= 0); if (lockAt >= 0) lockM.anchoredPosition = new Vector2(lockAt * pw - 6, 6);
        sweet.anchoredPosition = new Vector2((impact - win) * pw, 0); sweet.sizeDelta = new Vector2(win * 2 * pw, 30);
        tapM.gameObject.SetActive(tap >= 0); if (tap >= 0) { tapM.anchoredPosition = new Vector2(tap * pw - 5, 8); tapRaw.color = tapGood ? Mint : Color.white; }
    }
    public void Tick(float dt)
    {
        JuiceTick(dt); ShotSelTick(dt); LookTick(); PaperTick(dt); StatsTick(dt);
        if (toastT < 0) return;
        // @keyframes pop: 0 → scale .4 transparent; 12% → 1.08 opaque; 20% → 1; 78% hold; 100% → .96, 10 px up, transparent (1.6 s)
        toastT += dt; float u = toastT / 1.6f; float s, a, dy = 0;
        if (u < .12f) { float k = u / .12f; s = Mathf.Lerp(.4f, 1.08f, k); a = k; }
        else if (u < .2f) { s = Mathf.Lerp(1.08f, 1, (u - .12f) / .08f); a = 1; }
        else if (u < .78f) { s = 1; a = 1; }
        else if (u < 1) { float k = (u - .78f) / .22f; s = Mathf.Lerp(1, .96f, k); a = 1 - k; dy = 10 * k; }
        else { s = 1; a = 0; toastT = -1; }
        toastCG.alpha = a; toastRT.localScale = new Vector3(s, s, 1); toastRT.anchoredPosition = new Vector2(W / 2, -(Hh * .3f) - 50 + dy);
    }


    // ---------- the paper cards (index.html .modal > .card: the hole intro #introM and the scorecard #cardM) ----------
    // .card: paper #fff6dc, ink #12283b, 22 px corners, a hard 8 px drop shadow, rising in (@keyframes rise: 24 px up, .96 → 1, .35 s);
    // .eyebrow coral 12 px capitals; h1 44 px Lilita; .meta ink pills; p 16 px; .howto a #f3e6c2 box with coral labels; the scorecard
    // tables (#sc, #sc2) with the score marks; buttons: .primary (ink, sun text, 54 tall), .ghost (ink outline, 46), .textbtn (underlined)
    public class Paper
    {
        public string eyebrow, title, tip, note, fine, legend;
        public string[] meta, howto;
        public int[] pars, scores;            // the scorecard, 18 holes (0 = not played)
        public int[] yards; public int cur = -1;
        public bool[] watch;                  // the holes with a replay (their number underlined, tappable: onHole)
        public Action<int> onHole;   // the pause scorecard (pauseCardTable): a Yds row; the hole being played marked
        public int totalPar;
        public string[] buttons;              // "!Label" primary, "~Label" ghost, "_Label" text button
        public int medal;                     // (HudLook) the hole intro: the hole's number in a medallion over the card's top edge
        public (string v, string l, bool dark)[] stats;   // (HudLook) stat tiles in place of the meta pills
    }
    RectTransform paper, paperCard; float paperT = -1; CanvasGroup paperCG;
    public static readonly Color PaperC = Hex("#fff6dc"), PInk = Hex("#12283b"), PCoral = Hex("#c0542f"), PMuted = Hex("#6d7f8c"), HowBg = Hex("#f3e6c2");
    public void HidePaper() { if (paper) UnityEngine.Object.Destroy(paper.gameObject); paper = null; paperT = -1; }
    float TextH(Text t, float w)
    {
        // (as Text.preferredHeight: the extents in canvas units, the generator works at pixelsPerUnit, its answer divided back)
        var st = t.GetGenerationSettings(new Vector2(w, 0));
        return t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, st) / t.pixelsPerUnit;
    }
    Text Para(Transform p, string text, Font f, float size, Color c, float x, ref float y, float w, float after, bool rich = false)
    {
        var t = Txt(p, "P", f, size, c, TextAnchor.UpperLeft); t.horizontalOverflow = HorizontalWrapMode.Wrap; t.supportRichText = rich; t.lineSpacing = 1.12f; t.text = text;
        float h = TextH(t, w); At(t.rectTransform, x, y, w, h + 2); y += h + after; return t;
    }
    public void ShowPaper(Paper c, Action<int> pick)
    {
        HideChoice(); HidePaper(); pbtnOn = false;
        var dim = Box(root, "Modal", 0, new Color(6 / 255f, 18 / 255f, 28 / 255f, .42f)); paper = At(dim.rectTransform, 0, 0, W, Hh); dim.raycastTarget = true;
        float cw = Mathf.Min(W - 32, 420), px = 20, iw = cw - px * 2;
        paperCard = RT("Holder", paper); var card = Box(paperCard, "Card", 22, PaperC); var ct = card.transform;
        paperCG = paper.gameObject.AddComponent<CanvasGroup>();
        float y = 22; bool md = c.medal > 0;
        if (md) { Medal(ct, cw / 2, 0, 78, c.medal); y = 50; }   // (Dec 21 tweak: smaller medallion, shorter card)
        if (!string.IsNullOrEmpty(c.eyebrow)) { var eb = Txt(ct, "Eb", fBold, 12, PCoral, md ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft); eb.text = c.eyebrow.ToUpperInvariant(); At(eb.rectTransform, px, y, iw, 16); FitText(eb, iw); y += 16 + 4; }
        if (!string.IsNullOrEmpty(c.title)) { var h1 = Txt(ct, "H1", fDisp, md ? 30 : 44, PInk, md ? TextAnchor.UpperCenter : TextAnchor.UpperLeft); h1.text = c.title; h1.horizontalOverflow = HorizontalWrapMode.Wrap; float hh = Mathf.Max(md ? 34 : 44, TextH(h1, iw)); At(h1.rectTransform, px, y, iw, hh); y += hh + 6; }
        if (c.stats != null && c.stats.Length > 0)
        {   // (HudLook) stat tiles: white with a lip, the dark one for your score
            y += 6; int n = c.stats.Length; float gap = 8, tw = (iw - gap * (n - 1)) / n;
            for (int i = 0; i < n; i++)
            {
                var q = c.stats[i]; float tx = px + i * (tw + gap);
                // (Dec 21 tweak: secondary tiles get a light edge and no lip, so the buttons stand out; 12 pt labels)
                var tb = Box(ct, "Stat", 14, q.dark ? PInk : Color.white, 1.5f, A(PInk, .25f)); tb.sprite = Round(14, 1.5f, q.dark ? PInk : A(PInk, .25f), q.dark ? PInk : Color.white); At(tb.rectTransform, tx, y, tw, 50);
                var v = Txt(tb.transform, "V", fDisp, 24, q.dark ? Mint : PInk, TextAnchor.MiddleCenter); At(v.rectTransform, 0, 3, tw, 28); v.text = q.v; FitText(v, tw - 8);
                var l = Txt(tb.transform, "L", fBold, 12, q.dark ? Cream : PMuted, TextAnchor.MiddleCenter); At(l.rectTransform, 0, 30, tw, 15); l.text = q.l.ToUpperInvariant(); FitText(l, tw - 6);
            }
            y += 50 + 12;
        }
        if (c.meta != null && c.meta.Length > 0)
        {   // .meta span: ink pills, paper text 14 bold, 3 x 10 padding, 8 apart
            float mx = px;
            foreach (var m in c.meta)
            {
                var t = Txt(ct, "M", fBold, 14, PaperC, TextAnchor.MiddleCenter); t.text = m; float tw = t.preferredWidth + 20;
                if (mx + tw > px + iw) { mx = px; y += 26 + 6; }
                var pill = Box(ct, "Pill", 12, PInk); At(pill.rectTransform, mx, y, tw, 24); t.transform.SetParent(pill.transform, false); At(t.rectTransform, 0, 0, tw, 24); mx += tw + 8;
            }
            y += 24 + 10;
        }
        if (!string.IsNullOrEmpty(c.tip) && md)
        {   // (HudLook) the hole's tip in a sand box with a flag
            float y0 = y; var tbx = Box(ct, "Tip", 16, HowBg, 2, A(PInk, .15f)); tbx.sprite = Round(16, 2, A(PInk, .15f), HowBg);
            var fl = Pic(ct, "Flag", FlagMark()); At(fl.rectTransform, px + 10, y + 10, 26, 26);
            float ty = y + 10; Para(ct, c.tip, fBody, 15, PInk, px + 44, ref ty, iw - 56, 0);
            At(tbx.rectTransform, px, y0, iw, ty - y0 + 10); tbx.rectTransform.SetSiblingIndex(fl.rectTransform.GetSiblingIndex()); y = ty + 10 + 12;
        }
        else if (!string.IsNullOrEmpty(c.tip)) { y += 8; Para(ct, c.tip, fBody, 16, PInk, px, ref y, iw, 14); }
        if (c.pars != null) y = ScoreTables(ct, c, px, y, iw);
        if (!string.IsNullOrEmpty(c.legend)) Para(ct, c.legend, fBody, 12, PMuted, px, ref y, iw, 14);
        if (!string.IsNullOrEmpty(c.note)) { y += 8; Para(ct, c.note, fBody, 16, PInk, px, ref y, iw, 14); }
        if (!string.IsNullOrEmpty(c.fine)) { y -= 6; Para(ct, c.fine, fBody, 12, PMuted, px, ref y, iw, 14); }
        if (c.howto != null && c.howto.Length > 0)
        {   // .howto: the numbered steps in a sand-coloured box (12 14 12 32 padding, 6 apart, 15 px)
            float y0 = y, by = y + 12; var hb = Box(ct, "HowTo", 14, HowBg);
            for (int i = 0; i < c.howto.Length; i++)
            {
                var num = Txt(ct, "N", fBody, 15, PInk, TextAnchor.UpperRight); num.text = (i + 1) + "."; At(num.rectTransform, px + 2, by, 24, 20);
                Para(ct, c.howto[i], fBody, 15, PInk, px + 32, ref by, iw - 32 - 14, 6, true);
            }
            by += 12 - 6; At(hb.rectTransform, px, y0, iw, by - y0); y = by + 16;
        }
        if (c.buttons != null)
            for (int i = 0; i < c.buttons.Length; i++)
            {
                int k = i; string lb = c.buttons[i]; char kind = lb[0]; string label = lb.Substring(1);
                if (kind == '!')
                {   // .primary: 54 tall, 16 corners, ink, sun-coloured 24 px Lilita, a 4 px hard shadow
                    var b = Box(ct, "Primary", 16, PInk); At(b.rectTransform, px, y, iw, 54); Drop(ct, b.rectTransform, 16, 4, Hex("#050e16"));
                    var t = Txt(b.transform, "T", fDisp, 24, Sun, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, iw, 54); t.text = label;
                    Press(b, () => { HidePaper(); pick?.Invoke(k); }); y += 54 + 10;
                }
                else if (kind == '%')
                {   // (HudCraft 6) a ghost button that becomes its own progress bar: the game ends it with PaperBtnDone
                    var b = Box(ct, "Ghost", 14, Color.clear, 2, PInk); At(b.rectTransform, px, y, iw, 46);
                    var fill = Box(b.transform, "Fill", 14, A(PInk, .16f)); At(fill.rectTransform, 0, 0, 0, 46);
                    var t = Txt(b.transform, "T", fDisp, 19, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, iw, 46); t.text = label;
                    var brt = b.rectTransform; var frt = fill.rectTransform; string busyL = label.StartsWith("Post") ? "Posting…" : "Working…";
                    pbtnRetry = () => { pbtnOn = false; };
                    Press(b, () => { if (PaperBtnBusy) return; ProgressStart(brt, frt, t, iw, busyL, true); pick?.Invoke(k); }); y += 46 + 10;
                }
                else if (kind == '#')
                {   // (HudCraft 2) hold to confirm: the coral fill runs across while it's held
                    float yy = y; HoldButton(ct, px, yy, iw, 46, label, fDisp, 19, PCoral, A(PCoral, .22f), 14, .9f, () => { HidePaper(); pick?.Invoke(k); }, () => Toast("HOLD TO CONFIRM", "Keep holding until it fills", Coral));
                    y += 46 + 10;
                }
                else if (kind == '~')
                {   // .ghost: 46 tall, 14 corners, a 2 px ink outline, 19 px Lilita
                    var b = Box(ct, "Ghost", 14, Color.clear, 2, PInk); At(b.rectTransform, px, y, iw, 46);
                    var t = Txt(b.transform, "T", fDisp, 19, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, iw, 46); t.text = label;
                    Press(b, () => { HidePaper(); pick?.Invoke(k); }); y += 46 + 10;
                }
                else
                {   // .textbtn: 15 px bold, underlined, centred
                    var b = Box(ct, "TextBtn", 0, Color.clear); At(b.rectTransform, (cw - 160) / 2, y, 160, 34);
                    var t = Txt(b.transform, "T", fBold, 15, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, 160, 34); t.text = label;
                    float tw = t.preferredWidth; var ul = Box(b.transform, "U", 0, PInk); At(ul.rectTransform, (160 - tw) / 2, 25, tw, 1.5f);
                    Press(b, () => { HidePaper(); pick?.Invoke(k); }); y += 34;
                }
            }
        float ch = y + 20, cy = Mathf.Max(16 + STop + (md ? 42 : 0), md ? Hh - ch - 28 - Mathf.Max(0, Screen.safeArea.y / K) : (Hh - ch) / 2);   // (Dec 21 tweak: the hole intro sits at the foot of the screen, so the hole shows above it)
        At(paperCard, (W - cw) / 2, cy, cw, ch); At(card.rectTransform, 0, 0, cw, ch); Drop(paperCard, card.rectTransform, 22, 8, new Color(0, 0, 0, .28f));
        paperY = paperCard.anchoredPosition.y; paperT = 0; PaperTick(0);
    }
    void PaperTick(float dt)
    {
        if (paperT < 0 || paper == null) return;
        if (paperT == 0 && dt == 0)
        {   // (HudCraft 7: a card opened by a tap grows out of where the finger was; one rebuilt in place just appears)
            paperX = paperCard.anchoredPosition.x;
            if (Time.unscaledTime < riseSkipUntil) { paperT = -1; paperFrom = null; paperCG.alpha = 1; paperCard.localScale = Vector3.one; paperCard.anchoredPosition = new Vector2(paperX, paperY); return; }
            PaperOrigin();
        }
        paperT += dt;
        if (paperFrom.HasValue)
        {
            float u2 = Mathf.Clamp01(paperT / .34f), s = Mathf.LerpUnclamped(.2f, 1, EBack(u2, 1.2f)); var P = paperFrom.Value;
            paperCG.alpha = Mathf.Clamp01(u2 * 3); paperCard.localScale = new Vector3(s, s, 1);
            paperCard.anchoredPosition = new Vector2(P.x + (paperX - P.x) * s, P.y + (paperY - P.y) * s);
            if (u2 >= 1) { paperT = -1; paperFrom = null; paperCard.localScale = Vector3.one; paperCard.anchoredPosition = new Vector2(paperX, paperY); }
            return;
        }
        float u = Mathf.Clamp01(paperT / .35f), e = 1 - Mathf.Pow(1 - u, 3) * (1 - 1.6f * u * (1 - u));   // (cubic-bezier(.2,.9,.3,1.2): a little overshoot)
        paperCG.alpha = Mathf.Clamp01(u * 2.2f); paperCard.localScale = Vector3.one * Mathf.LerpUnclamped(.96f, 1, e);
        paperCard.anchoredPosition = new Vector2(paperCard.anchoredPosition.x, paperY - 24 * (1 - e)); if (u >= 1) paperT = -1;
    }
    float paperY, paperX;
    // #sc and #sc2: Hole / Par / You for each nine, an Out and an In total, the round's total on the second
    float ScoreTables(Transform ct, Paper c, float px, float y, float iw)
    {
        int nh = 0; for (int k = 0; k < 18; k++) if (c.pars[k] > 0 || c.scores[k] > 0) nh = k + 1;   // (holes on this course: 9 at The Ranch, 17 at The Sandbox)
        bool nine = nh > 0 && nh <= 9, yd = c.yards != null && c.yards.Length >= (nine ? nh : 17); int Yd(int k) => k < c.yards.Length ? c.yards[k] : 0; int nr = yd ? 4 : 3, rp = yd ? 2 : 1, ry = rp + 1;   // rows: Hole, (Yds), Par, You
        for (int half = 0; half < (nine ? 1 : 2); half++)
        {
            int from = half * 9; bool withTot = half == 1; int cols = 1 + 9 + 1 + (withTot ? 1 : 0); float lw = 38, cwid = (iw - lw) / (cols - 1), rh = 30, th = rh * nr;
            y += 10; var wrap = Box(ct, "Sc" + half, 12, PaperC, 2, PInk); At(wrap.rectTransform, px, y, iw, th); var wt = wrap.transform;
            var head = Box(wt, "Head", 10, PInk); At(head.rectTransform, 2, 2, iw - 4, rh - 2);
            int ptot = 0, tot = 0, all = 0, ytot = 0, yall = 0; for (int k = 0; k < 18; k++) { all += c.scores[k]; if (yd) yall += Yd(k); }
            for (int col = 0; col < cols; col++)
            {
                float x = col == 0 ? 0 : lw + (col - 1) * cwid, w = col == 0 ? lw : cwid; bool totCol = col >= 10;
                if (col > 0) { var ln = Box(wt, "V", 0, A(PInk, .18f)); At(ln.rectTransform, x, rh, 1, th - rh - 2); }
                if (totCol) { var sh = Box(wt, "TotBg", 0, A(PInk, .07f)); At(sh.rectTransform, x + 1, rh, w - 1, th - rh - 2); }
                string h, pr, me, ys = ""; int i = from + col - 1;
                if (col >= 1 && col <= 9 && i == c.cur) { var cb = Box(wt, "Cur", 0, A(Sun, .38f)); At(cb.rectTransform, x + 1, rh, w - 1, th - rh - 2); }   // (td.cur)
                if (col == 0) { h = "Hole"; pr = "Par"; me = "You"; ys = "Yds"; }
                else if (col <= 9) { h = c.pars[i] > 0 || c.scores[i] > 0 ? (i + 1).ToString() : ""; ptot += c.pars[i]; pr = c.pars[i] > 0 ? c.pars[i].ToString() : ""; tot += c.scores[i]; me = c.scores[i] > 0 ? c.scores[i].ToString() : ""; if (yd) { ytot += Yd(i); ys = Yd(i) > 0 ? Yd(i).ToString() : ""; } }
                else if (col == 10) { h = nine ? "Tot" : half == 0 ? "Out" : "In"; pr = ptot.ToString(); me = tot > 0 ? tot.ToString() : ""; ys = ytot.ToString(); }
                else { h = "Tot"; pr = c.totalPar.ToString(); me = all > 0 ? all.ToString() : ""; ys = yall.ToString(); }
                var t0 = Txt(wt, "H", fBold, 13, PaperC, TextAnchor.MiddleCenter); At(t0.rectTransform, x, 0, w, rh); t0.text = h;
                if (col >= 1 && col <= 9 && c.watch != null && i < c.watch.Length && c.watch[i])
                {   // a hole you can watch: its number in gold, underlined; tap to watch from there
                    t0.color = Sun; var u = Box(wt, "U", 0, Sun); At(u.rectTransform, x + w * .25f, rh - 6, w * .5f, 1.5f);
                    var hb = Box(wt, "HB", 0, Color.clear); At(hb.rectTransform, x, 0, w, rh); int hk = i; var cb2 = c.onHole; Press(hb, () => cb2?.Invoke(hk));
                }
                if (yd) { var ty = Txt(wt, "Yd", col == 0 || totCol ? fBold : fBody, 11, PMuted, TextAnchor.MiddleCenter); At(ty.rectTransform, x, rh, w, rh); ty.text = ys; }
                var t1 = Txt(wt, "P", col == 0 || totCol ? fBold : fBody, 13, PInk, TextAnchor.MiddleCenter); At(t1.rectTransform, x, rh * rp, w, rh); t1.text = pr;
                var t2 = Txt(wt, "Y", col == 0 || totCol ? fBold : fBody, 13, PInk, TextAnchor.MiddleCenter); At(t2.rectTransform, x, rh * ry, w, rh); t2.text = me;
                if (col >= 1 && col <= 9 && c.scores[i] > 0)
                {   // the marks: ○ birdie, ◎ eagle or better (coral); □ bogey, ⧈ double or worse (ink)
                    int d = c.scores[i] - c.pars[i]; float cx = x + w / 2, cy = rh * ry + rh / 2, s = Mathf.Min(22, w - 2);
                    void Mark(float size, bool round, Color mc) { var m = Box(wt, "Mk", round ? size / 2 : 2.5f, Color.clear, 1.8f, mc); At(m.rectTransform, cx - size / 2, cy - size / 2, size, size); }   // (a square needs a little radius: at 0 the sliced sprite stretched its border over the number)
                    if (d <= -1) { Mark(s, true, PCoral); if (d <= -2) Mark(s + 7, true, PCoral); }
                    else if (d >= 1) { Mark(s, false, PInk); if (d >= 2) Mark(s + 7, false, PInk); }
                }
            }
            for (int r = 2; r < nr; r++) { var rl = Box(wt, "R", 0, A(PInk, .18f)); At(rl.rectTransform, 2, rh * r, iw - 4, 1); }
            y += th + 4;
        }
        return y + 6;
    }

    // ---------- the shot stats pill (.shotstats: "Carry 231 · Total 254 · Peak 96 ft", top centre, 3.6 s) ----------
    RectTransform statsRT; Text statsT;
    public void ShotStats(int carry, int total, int peakFt)
    {
        if (statsRT == null)
        {
            var bg = Box(root, "ShotStats", 14, new Color(12 / 255f, 30 / 255f, 46 / 255f, .88f)); statsRT = bg.rectTransform;
            statsT = Txt(bg.transform, "T", fBold, 14, Cream, TextAnchor.MiddleCenter); statsT.supportRichText = true;
        }
        string Y(string v) => "<color=#ffc93c>" + v + "</color>";
        statsT.text = "Carry " + Y(carry.ToString()) + " · Total " + Y(total.ToString()) + " · Peak " + Y(peakFt + " ft");
        float tw = statsT.preferredWidth + 28;
        At(statsRT, (W - tw) / 2, STop + 128, tw, 30); At(statsT.rectTransform, 0, 0, tw, 30); statsRT.gameObject.SetActive(true); statsT2 = 0;
    }
    float statsT2 = -1;
    void StatsTick(float dt) { if (statsT2 < 0 || statsRT == null) return; statsT2 += dt; if (statsT2 > 3.6f) { statsRT.gameObject.SetActive(false); statsT2 = -1; } }
    public void HideStats() { if (statsRT) statsRT.gameObject.SetActive(false); statsT2 = -1; }
    // the shot feedback card (HoleTest ShotCard.cs): three lines under the top plate, until the next swing; a tap puts it away
    RectTransform cardFbRT; Text[] cardFbT;
    public void ShotCard(string a, string b, string c)
    {
        if (cardFbRT == null)
        {
            var bg = Box(root, "ShotCard", 14, new Color(12 / 255f, 30 / 255f, 46 / 255f, .9f)); bg.raycastTarget = true; cardFbRT = bg.rectTransform; Press(bg, HideShotCard);
            cardFbT = new Text[3];
            for (int i = 0; i < 3; i++) { var t = Txt(bg.transform, "T" + i, i == 0 ? fBold : fBody, i == 2 ? 13 : 14, i == 2 ? A(Cream, .9f) : Cream, TextAnchor.MiddleCenter); t.supportRichText = true; t.resizeTextForBestFit = true; t.resizeTextMinSize = 9; t.resizeTextMaxSize = i == 2 ? 13 : 14; cardFbT[i] = t; }
        }
        HideStats();
        float w = Mathf.Min(W - 20, 520), y = 8; int n = c != null ? 3 : 2;
        string[] L = { a, b, c };
        for (int i = 0; i < 3; i++) { cardFbT[i].gameObject.SetActive(i < n); if (i < n) { cardFbT[i].text = L[i]; At(cardFbT[i].rectTransform, 10, y, w - 20, 19); y += 21; } }
        At(cardFbRT, (W - w) / 2, STop + 124, w, y + 6); cardFbRT.gameObject.SetActive(true);
    }
    public void HideShotCard() { if (cardFbRT) cardFbRT.gameObject.SetActive(false); }

    // ---------- icons (the web game's inline SVGs, drawn the same) ----------
    readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
    // ---------- the aim overlay (post-chain.js): white dots along the predicted flight, the pulsing gold landing ring, its yardage ----------
    RectTransform aimLayer; readonly List<RawImage> dots = new List<RawImage>(); int dotN; EllipseRing ringInk, ringGold; Text ringT; Texture2D dotTex;
    void BuildAim()
    {
        aimLayer = RT("AimLayer", root); At(aimLayer, 0, 0, W, Hh);
        dotTex = Tex(8, 8, (x, y) => A(Color.white, Cov(Mathf.Sqrt((x - 4) * (x - 4) + (y - 4) * (y - 4)) - 3.5f)));
        EllipseRing Ring(string n, Color c) { var r = RT(n, aimLayer).gameObject.AddComponent<EllipseRing>(); r.color = c; r.raycastTarget = false; r.rectTransform.pivot = new Vector2(.5f, .5f); r.rectTransform.sizeDelta = Vector2.zero; r.enabled = false; return r; }
        ringInk = Ring("RingInk", Ink); ringGold = Ring("RingGold", Sun);
        ringT = Txt(aimLayer, "RingT", fBold, 13, Cream); ringT.rectTransform.pivot = new Vector2(0, .5f); ringT.rectTransform.sizeDelta = new Vector2(80, 18);
        var o = ringT.gameObject.AddComponent<Outline>(); o.effectColor = Ink; o.effectDistance = new Vector2(1.5f, -1.5f); ringT.enabled = false;
    }
    // screen pixels (Unity's: y up) to the canvas (CSS px from the top left)
    Vector2 Css(Vector2 px) => new Vector2(px.x / K, -(Screen.height - px.y) / K);
    public void AimBegin() { dotN = 0; }
    public void AimDot(Vector2 px, float rCss, Color c)
    {
        if (dotN == dots.Count) { var d = Pic(aimLayer, "Dot", dotTex); d.rectTransform.pivot = new Vector2(.5f, .5f); dots.Add(d); }
        var im = dots[dotN++]; im.enabled = true; im.color = c; im.rectTransform.anchoredPosition = Css(px); im.rectTransform.sizeDelta = new Vector2(rCss * 2, rCss * 2);
    }
    // the ring: centre in screen px, radii in CSS px (already pulsed); label "" for none
    public void AimRing(Vector2 px, float rx, float ry, string label)
    {
        var c = Css(px);
        ringInk.enabled = ringGold.enabled = true;
        ringInk.rectTransform.anchoredPosition = ringGold.rectTransform.anchoredPosition = c;
        ringInk.Set(rx + 1, ry + 1, 3.5f); ringGold.Set(rx, ry, 2.5f);
        ringT.enabled = label != ""; Set(ringT, label); ringT.rectTransform.anchoredPosition = c + new Vector2(rx + 6, 0);
    }
    public void AimEnd(bool ring)
    {
        for (int i = dotN; i < dots.Count; i++) dots[i].enabled = false;
        if (!ring) { ringInk.enabled = ringGold.enabled = false; ringT.enabled = false; }
    }
    public void AimHide() { AimBegin(); AimEnd(false); SetLipLabel(null, null); }
    // the landing rings (post-chain.js G.fx): drawn each frame from the game's list, a pool of outlines under the aim
    readonly List<EllipseRing> fxRings = new List<EllipseRing>(); int fxN;
    public void FxBegin() { fxN = 0; }
    public void FxRing(Vector2 px, float rx, float ry, Color c)
    {
        if (fxN == fxRings.Count)
        {
            var r = RT("FxRing", aimLayer).gameObject.AddComponent<EllipseRing>(); r.raycastTarget = false; r.rectTransform.pivot = new Vector2(.5f, .5f);
            r.rectTransform.sizeDelta = Vector2.zero; r.rectTransform.SetSiblingIndex(0); fxRings.Add(r);
        }
        var e = fxRings[fxN++]; e.enabled = true; e.color = c; e.rectTransform.anchoredPosition = Css(px); e.Set(rx, ry, 2);
    }
    public void FxEnd() { for (int i = fxN; i < fxRings.Count; i++) fxRings[i].enabled = false; }

    // ---------- the look button (.lookbtn): a round button above the bottom panel's right side; gold while looking ----------
    public Action onLook; Image lookBtn, lookDrop; RawImage lookIco;
    void BuildLook()
    {   // .lookbtn: right 12, bottom botH + 4; .cambtn the same on the left, with the view's number in a sun badge
        float y = Hh - BotH - 4 - 46;
        lookBtn = Box(root, "Look", 23, Panel); At(lookBtn.rectTransform, W - 12 - 46, y, 46, 46); lookDrop = Drop(root, lookBtn.rectTransform, 23, 3, new Color(0, 0, 0, .28f));
        lookIco = Pic(lookBtn.transform, "Ico", Icon("eye")); At(lookIco.rectTransform, 11, 11, 24, 24);
        Press(lookBtn, () => onLook?.Invoke());
        camBtn = Box(root, "Cam", 23, Panel); At(camBtn.rectTransform, 12, y, 46, 46); camDrop = Drop(root, camBtn.rectTransform, 23, 3, new Color(0, 0, 0, .28f));
        At(Pic(camBtn.transform, "Ico", Icon("camera")).rectTransform, 11, 11, 24, 24);
        var bd = Box(camBtn.transform, "Badge", 9, Sun); At(bd.rectTransform, 46 - 18 + 3, -3, 18, 18);
        camNum = Txt(bd.transform, "N", fBold, 11, Ink, TextAnchor.MiddleCenter); At(camNum.rectTransform, 0, 0, 18, 18);
        Press(camBtn, () => onCam?.Invoke());
        // .lookbar: centred, 84 below the safe top: ⛳ Green · 🗺 Read (near the green) · ◎ Landing · Done (sun)
        string[] ln = { "Green", "Read", "Landing", "Done" };
        for (int i = 0; i < 4; i++)
        {
            int k = i; var b = Box(root, "LB" + i, 15.5f, i == 3 ? Sun : new Color(12 / 255f, 30 / 255f, 46 / 255f, .9f));
            var t = Txt(b.transform, "T", fBold, 14, i == 3 ? Ink : Cream, TextAnchor.MiddleLeft); t.text = ln[i];
            float ic = i == 3 ? 0 : 20, tw = Mathf.Ceil(t.preferredWidth), w = tw + 26 + ic; At(b.rectTransform, 0, STop + 84, w, 31); At(t.rectTransform, 13 + ic, 0, tw + 4, 31);
            if (i < 3) At(Pic(b.transform, "Ico", Icon(i == 0 ? "flagHole" : i == 1 ? "map" : "target")).rectTransform, 13, 7.5f, 16, 16);
            var dr = Drop(root, b.rectTransform, 15.5f, 3, new Color(0, 0, 0, .25f));
            Press(b, () => onLookBar?.Invoke(k)); lookBar[i] = (b, t, dr, w);
        }
        // .lookret: a 34 ring with a dot on the look target, its pill 40 below (lie · distance · rise · to the pin)
        lookRet = RT("LookRet", aimLayer); lookRet.pivot = new Vector2(.5f, .5f); lookRet.sizeDelta = new Vector2(34, 34);
        retRing = Pic(lookRet, "Ring", Tex(34, 34, (x, y) =>
        {
            float r = Mathf.Sqrt((x - 17) * (x - 17) + (y - 17) * (y - 17)); var ink = new Color(15 / 255f, 34 / 255f, 51 / 255f, .7f);
            var c = Over(Color.clear, ink, Cov(Mathf.Abs(r - 15.75f) - 2.75f)); c = Over(c, Cream, Cov(Mathf.Abs(r - 15.75f) - 1.25f));
            c = Over(c, ink, Cov(r - 4)); return Over(c, Cream, Cov(r - 2.5f));
        })); At(retRing.rectTransform, 0, 0, 34, 34);
        retPill = Box(lookRet, "Pill", 11, new Color(12 / 255f, 30 / 255f, 46 / 255f, .88f)); retPill.rectTransform.pivot = new Vector2(.5f, 1);
        retT = Txt(retPill.transform, "T", fBold, 13, Cream, TextAnchor.MiddleCenter); retT.rectTransform.anchorMin = Vector2.zero; retT.rectTransform.anchorMax = Vector2.one; retT.rectTransform.pivot = new Vector2(.5f, .5f); retT.rectTransform.offsetMin = retT.rectTransform.offsetMax = Vector2.zero;
        lookRet.gameObject.SetActive(false);
    }
    // ---------- .replaybtn (▶ Replay, red) and .ffbtn (⏩ Speed up: sun outline; on: sun) at the top centre, 84 below the safe top ----------
    public Action onReplay, onFF; Image replayB, replayD, ffB, ffD; Text ffT; RawImage ffIco; float ffW;
    void BuildTopPills()
    {
        replayB = Box(root, "Replay", 17, new Color(180 / 255f, 34 / 255f, 58 / 255f, .92f));
        var rt = Txt(replayB.transform, "T", fDisp, 16, Color.white, TextAnchor.MiddleLeft); rt.text = "Replay"; float rw = Mathf.Ceil(rt.preferredWidth) + 32 + 18;
        At(replayB.rectTransform, (W - rw) / 2, STop + 84, rw, 34); At(rt.rectTransform, 16 + 18, 0, rw, 34); At(Pic(replayB.transform, "Ico", Icon("play")).rectTransform, 15, 10, 14, 14);
        replayD = Drop(root, replayB.rectTransform, 17, 3, new Color(0, 0, 0, .25f)); Press(replayB, () => onReplay?.Invoke());
        ffB = Box(root, "FF", 17, new Color(15 / 255f, 34 / 255f, 51 / 255f, .9f), 2, Sun);
        ffT = Txt(ffB.transform, "T", fDisp, 16, Sun, TextAnchor.MiddleLeft); ffIco = Pic(ffB.transform, "Ico", Icon("ff")); ffIco.color = Sun;
        ffD = Drop(root, ffB.rectTransform, 17, 3, new Color(0, 0, 0, .25f)); Press(ffB, () => onFF?.Invoke());
        SetReplayBtn(false); SetFF(false, 1);
        // .flycam (TV view / Trail view): left 12, just above the controls, a dark pill
        flyB = Box(root, "FlyCam", 19, new Color(15 / 255f, 34 / 255f, 51 / 255f, .9f)); flyT = Txt(flyB.transform, "T", fDisp, 15, Cream, TextAnchor.MiddleCenter);
        flyD = Drop(root, flyB.rectTransform, 19, 3, new Color(0, 0, 0, .28f)); Press(flyB, () => onFlyCam?.Invoke()); flyB.gameObject.SetActive(false); flyD.gameObject.SetActive(false);
    }
    public Action onFlyCam; Image flyB, flyD; Text flyT; int flyShown = -1;
    // .rpbar Save (saved-shots.js hlSave): right 12, on the same row; "Saved" once kept
    public Action onHlSave; Image hlB, hlD; Text hlT; int hlShown = -1;
    public void SetHlSave(bool shown, bool saved)
    {
        if (hlB == null)
        {
            hlB = Box(root, "HlSave", 19, new Color(15 / 255f, 34 / 255f, 51 / 255f, .9f)); hlT = Txt(hlB.transform, "T", fDisp, 15, Cream, TextAnchor.MiddleCenter);
            hlD = Drop(root, hlB.rectTransform, 19, 3, new Color(0, 0, 0, .28f)); Press(hlB, () => onHlSave?.Invoke()); hlB.gameObject.SetActive(false); hlD.gameObject.SetActive(false);
        }
        if (hlB.gameObject.activeSelf != shown) { hlB.gameObject.SetActive(shown); hlD.gameObject.SetActive(shown); hlShown = -1; }
        if (!shown || hlShown == (saved ? 1 : 0)) return; hlShown = saved ? 1 : 0;
        hlT.text = saved ? "Saved" : "Save shot"; hlB.color = saved ? Sun : new Color(15 / 255f, 34 / 255f, 51 / 255f, .9f); hlT.color = saved ? Ink : Cream;
        float w = Mathf.Ceil(hlT.preferredWidth) + 28;
        At(hlB.rectTransform, W - 12 - w, Hh - BotH - 4 - 38, w, 38); At(hlT.rectTransform, 0, 0, w, 38); At(hlD.rectTransform, W - 12 - w, Hh - BotH - 4 - 38 + 3, w, 38);
    }
    string flyLbl;
    public void SetFlyCam(bool shown, bool tv, string label = null)
    {
        if (flyB.gameObject.activeSelf != shown) { flyB.gameObject.SetActive(shown); flyD.gameObject.SetActive(shown); flyShown = -1; }
        if (!shown || (flyShown == (tv ? 1 : 0) && flyLbl == label)) return; flyShown = tv ? 1 : 0; flyLbl = label;
        flyT.text = label ?? (tv ? "Trail view" : "TV view"); float w = Mathf.Ceil(flyT.preferredWidth) + 28;
        At(flyB.rectTransform, 12, Hh - BotH - 4 - 38, w, 38); At(flyT.rectTransform, 0, 0, w, 38); At(flyD.rectTransform, 12, Hh - BotH - 4 - 38 + 3, w, 38);
    }
    public void SetReplayBtn(bool shown) { if (replayB.gameObject.activeSelf != shown) { replayB.gameObject.SetActive(shown); replayD.gameObject.SetActive(shown); } }
    int ffShown = -1;
    // the spectating bar (#specBar): who and which hole, Next hole, Exit; over the swing controls
    RectTransform specBar, ctlInner; Text specT1, specT2; float ctlRowY, hintRowY; GameObject[] ctlRow;
    /* Dec 3 2026 (Cam: the replays of others' rounds like your own, with the meter and the rest of the HUD): the club panel, shot
       types, meter and its labels stay up (shown, not pressable), and the bar takes only the swing row: Next hole and Exit, with
       who and which hole on the hint line under them */
    public void ShowSpecBar(Action next, Action end)
    {
        HideSpecBar();
        if (ctlInner) { var cg = ctlInner.GetComponent<CanvasGroup>() ?? ctlInner.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false; cg.interactable = false; }
        if (ctlRow != null) foreach (var g in ctlRow) if (g) g.SetActive(false);
        float top = ctlRowY - 6;
        var bg = Box(root, "SpecBar", 0, new Color(9 / 255f, 24 / 255f, 36 / 255f, 1)); bg.raycastTarget = true; specBar = At(bg.rectTransform, 0, top, W, Hh - top + 400);   // (solid, over the swing row and past the bottom edge)
        { var cv = bg.gameObject.AddComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 50; bg.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>(); }   // (its own layer: the controls are redrawn later in the root and showed through)
        float bw = Mathf.Min(W - 24, 540), x0 = (W - bw) / 2, y = 6;
        float hw = (bw - 10) / 2;
        specT1 = Txt(specBar, "T1", fBold, 12, Sun, TextAnchor.MiddleCenter); At(specT1.rectTransform, x0, hintRowY - top - 2, bw, 18); specT2 = null;
        var nb = Box(specBar, "Next", 16, Sun); At(nb.rectTransform, x0, y, hw, 54); var nt = Txt(nb.transform, "T", fDisp, 22, Ink, TextAnchor.MiddleCenter); At(nt.rectTransform, 0, 0, hw, 54); nt.text = "Next hole ›"; Press(nb, () => next?.Invoke());
        var eb = Box(specBar, "Exit", 16, new Color(9 / 255f, 24 / 255f, 36 / 255f, 1), 2, A(Cream, .7f)); At(eb.rectTransform, x0 + hw + 10, y, hw, 54); var et = Txt(eb.transform, "T", fDisp, 22, Cream, TextAnchor.MiddleCenter); At(et.rectTransform, 0, 0, hw, 54); et.text = "Exit"; Press(eb, () => end?.Invoke());
    }
    public void SetSpecLine(string a, string b) { if (specT1) specT1.text = ((a ?? "") + (string.IsNullOrEmpty(b) ? "" : " \u00b7 " + b)).ToUpperInvariant(); }
    public void HideSpecBar() { if (ctlRow != null) foreach (var g in ctlRow) if (g) g.SetActive(true); if (ctlInner) { ctlInner.gameObject.SetActive(true); var cg = ctlInner.GetComponent<CanvasGroup>(); if (cg) { cg.blocksRaycasts = true; cg.interactable = true; } } if (specBar) UnityEngine.Object.Destroy(specBar.gameObject); specBar = null; }
    public bool SpecOn => specBar != null;
    // #dropBar: picking the drop spot (save-file.js dropStart): the help line, yards and lie, Other options / Drop here; the controls go
    RectTransform dropBar; Text dropInfoT;
    public void ShowDropBar(string help, Action other, Action go)
    {
        HideDropBar(); if (ctlInner) ctlInner.gameObject.SetActive(false);
        var sa = Screen.safeArea; float sBot = sa.yMin / K, bw = Mathf.Min(W - 24, 520), bh = 12 + 18 + 4 + 24 + 10 + 48 + 10;
        var bg = Box(root, "DropBar", 18, new Color(12 / 255f, 30 / 255f, 46 / 255f, .94f)); bg.raycastTarget = true; dropBar = At(bg.rectTransform, (W - bw) / 2, Hh - sBot - 14 - bh, bw, bh);
        float y = 12;
        var ht = Txt(dropBar, "Help", fBody, 14, A(Cream, .85f), TextAnchor.MiddleCenter); At(ht.rectTransform, 14, y, bw - 28, 18); ht.text = help; ht.resizeTextForBestFit = true; ht.resizeTextMinSize = 10; ht.resizeTextMaxSize = 14; y += 22;
        dropInfoT = Txt(dropBar, "Info", fBold, 19, Cream, TextAnchor.MiddleCenter); At(dropInfoT.rectTransform, 14, y, bw - 28, 24); y += 34;
        float hw = (bw - 28 - 10) / 2;
        var ob = Box(dropBar, "Other", 14, new Color(1, 1, 1, .12f)); At(ob.rectTransform, 14, y, hw, 48); var ot = Txt(ob.transform, "T", fDisp, 16, Cream, TextAnchor.MiddleCenter); At(ot.rectTransform, 0, 0, hw, 48); ot.text = "Other options"; Press(ob, () => other?.Invoke());
        var gb = Box(dropBar, "Go", 14, Sun); At(gb.rectTransform, 14 + hw + 10, y, hw, 48); var gt = Txt(gb.transform, "T", fDisp, 20, Ink, TextAnchor.MiddleCenter); At(gt.rectTransform, 0, 0, hw, 48); gt.text = "Drop here"; Press(gb, () => go?.Invoke());
    }
    public void SetDropInfo(string s) { if (dropInfoT) dropInfoT.text = s; }
    public void HideDropBar() { if (dropBar) { UnityEngine.Object.Destroy(dropBar.gameObject); if (ctlInner && specBar == null) ctlInner.gameObject.SetActive(true); } dropBar = null; dropInfoT = null; }
    public void SetFF(bool shown, int ff)
    {
        if (ffB.gameObject.activeSelf != shown) { ffB.gameObject.SetActive(shown); ffD.gameObject.SetActive(shown); }
        if (!shown || ffShown == ff) return; ffShown = ff;
        bool on = ff > 1; ffT.text = on ? ff + "\u00d7 speed" : "Speed up"; ffT.color = on ? Ink : Sun; ffIco.color = on ? Ink : Sun;
        float w = Mathf.Ceil(ffT.preferredWidth) + 32 + 22;
        // (a bordered box draws in its own colours: the 'on' look swaps to a plain sun pill)
        ffB.sprite = on ? Round(17, 0, default, Color.white) : Round(17, 2, Sun, new Color(15 / 255f, 34 / 255f, 51 / 255f, .9f)); ffB.color = on ? Sun : Color.white;
        At(ffB.rectTransform, (W - w) / 2, STop + 84, w, 34); ffD.rectTransform.anchoredPosition = ffB.rectTransform.anchoredPosition + new Vector2(0, -3); ffD.rectTransform.sizeDelta = ffB.rectTransform.sizeDelta;
        At(ffIco.rectTransform, 15, 9, 18, 16); At(ffT.rectTransform, 16 + 22, 0, w, 34);
    }

    // drawPinLabel: the pin's yardage in a pill above the flag
    Image pinPill; Text pinPillT;
    public void SetPinLabel(bool shown, Vector2 px, string txt)
    {
        if (pinPill == null)
        {
            pinPill = Box(aimLayer, "PinLbl", 10, new Color(12 / 255f, 30 / 255f, 46 / 255f, .85f)); pinPill.rectTransform.pivot = new Vector2(.5f, 0);
            pinPillT = Txt(pinPill.transform, "T", fBold, 13, Cream, TextAnchor.MiddleCenter); var r = pinPillT.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(.5f, .5f); r.offsetMin = r.offsetMax = Vector2.zero;
        }
        if (pinPill.gameObject.activeSelf != shown) pinPill.gameObject.SetActive(shown); if (!shown) return;
        Set(pinPillT, txt); pinPill.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(pinPillT.preferredWidth) + 14, 20); pinPill.rectTransform.anchoredPosition = Css(px) + new Vector2(0, 6);   // (its bottom 6 above the flag's top)
    }
    public Action onCam; public Action<int> onLookBar; Image camBtn, camDrop; Text camNum, retT; RectTransform lookRet; RawImage retRing; Image retPill;
    readonly (Image b, Text t, Image d, float w)[] lookBar = new (Image, Text, Image, float)[4];
    public void SetLook(bool shown, bool on)
    {
        if (lookBtn.gameObject.activeSelf != shown) { lookBtn.gameObject.SetActive(shown); lookDrop.gameObject.SetActive(shown); }
        var c = on ? Sun : Panel; if (lookBtn.color != c) { lookBtn.color = c; lookIco.texture = Icon(on ? "eyeInk" : "eye"); }
    }
    public void SetCam(bool shown, int view)
    {
        if (camBtn.gameObject.activeSelf != shown) { camBtn.gameObject.SetActive(shown); camDrop.gameObject.SetActive(shown); }
        Set(camNum, (view + 1).ToString());
    }
    // the look bar: shown while looking; Read only near the green; Read and Landing light up (.on: green, mint rim) when that view is on
    public void SetLookBar(bool shown, bool readShown, bool readOn, bool landOn)
    {
        float tot = 0; int n = 0;
        for (int i = 0; i < 4; i++) { bool v = shown && (i != 1 || readShown); if (v) { tot += lookBar[i].w; n++; } }
        float x = (W - tot - 6 * Mathf.Max(0, n - 1)) / 2;
        for (int i = 0; i < 4; i++)
        {
            var L = lookBar[i]; bool v = shown && (i != 1 || readShown);
            if (L.b.gameObject.activeSelf != v) { L.b.gameObject.SetActive(v); L.d.gameObject.SetActive(v); }
            if (!v) continue;
            L.b.rectTransform.anchoredPosition = new Vector2(x, -(STop + 84)); L.d.rectTransform.anchoredPosition = new Vector2(x, -(STop + 84) - 3); x += L.w + 6;
            if (i == 1 || i == 2) { bool on = i == 1 ? readOn : landOn; L.b.color = on ? Hex("#2f6b3a") : new Color(12 / 255f, 30 / 255f, 46 / 255f, .9f); }
        }
    }
    // the reticle: at a screen point (px, Unity's y up); mk = following the landing ring (the ring hidden, the pill below the ring's ry)
    public void SetLookRet(bool shown, Vector2 px, bool mk, float ry, string txt)
    {
        if (lookRet.gameObject.activeSelf != shown) lookRet.gameObject.SetActive(shown);
        if (!shown) return;
        lookRet.anchoredPosition = Css(px); retRing.enabled = !mk;
        Set(retT, txt); float w = Mathf.Ceil(retT.preferredWidth) + 20;
        // (lookRet's box is 34 centred on the point: its top is 17 above; the pill's top is 40 below that top, or 17 + ry + 12 when marking)
        retPill.rectTransform.anchorMin = retPill.rectTransform.anchorMax = new Vector2(.5f, 1);
        retPill.rectTransform.anchoredPosition = new Vector2(0, -(mk ? 17 + ry + 12 : 40)); retPill.rectTransform.sizeDelta = new Vector2(w, 22);
    }

    // ---------- the strike point popup (#impPop): drag the dot on the ball (top/back spin, draw/fade), pick the shot height ----------
    public Action<Vector2> onImp; public Action<int> onTraj; public Action onImpReset;
    RectTransform impPop, impDotRT; Text impDesc; readonly (Image b, Text t)[] trajB = new (Image, Text)[3]; RawImage spinDot;
    static readonly Color PaperInk = Hex("#12283b");
    public bool ImpOpen => impPop.gameObject.activeSelf;
    public void ShowImp(bool on) { if (impPop.gameObject.activeSelf != on) impPop.gameObject.SetActive(on); }
    void BuildImp()
    {
        // .imppop: paper, radius 18, padding 12 14, 210 wide, centred 10 above the bottom panel; head, a 150 ball, the height row, Reset / Done
        float w = 210, h = 12 + 44 + 8 + 150 + 8 + 32 + 8 + 32 + 12, top = Hh * (1 - BottomFrac) - 10 - h;
        var bg = Box(root, "ImpPop", 18, Cream); impPop = At(bg.rectTransform, (W - w) / 2, top, w, h); bg.raycastTarget = true;
        var hd = Txt(impPop, "H", fDisp, 20, PaperInk, TextAnchor.MiddleCenter); At(hd.rectTransform, 0, 12, w, 24); hd.text = "Strike point";
        impDesc = Txt(impPop, "D", fBody, 13, A(PaperInk, .75f), TextAnchor.MiddleCenter); At(impDesc.rectTransform, 0, 38, w, 18);
        // the ball: viewBox −60..60 drawn at 150 (1.25 px a unit): a shaded disc r 54, ink rim 2.5, dashed cross, the four labels
        float S = 150, k = S / 120;
        var ball = Pic(impPop, "Ball", Tex(S, S, (x, y) =>
        {
            float ux = x / k - 60, uy = y / k - 60, r = Mathf.Sqrt(ux * ux + uy * uy);
            float g = Mathf.Sqrt((ux + 86.4f) * (ux + 86.4f) + (uy + 91.8f) * (uy + 91.8f)) / 118.8f;   // ibg: cx −.3, cy −.35, r 1.1 of the ball's box
            var fill = g < .7f ? Color.Lerp(Color.white, Hex("#e7ecef"), g / .7f) : Color.Lerp(Hex("#e7ecef"), Hex("#b9c4cb"), Mathf.Clamp01((g - .7f) / .3f));
            var c = Over(Color.clear, fill, Cov((r - 54) * k));
            bool dash = Mathf.Repeat((Mathf.Abs(ux) < 1 ? uy : ux) + 54, 7) < 3;
            float cross = Mathf.Min(Mathf.Abs(ux), Mathf.Abs(uy)) * k - .6f; if (r < 54 && dash) c = Over(c, Hex("#9fb0bb"), Cov(cross));
            return Over(c, Ink, Cov((Mathf.Abs(r - 54) - 1.25f) * k));
        }));
        float bx = (w - S) / 2, by = 12 + 44 + 8; At(ball.rectTransform, bx, by, S, S); ball.raycastTarget = true;
        void Lab(string t, float ux, float uy) { var l = Txt(ball.transform, t, fBold, 11, Hex("#5b6b76"), TextAnchor.MiddleCenter); At(l.rectTransform, (ux + 60) * k - 40, (uy + 60) * k - 8, 80, 14); l.text = t; }
        Lab("TOPSPIN", 0, -43); Lab("BACKSPIN", 0, 44); Lab("DRAW", -44, 0); Lab("FADE", 44, 0);
        var dot = Pic(ball.transform, "Dot", Tex(22, 22, (x, y) => { float r = Mathf.Sqrt((x - 11) * (x - 11) + (y - 11) * (y - 11)); return Over(Over(Color.clear, Color.white, Cov(r - 11)), Coral, Cov(r - 8.75f)); }));
        impDotRT = dot.rectTransform; impDotRT.pivot = new Vector2(.5f, .5f); impDotRT.sizeDelta = new Vector2(22, 22);
        var dh = ball.gameObject.AddComponent<DragHandler>(); var brt = ball.rectTransform;
        dh.onMove = p =>
        {   // setFrom: the touch on the ball, in ball radii (44 units), kept inside the ball, to the nearest .05
            RectTransformUtility.ScreenPointToLocalPointInRectangle(brt, p, null, out var lp);
            float x = (lp.x / S - .5f) * 120 / 44, y = (lp.y / S + .5f) * 120 / 44, l = Mathf.Sqrt(x * x + y * y), kk = l > 1 ? 1 / l : 1;
            onImp?.Invoke(new Vector2(Mathf.Round(x * kk * 20) / 20, Mathf.Round(y * kk * 20) / 20));
        };
        // .trajseg: Low / Normal / High on #e3dccb, the chosen one ink with sun text
        float ty = by + S + 8, tw = w - 28;
        var seg = Box(impPop, "Traj", 10, Hex("#e3dccb")); At(seg.rectTransform, 14, ty, tw, 32);
        string[] tn = { "Low", "Normal", "High" }; float cw = (tw - 6 - 8) / 3;
        for (int i = 0; i < 3; i++)
        {
            int tj = i - 1; var b = Box(seg.transform, tn[i], 8, Color.clear); At(b.rectTransform, 3 + i * (cw + 4), 3, cw, 26);
            var t = Txt(b.transform, "T", fBold, 13, PaperInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, cw, 26); t.text = tn[i];
            Press(b, () => onTraj?.Invoke(tj)); trajB[i] = (b, t);
        }
        // .impbtns: Reset (ink outline) and Done (ink, sun text)
        float yb = ty + 32 + 8;
        var rs = Box(impPop, "Reset", 10, Color.clear, 2, PaperInk); At(rs.rectTransform, w / 2 - 4 - 80, yb, 80, 32);
        var rt = Txt(rs.transform, "T", fBold, 14, PaperInk, TextAnchor.MiddleCenter); At(rt.rectTransform, 0, 0, 80, 32); rt.text = "Reset"; Press(rs, () => onImpReset?.Invoke());
        var dn = Box(impPop, "Done", 10, PaperInk); At(dn.rectTransform, w / 2 + 4, yb, 80, 32);
        var dt = Txt(dn.transform, "T", fBold, 14, Sun, TextAnchor.MiddleCenter); At(dt.rectTransform, 0, 0, 80, 32); dt.text = "Done"; Press(dn, () => ShowImp(false));
        impPop.gameObject.SetActive(false);
    }
    // drawImp + the spin button: the dot on the ball, the description, the chosen height
    public void SetImp(Vector2 imp, int traj, string desc, string shortTxt, bool putter)
    {
        impDotRT.anchoredPosition = new Vector2(75 + imp.x * 44 * 1.25f, -75 + imp.y * 44 * 1.25f); Set(impDesc, desc);
        for (int i = 0; i < 3; i++) { bool on = i - 1 == traj; trajB[i].b.color = on ? PaperInk : Color.clear; trajB[i].t.color = on ? Sun : PaperInk; }
        Set(spinT, putter ? "\u2014" : shortTxt.ToUpperInvariant());
        spinDot.enabled = !putter; spinDot.rectTransform.anchoredPosition = new Vector2(24 + (12 + imp.x * 6) * 22 / 24f, -(6 + (12 - imp.y * 6) * 22 / 24f));
    }

    // ---------- #flagBtn: on the green with the putter, a chip top right under the menu: the flagstick in or out ----------
    public Action onFlag; Image flagChip, flagChipDrop; Text flagChipT;
    void BuildFlagChip(float sTop)
    {
        float w = 104; flagChip = Box(root, "FlagChip", 16, Panel); At(flagChip.rectTransform, W - 12 - w, sTop + 10 + 40 + 8, w, 32); flagChipDrop = Drop(root, flagChip.rectTransform, 16, 3, new Color(0, 0, 0, .28f));
        flagChipT = Txt(flagChip.transform, "T", fDisp, 14, Cream, TextAnchor.MiddleCenter); At(flagChipT.rectTransform, 0, 0, w, 32);
        Press(flagChip, () => onFlag?.Invoke()); SetFlagChip(false, false);
    }
    public void SetFlagChip(bool shown, bool flagOut)
    {
        if (flagChip.gameObject.activeSelf != shown) { flagChip.gameObject.SetActive(shown); flagChipDrop.gameObject.SetActive(shown); }
        Set(flagChipT, flagOut ? "Flag out" : "Flag in");
    }

    Texture2D Icon(string n)
    {
        if (icons.TryGetValue(n, out var t)) return t;
        // all in the SVGs' own 24-unit viewBox, drawn into a 24-unit square (scaled to the element by the RawImage)
        Func<float, float, Color> f;
        switch (n)
        {
            case "arrow":   // M12 2 L18 11 H14 V22 H10 V11 H6 Z, fill #6cc8ff, stroke ink 1.2
                { var p = new[] { new Vector2(12, 2), new Vector2(18, 11), new Vector2(14, 11), new Vector2(14, 22), new Vector2(10, 22), new Vector2(10, 11), new Vector2(6, 11) };
                  f = (x, y) => { float d = SdPoly(x, y, p); return Over(Over(Color.clear, Ink, Cov(d - .6f)), SkyC, Cov(d + .6f)); }; break; }
            case "menu":    // three 2.4-wide lines
                f = (x, y) => A(Cream, Cov(Mathf.Min(SdSeg(x, y, 4, 7, 20, 7), Mathf.Min(SdSeg(x, y, 4, 12, 20, 12), SdSeg(x, y, 4, 17, 20, 17))) - 1.2f)); break;
            case "sound":
            case "mute":
                { var sp = new[] { new Vector2(4, 9), new Vector2(8, 9), new Vector2(13, 5), new Vector2(13, 19), new Vector2(8, 15), new Vector2(4, 15) }; bool on = n == "sound";
                  f = (x, y) =>
                  {
                      float d = SdPoly(x, y, sp);
                      if (on && x > 13) { float r = Mathf.Sqrt((x - 12) * (x - 12) + (y - 12) * (y - 12)); float a = Mathf.Abs(Mathf.Atan2(y - 12, x - 12));
                          if (a < .78f) d = Mathf.Min(d, Mathf.Min(Mathf.Abs(r - 5) - 1, Mathf.Abs(r - 8.5f) - 1)); }
                      if (!on) d = Mathf.Min(d, Mathf.Min(SdSeg(x, y, 16, 9, 22, 15), SdSeg(x, y, 22, 9, 16, 15)) - 1);
                      return A(Cream, Cov(d));
                  }; break; }
            case "map":     // M3 6l6-2 6 2 6-2v14l-6 2-6-2-6 2z, M9 4v14 M15 6v14, stroke 2
                { var o = new[] { new Vector2(3, 6), new Vector2(9, 4), new Vector2(15, 6), new Vector2(21, 4), new Vector2(21, 18), new Vector2(15, 20), new Vector2(9, 18), new Vector2(3, 20), new Vector2(3, 6) };
                  f = (x, y) => A(Cream, Cov(Mathf.Min(SdPolyline(x, y, o), Mathf.Min(SdSeg(x, y, 9, 4, 9, 18), SdSeg(x, y, 15, 6, 15, 20))) - 1)); break; }
            case "eye":     // M2 12s3.6-6.5 10-6.5S22 12 22 12s-3.6 6.5-10 6.5S2 12 2 12z, circle r 3.2, stroke 2 (the look button)
            case "eyeInk":
                { var ec = n == "eye" ? Cream : Ink;
                  f = (x, y) =>
                  {   // the almond: where two discs of radius 10.94 (centres 4.44 above and below) overlap
                      float d1 = Mathf.Sqrt((x - 12) * (x - 12) + (y - 16.44f) * (y - 16.44f)) - 10.94f, d2 = Mathf.Sqrt((x - 12) * (x - 12) + (y - 7.56f) * (y - 7.56f)) - 10.94f;
                      float r = Mathf.Sqrt((x - 12) * (x - 12) + (y - 12) * (y - 12));
                      return A(ec, Cov(Mathf.Min(Mathf.Abs(Mathf.Max(d1, d2)), Mathf.Abs(r - 3.2f)) - 1));
                  }; break; }
            case "flagHole":   // the ⛳ of "Green": a pole, a red flag, the green under it
                f = (x, y) =>
                {
                    float e = ((x - 12) * (x - 12)) / 81f + ((y - 19.5f) * (y - 19.5f)) / 9f;
                    var c = Over(Color.clear, Hex("#7cc257"), Cov((Mathf.Sqrt(e) - 1) * 3)); c = Over(c, Ink, Cov((Mathf.Sqrt(((x - 12) * (x - 12)) / 4f + ((y - 19.5f) * (y - 19.5f)) / 1f) - 1)));
                    c = Over(c, Cream, Cov(SdSeg(x, y, 12, 3, 12, 19.5f) - .9f));
                    return Over(c, Hex("#ff4d4d"), Cov(SdPoly(x, y, new[] { new Vector2(12.5f, 3), new Vector2(20, 6), new Vector2(12.5f, 9) })));
                }; break;
            case "target":     // the ◎ of "Landing"
                f = (x, y) => { float r = Mathf.Sqrt((x - 12) * (x - 12) + (y - 12) * (y - 12)); return A(Cream, Cov(Mathf.Min(Mathf.Abs(r - 8.5f) - 1.2f, r - 3.2f))); }; break;
            case "play":    // ▶
                f = (x, y) => A(Color.white, Cov(SdPoly(x, y, new[] { new Vector2(5, 3), new Vector2(21, 12), new Vector2(5, 21) }))); break;
            case "ff":      // ⏩ (tinted by the RawImage)
                f = (x, y) => A(Color.white, Cov(Mathf.Min(SdPoly(x, y, new[] { new Vector2(2, 5), new Vector2(12, 12), new Vector2(2, 19) }), SdPoly(x, y, new[] { new Vector2(12, 5), new Vector2(22, 12), new Vector2(12, 19) })))); break;
            case "camera":  // M3 8.5h3.2l1.6-2.5h8.4l1.6 2.5H21v10H3z, circle (12, 13.2) r 3.3, stroke 2
                { var o = new[] { new Vector2(3, 8.5f), new Vector2(6.2f, 8.5f), new Vector2(7.8f, 6), new Vector2(16.2f, 6), new Vector2(17.8f, 8.5f), new Vector2(21, 8.5f), new Vector2(21, 18.5f), new Vector2(3, 18.5f), new Vector2(3, 8.5f) };
                  f = (x, y) => { float r = Mathf.Sqrt((x - 12) * (x - 12) + (y - 13.2f) * (y - 13.2f)); return A(Cream, Cov(Mathf.Min(SdPolyline(x, y, o), Mathf.Abs(r - 3.3f)) - 1)); }; break; }
            case "chevL": f = (x, y) => A(Cream, Cov(SdPolyline(x, y, new[] { new Vector2(15, 5), new Vector2(8, 12), new Vector2(15, 19) }) - 1.5f)); break;
            case "chevR": f = (x, y) => A(Cream, Cov(SdPolyline(x, y, new[] { new Vector2(9, 5), new Vector2(16, 12), new Vector2(9, 19) }) - 1.5f)); break;
            case "ball":    // the strike-point ball: white disc, ink rim, cross hairs, the coral dot (ballN: no dot, it's drawn on top where the strike is)
            case "ballN":
                f = (x, y) =>
                {
                    float r = Mathf.Sqrt((x - 12) * (x - 12) + (y - 12) * (y - 12));
                    var c = Over(Color.clear, Ink, Cov(r - 9.75f)); c = Over(c, Color.white, Cov(r - 9));
                    c = Over(c, Hex("#c9d3da"), Cov(Mathf.Min(Mathf.Abs(x - 12), Mathf.Abs(y - 12)) - .4f) * (r < 8 ? 1 : 0));
                    return n == "ball" ? Over(c, Coral, Cov(r - 3)) : c;
                }; break;
            default:        // bolt (the power-shot toggle)
                { var p = new[] { new Vector2(13, 2), new Vector2(5, 13.5f), new Vector2(11, 13.5f), new Vector2(10, 22), new Vector2(19, 9.5f), new Vector2(13, 9.5f) };
                  var bc = n == "boltW" ? Color.white : Hex("#ffb36b"); f = (x, y) => A(bc, Cov(SdPoly(x, y, p))); break; }
        }
        float s = 24; var keep = K; K = keep * 2;   // icons drawn at 2x their CSS size: they're scaled down a little (26/24 etc.)
        t = Tex(s, s, f); K = keep; icons[n] = t; return t;
    }
}
