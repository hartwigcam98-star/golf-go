using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/* Getting ready (Dec 25 2026, Cam: how do other games run smoothly). A phone makes its own version of every shader the first time that
   shader is drawn, and keeps it until the app or iOS is updated. Made mid-play, each one is a stall: 18 first-time phones had about 44 on
   their first hole, and the stalls also made the game drop to its lowest resolution (PerfGuard). WarmHole (PerfLab.cs) draws the hole
   once off screen, but without the grass, the golfer's shot, the effects or the controls, and into a different kind of picture.
   So on the first launch after an install or an update, the 1st hole is really played through its views behind a full-screen card: the tee,
   the green from the look camera (with the slope grid), the whole hole, a putt, and every effect. Each view stays until the frames come
   easily. The hole is loaded as a practice hole: nothing of it is saved, counted or reported. */
public partial class HoleTest
{
    static string SetupKey => Application.buildGUID + "|" + SystemInfo.operatingSystem + "|" + PlayerPrefs.GetInt("gfx", 1);
    static bool SetupNeeded() => PlayerPrefs.GetString("setup", "") != SetupKey;

    IEnumerator SetupRun(string shotDir)   // shotDir: the look check on the Mac saves a picture of the card
    {
        float t0 = Time.realtimeSinceStartup; hud.ShowSetup(); hud.SetSetup(.06f);
        yield return null; yield return null; yield return new WaitForEndOfFrame(); yield return null;   // (the card is on the screen before the long load)
        Try("setup load", () =>
        {
            HideHome(); practice = true; daily = false; roundSeed = 1; pinV = 3; roundDiff = 0;
            if (gLook != null && gLook.Ok) gLook.Weather(0);
            resuming = true; LoadHole(0);
        });
        resuming = false; intro = false; mapView = false; hud.HidePaper(); camPos = Vector3.zero;
        const int N = 6; GameObject ribbon = null;
        for (int k = 0; k < N && D != null; k++)
        {
            hud.SetSetup(.3f + .7f * k / N); int step = k;
            Try("setup " + step, () =>
            {
                var tee = new Vector2(D.tee[0], D.tee[1]); var pin = new Vector2(D.pin[0], D.pin[1]);
                if (step == 1) { LookGreen(); if (fc != null) { fc.fly = null; fc.dist = fc.distT; } }
                if (step == 2) { fc = null; mapView = true; }
                if (step == 3) { mapView = false; var u = (tee - pin).normalized; b = pin + u * 5; prev = b; bY = D.H(b.x, b.y); fromLie = Lie0; PrepareShot(true); }
                if (step == 4)
                {   // back on the tee, with a bit of everything that flies in front of the camera
                    b = tee; prev = b; bY = D.H(b.x, b.y); fromLie = "tee"; PrepareShot(true);
                    var f = Dir(aim); var at = b + f * 9; float g = D.H(at.x, at.y);
                    FX.Divot(b.x, b.y, aim, 1, "full", "fairway", false); FX.Splash(at.x, at.y, false); FX.Leaves(at.x, at.y, g + 3, f.x, f.y, 8);
                    FX.Birds(at.x, at.y, 2, b.x, b.y, 4, 0); FX.Tee(b.x, b.y, aim, 1.5f, 1, true); FX.PitchMark(at.x, at.y, f.x, f.y);
                    for (int i = 0; i < 24; i++) { var q = b + f * (6 + i * .8f); FX.Trail(q.x, q.y, D.H(q.x, q.y) + 1.5f + i * .08f); }
                    FX.flame = "red"; var tm = M("Tracer");
                    if (tm != null)
                    {
                        ribbon = new GameObject("Setup ribbon"); ribbon.AddComponent<MeshFilter>().sharedMesh = Prims.Get(PrimitiveType.Quad); ribbon.AddComponent<MeshRenderer>().sharedMaterial = tm;
                        ribbon.transform.position = HoleData.U(at.x, at.y, g + 2);
                    }
                }
                if (step == 5) { FX.flame = "blue"; }
                camPos = Vector3.zero;
            });
            // until three frames in a row come easily: at least 4 frames, at most a second and a half
            float v0 = Time.realtimeSinceStartup; int good = 0;
            for (int n = 0; n < 200; n++)
            {
                yield return null; if (step == 1 && fc != null) { fc.fly = null; fc.dist = fc.distT; }
                good = Time.unscaledDeltaTime < .034f ? good + 1 : 0;
                if ((n >= 4 && good >= 3) || (n >= 2 && Time.realtimeSinceStartup - v0 > 1.5f)) break;
            }
            if (shotDir != null && step == 3)
            {
                yield return new WaitForEndOfFrame();
                Try("setup picture", () =>
                {
                    var t = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); t.Apply();
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(shotDir, "setup.png"), t.EncodeToPNG()); Destroy(t); Debug.Log("GGSHOT setup.png");
                });
            }
        }
        if (ribbon) Destroy(ribbon);
        Try("setup end", () => { fc = null; mapView = false; if (D != null) FX = new Effects(D); fxQ = null; });
        pfSetup = Mathf.RoundToInt((Time.realtimeSinceStartup - t0) * 1000); Debug.Log("[setup] " + pfSetup + " ms");
        PlayerPrefs.SetString("setup", SetupKey); PlayerPrefs.Save();
        hud.SetSetup(1); newsChecked = false; ShowHome(); yield return null; hud.HideSetup();
    }
}

public partial class Hud
{
    RectTransform setup, setupBar; float setupW;
    // the get-ready card: the whole screen, over everything
    public void ShowSetup()
    {
        HideSetup();
        var bg = Box(root, "Setup", 0, Hex("#0b2233")); setup = bg.rectTransform; At(setup, 0, 0, W, Hh); bg.raycastTarget = true; bg.sprite = null; bg.type = Image.Type.Simple;   // (no sprite: solid; the square one has soft edges, and stretched this far it let the course show through)
        var cv = bg.gameObject.AddComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 90; bg.gameObject.AddComponent<GraphicRaycaster>();   // (over the home screen too)
        float cy = Hh * .4f, cw = Mathf.Min(W - 80, 300), x = (W - cw) / 2;
        var flag = Pic(setup, "Flag", FlagMark()); At(flag.rectTransform, W / 2 - 32, cy - 124, 64, 64);
        var wm = Txt(setup, "Wordmark", fDisp, 44, Sun, TextAnchor.MiddleCenter); At(wm.rectTransform, 0, cy - 56, W, 56); wm.text = "Golf Go";
        var sh = wm.gameObject.AddComponent<Shadow>(); sh.effectColor = Hex("#050e16"); sh.effectDistance = new Vector2(0, -4 * K);
        var t = Txt(setup, "T", fDisp, 20, Cream, TextAnchor.MiddleCenter); At(t.rectTransform, 20, cy + 22, W - 40, 28); t.text = "Getting the course ready";
        var track = Box(setup, "Track", 8, Hex("#050e16"), 2, A(Cream, .35f)); At(track.rectTransform, x, cy + 62, cw, 16); setupW = cw - 6;
        setupBar = Box(track.transform, "Bar", 5, Sun).rectTransform; At(setupBar, 3, 3, 10, 10);
        var s = Txt(setup, "S", fBody, 15, A(Cream, .85f), TextAnchor.UpperCenter); s.horizontalOverflow = HorizontalWrapMode.Wrap; At(s.rectTransform, x - 10, cy + 92, cw + 20, 44);
        s.text = "Only the first time, and after an update. It keeps your round smooth.";
    }
    public void SetSetup(float f) { if (setupBar) setupBar.sizeDelta = new Vector2(Mathf.Max(10, setupW * Mathf.Clamp01(f)), 10); }
    public void HideSetup() { if (setup) UnityEngine.Object.Destroy(setup.gameObject); setup = null; setupBar = null; }
}
