using UnityEngine;

/* Test switches and shader warm-up (Dec 18 2026, Cam: "Sure", to the performance plan in claude/unity-perf-strategy-2026-12-18.md).
   - Test switches: with Show FPS on, Settings has a "Test switches" row. Its card turns parts of the picture off for this session only
     (nothing saved): shadows, the shading (ambient occlusion and sun shafts), the glow, the whole finish, the water's mirror, the grass,
     the trees. The FPS chip shows the phone's own GPU and main-thread times (FrameTimingManager), so each part's cost can be read off.
   - Warm-up: after a hole is built, the camera draws it once off screen, from the tee and from above, so its shaders and pipeline
     states are made behind the hole card instead of on the first frames of play (new phones ran their first hole at 39-51 FPS). */
public partial class HoleTest
{
    static bool labNoShadows, labNoFinish, labNoTrees;
    double labG, labC; int labN;

    // " · GPU 9.8 · CPU 6.1 ms" for the FPS chip (averaged since the last chip update), or nothing where the phone doesn't say
    string LabMs()
    {
        if (labN == 0) return "";
        string s = " · GPU " + (labG / labN).ToString("0.0") + " · CPU " + (labC / labN).ToString("0.0") + " ms";
        labG = labC = 0; labN = 0; return s;
    }

    void LabCard(bool fromHome)
    {
        Hud.SetRow R(string label, bool off) => new Hud.SetRow { label = label, opts = new[] { "On", "Off" }, on = off ? 1 : 0 };
        var rows = new System.Collections.Generic.List<Hud.SetRow> {
            R("Shadows", labNoShadows), R("Shading", GolfGoLook.NoAO), R("Glow", !GolfGoLook.Bloom), R("Finish", labNoFinish),
            R("Water mirror", WaterReflect.TestOff), R("Grass", Grass.TestOff), R("Trees", labNoTrees),
            new Hud.SetRow { label = "Haze", opts = new[] { "New", "Old" }, on = GolfGoLook.OldHaze ? 1 : 0, note = "Old draws the whole scene a second time for the haze" },
            new Hud.SetRow { label = "Resolution", opts = new[] { "Auto", "100", "77", "62" }, on = LabRes <= 0 ? 0 : LabRes > .9f ? 1 : LabRes > .7f ? 2 : 3, note = "Held at this % so you can compare. Auto follows the frame rate" },
            new Hud.SetRow { label = "Upscaling", opts = new[] { "FSR", "Old" }, on = GolfGoLook.Fsr ? 0 : 1, note = "Only does anything below 100%" },
            new Hud.SetRow { label = "Feel", opts = new[] { "Perfect", "Bad", "Miss" }, on = -1 } };
        rows[1].note = "Shading: ambient occlusion and sun shafts (Enhanced only)";
        rows[3].note = "Finish: the whole colour finish (tone, glow); the picture looks flat without it";
        // the putting test comes first, and unlike the rest it's kept (PuttTest.cs)
        rows.Insert(0, new Hud.SetRow { label = "Putting", opts = new[] { "Today", "12", "13", "14" }, on = PuttTestOn ? puttTest - 11 : 0, note = "Green speed for putts only. Stays on until you change it. Rounds with it don’t count for records or stats" });
        // the look test (LookTest.cs): kept until changed
        rows.Insert(1, new Hud.SetRow { label = "Look", opts = new[] { "Old", "Trees", "New" }, on = LookTest.Opt, note = "New is the game's look now. Old: as it was before Jan 2027. Trees: the old look with the new trees. Stays on until you change it" });
        hud.ShowSettings("TEST SWITCHES", rows, (r, k) =>
        {
            SFX?.Tick(); bool off = k == 1; if (r == 0) { PuttTestSet(k == 0 ? 0 : 11 + k); LabCard(fromHome); return; } r--;
            if (r == 0) { LookSet(LookTest.Opts[k]); LabCard(fromHome); return; } r--;
            switch (r)
            {
                case 0: labNoShadows = off; QualitySettings.shadows = off ? ShadowQuality.Disable : ShadowQuality.All; break;
                case 1: GolfGoLook.NoAO = off; break;
                case 2: GolfGoLook.Bloom = !off; break;
                case 3: labNoFinish = off; if (gLook != null) gLook.enabled = !off; break;
                case 4: WaterReflect.TestOff = off; break;
                case 5: Grass.TestOff = off; break;
                case 6: labNoTrees = off; LabTreesApply(); break;
                case 7: GolfGoLook.OldHaze = off; GolfGoLook.Inst?.DepthMode(); break;
                case 8: LabRes = new[] { 0, 1, .77f, .62f }[Mathf.Clamp(k, 0, 3)]; pgW.Clear(); break;
                case 9: GolfGoLook.Fsr = !off; break;
                case 10: if (k == 0) Haptics.Perfect(); else if (k == 1) Haptics.Bad(); else Haptics.Mishit(); break;
            }
            LabCard(fromHome);
        }, () => { SFX?.Tick(); Settings(fromHome); });
    }
    // the trees switch, again after each hole is built
    void LabTreesApply()
    {
        if (speciesTrees != null && speciesTrees.root != null) speciesTrees.root.gameObject.SetActive(!labNoTrees);
        far?.Show(!labNoTrees);
    }

    void WarmHole()
    {
        if (cam == null || D == null) return;
        int aa = cam.allowMSAA ? Mathf.Max(1, QualitySettings.antiAliasing) : 1;
        var rt = RenderTexture.GetTemporary(256, 512, 24, cam.allowHDR ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear, aa);
        var up = RenderTexture.GetTemporary(320, 640, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); GolfGoLook.UpTo = up;   // (so FSR's steps are made ready too, before the first time the picture is drawn smaller)
        var keepT = cam.targetTexture; var keepP = cam.transform.position; var keepR = cam.transform.rotation;
        try
        {
            var tee = new Vector2(D.tee[0], D.tee[1]); var pin = new Vector2(D.pin[0], D.pin[1]); var dir = (pin - tee).normalized;
            float gt = D.H(tee.x, tee.y);
            void Shot(Vector3 e, Vector3 l) { cam.transform.SetPositionAndRotation(e, Quaternion.LookRotation(l - e, Vector3.up)); cam.targetTexture = rt; cam.Render(); }
            Shot(HoleData.U(tee.x - dir.x * 8, tee.y - dir.y * 8, gt + 3.4f), HoleData.U(tee.x + dir.x * 60, tee.y + dir.y * 60, gt));   // the tee shot
            var mid = (tee + pin) / 2; float gm = D.H(mid.x, mid.y);
            Shot(HoleData.U(mid.x - dir.x * 120, mid.y - dir.y * 120, gm + 90), HoleData.U(mid.x, mid.y, gm));   // the hole from above
        }
        finally { cam.targetTexture = keepT; cam.transform.SetPositionAndRotation(keepP, keepR); RenderTexture.ReleaseTemporary(rt); GolfGoLook.UpTo = null; RenderTexture.ReleaseTemporary(up); }
    }
}
