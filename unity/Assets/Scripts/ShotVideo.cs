using System;
using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

/* Share video (Dec 21 2026, Cam: "Let's go with your pick"): a saved shot's replay made into a video file on the phone and handed to
   the share sheet, so it plays right in a Messages thread. The replay is the one Watch plays (Spectate.cs), drawn off screen into a
   render texture at a steady 30 frames a second of game time (Time.captureFramerate), however fast the phone draws: the open part
   of the picture between the top plate and the bottom panel (the part the camera centres on), 720 wide, with no buttons. Each frame
   is read back from the GPU (AsyncGPUReadback) and written by Plugins/iOS/GGVideo.mm (H.264, caption and Golf Go mark, end card).
   While it's made, a card shows the picture as it's drawn, with Cancel. iPhone only (the button isn't offered elsewhere). */
public partial class HoleTest
{
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern bool GGVidStart(int w, int h, int fps, string title, string sub, int bottomUp);
    [DllImport("__Internal")] static extern void GGVidFrame(byte[] px, int w, int h);
    [DllImport("__Internal")] static extern void GGVidFinish();
    [DllImport("__Internal")] static extern void GGVidCancel();
    static bool VidCan => SystemInfo.supportsAsyncGPUReadback;
#else
    static bool GGVidStart(int w, int h, int fps, string title, string sub, int bottomUp) => false;
    static void GGVidFrame(byte[] px, int w, int h) { }
    static void GGVidFinish() { }
    static void GGVidCancel() { }
    static bool VidCan => false;
#endif
    const int VID_FPS = 30, VID_W = 720;
    class Vid
    {
        public HlItem x; public Spec S; public bool on, done; public int w, h, y0, frames, keepFf, pending;
        public RenderTexture rtCam, rtRead; public byte[] buf; public bool keepDyn;
    }
    Vid vid;

    void HlVideo(HlItem x)
    {
        if (!VidCan) return;
        if (CourseOf(x.cid) == null) { hud.Toast("NOT IN THE APP", "That course isn’t in this version", Hud.Coral); return; }
        var S = SpecParse("{\"pin\":" + x.seed + ",\"pv\":" + (x.pv > 0 ? x.pv : 2) + ",\"s\":[" + x.s + "]}"); if (S == null) { hud.Toast("CAN’T PLAY", "That saved shot couldn’t be read", Hud.Coral); return; }
        foreach (var q in S.s) q.h = x.hi; S.holes.Clear(); S.holes.Add(x.hi);
        vid = new Vid { x = x, S = S, keepFf = PlayerPrefs.GetInt("specff", 1) };
        hud.HidePaper(); SpecStart(S, x.cid, x.day, x.title, null, () => { VidStop(); HlCard(x); });
    }
    bool VidFor(Spec S) => vid != null && S != null && vid.S == S;

    // called by SpecShotNext just before the shot's replay starts
    void VidBegin()
    {
        var v = vid; if (v == null || v.on) return;
        v.S.ff = 1;   // (the video plays at normal speed)
        // the open part of the screen, in the render texture's rows (counted from the bottom), even sizes for the encoder
        float W = Mathf.Max(1, hud.W), H = Mathf.Max(1, hud.Hh);
        int fullH = Mathf.RoundToInt(VID_W * H / W / 2) * 2;
        int top = Mathf.RoundToInt(hud.TopH / H * fullH), bot = Mathf.RoundToInt(hud.BotH / H * fullH);
        int ch = (fullH - top - bot) / 16 * 16; if (ch < 320) { top = 0; bot = 0; ch = fullH / 16 * 16; }
        v.w = VID_W; v.h = ch; v.y0 = Mathf.Clamp(bot + (fullH - top - bot - ch) / 2, 0, fullH - ch);
        v.rtCam = new RenderTexture(VID_W, fullH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = GfxLow ? 1 : 4, name = "ShotVideoCam" };
        v.rtRead = new RenderTexture(VID_W, fullH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "ShotVideoRead" };
        v.rtCam.Create(); v.rtRead.Create();
        v.buf = new byte[v.w * v.h * 4];
        if (!GGVidStart(v.w, v.h, VID_FPS, v.x.title, v.x.sub, VidBottomUp(v.rtRead) ? 1 : 0)) { VidFail(); return; }
        v.keepDyn = cam.allowDynamicResolution; cam.allowDynamicResolution = false;
        cam.targetTexture = v.rtCam;
        OnDemandRendering.renderFrameInterval = 1; Time.captureFramerate = VID_FPS; AudioListener.pause = true;
        v.on = true; v.frames = 0;
        hud.ShowVideoMaking(v.rtRead, new Rect(0, (float)v.y0 / fullH, 1, (float)v.h / fullH), (float)v.w / v.h, VidCancel);
        StartCoroutine(VidLoop(v));
    }

    // which way up the read-back rows come: a texture white in its bottom row, drawn into the read texture and read back
    static int vidBU = -1;
    static bool VidBottomUp(RenderTexture rt)
    {
        if (vidBU >= 0) return vidBU == 1;
        vidBU = 1;
        try
        {
            var t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var px = new Color32[16]; for (int i = 0; i < 16; i++) px[i] = i < 4 ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 255);   // (row 0 of SetPixels is the bottom)
            t.SetPixels32(px); t.Apply();
            var tmp = RenderTexture.GetTemporary(4, 4, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(t, tmp);
            var rq = AsyncGPUReadback.Request(tmp, 0, TextureFormat.RGBA32); rq.WaitForCompletion();
            if (!rq.hasError) { var d = rq.GetData<byte>(); vidBU = d[0] > 128 ? 1 : 0; }
            RenderTexture.ReleaseTemporary(tmp); Destroy(t);
        }
        catch (Exception e) { Debug.Log("[video] orientation " + e.Message); }
        return vidBU == 1;
    }

    IEnumerator VidLoop(Vid v)
    {
        var eof = new WaitForEndOfFrame();
        while (v.on && vid == v)
        {
            yield return eof;
            if (!v.on || vid != v) break;
            Graphics.Blit(v.rtCam, v.rtRead);   // (resolves the smoothing)
            v.pending++;
            AsyncGPUReadback.Request(v.rtRead, 0, 0, v.w, v.y0, v.h, 0, 1, TextureFormat.RGBA32, rq =>
            {
                v.pending--;
                if (rq.hasError || vid != v || v.done) return;
                rq.GetData<byte>().CopyTo(v.buf); GGVidFrame(v.buf, v.w, v.h);
            });
            v.frames++;
            if (v.frames % 6 == 0) hud.VideoProgress("Making video · " + (v.frames / (float)VID_FPS).ToString("0.0") + " s");
        }
    }

    // called by SpecShotNext when the shot is over: a second more of the ball at rest, then the file is finished and shared
    void VidEnd() { if (vid != null && vid.on) StartCoroutine(VidEndRun(vid)); }
    IEnumerator VidEndRun(Vid v)
    {
        yield return new WaitForSeconds(1f);   // (game time: 30 more frames)
        if (vid != v || !v.on) yield break;
        v.on = false;
        yield return new WaitForEndOfFrame();
        AsyncGPUReadback.WaitAllRequests();
        for (int i = 0; i < 60 && v.pending > 0 && vid == v; i++) yield return null;   // (every frame read back and written before the end card)
        if (vid != v) yield break;
        v.done = true;
        hud.VideoProgress("Finishing…");
        GGVidFinish();   // (the share sheet opens when the file is written)
        SpecEnd(true);   // (back: VidStop, then the saved shot's card)
    }
    void VidCancel()
    {
        var v = vid; if (v == null) return; SFX?.Tick();
        v.on = false; v.done = true; GGVidCancel(); SpecEnd(true);
    }
    void VidFail()
    {
        GGVidCancel(); VidStop(); hud.Toast("COULDN’T MAKE THE VIDEO", "Try again, or watch the shot instead", Hud.Coral);
        if (spec) SpecEnd(true);
    }
    // everything back as it was (also when watching ends some other way)
    void VidStop()
    {
        var v = vid; if (v == null) return; vid = null;
        if (!v.done) { v.done = true; GGVidCancel(); }
        Time.captureFramerate = 0; AudioListener.pause = false;
        if (cam != null && cam.targetTexture == v.rtCam) { cam.targetTexture = null; cam.allowDynamicResolution = v.keepDyn; }
        if (v.rtCam) { v.rtCam.Release(); Destroy(v.rtCam); } if (v.rtRead) { v.rtRead.Release(); Destroy(v.rtRead); }
        PlayerPrefs.SetInt("specff", v.keepFf);
        hud.HideVideoMaking();
    }
}
