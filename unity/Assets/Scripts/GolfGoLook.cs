using UnityEngine;

/* The web game's light and finish on the Unity camera (sky.js, weather.js, lighting-shared-by-every.js, post-chain.js):
   - the sun: SUN (-.52, .58, .63) normalised, colour SUN_COL (1.5, 1.36, 1.12) x the weather's sun strength, in linear light
     (three's lights divide by pi and the web's sun is SUN_COL x pi; Unity's don't: the same numbers);
   - the sky (GolfGo/Sky) as the skybox, which also lights the course: ambient from the sky (x the weather's env) and the sky's
     reflections, as the web's image-based light from the sky;
   - the clouds' shadows drifting over the course (in the ground, grass and tree shaders: GolfGoBake.cginc cloudAt);
   - the weather (R3_WX): Sunny, Partly cloudy, Cloudy, Overcast: sun, exposure, sky light, cloud cover, grey;
   - the finish (GolfGo/Post): haze, filmic curve x exposure, grade, vignette. */
[RequireComponent(typeof(Camera))]
public class GolfGoLook : MonoBehaviour
{
    public static readonly (string n, float sun, float ex, float env, float cov, float g)[] WX = {
        ("Sunny", 1, 1, 1, .3f, 0), ("Partly cloudy", .68f, .94f, 1.05f, .56f, .25f), ("Cloudy", .42f, .8f, .95f, .86f, .62f), ("Overcast", .2f, .68f, .88f, 1, .92f) };
    static readonly Vector3 SUNW = new Vector3(-.52f, .58f, .63f).normalized;   // the web's (x, up, z south)
    public Light sun; public int wx; Material post, cookieMat, sky; RenderTexture cookie, refl; Camera cam, reflCam; Texture2D noise;
    const float COOKIE = 3000;

    public static Vector3 SunUnity => new Vector3(SUNW.x, SUNW.y, -SUNW.z);
    public bool Ok => post != null;

    void Awake()
    {
        cam = GetComponent<Camera>(); cam.allowHDR = true; Inst = this;
        var ps = Shader.Find("GolfGo/Post"); var ss = Shader.Find("GolfGo/Sky"); var cs = Shader.Find("GolfGo/CloudShadow");
        if (ps != null && ps.isSupported) post = new Material(ps);
        if (ss != null && ss.isSupported) { sky = new Material(ss); RenderSettings.skybox = sky; }
        if (cs != null && cs.isSupported) cookieMat = new Material(cs);
        var nb = Resources.Load<TextAsset>("troy/noise");
        noise = new Texture2D(256, 256, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
        if (nb != null) { noise.SetPixelData(nb.bytes, 0); noise.Apply(true, true); }   // (the top level only: the mips are made from it; LoadRawTextureData wants every mip and threw)
        Shader.SetGlobalTexture("_GGNoise", noise); Shader.SetGlobalVector("_GGSun", SUNW);
        RenderSettings.fog = false;   // (the haze is the finish's)
    }
    /* (Dec 25 2026) the depth texture is a second drawing of the whole scene, every frame. Only Enhanced's shading (ambient occlusion and
       sun shafts) needs it now: the haze is worked out by each surface (GolfGoSky.cginc hazeOn). OldHaze: the old way, for comparing on a
       phone (PerfLab's test switches). Things on Unity's own Standard shader (the flag, the golfer, the ball) are near, or small: no haze. */
    public static GolfGoLook Inst; public static bool OldHaze;
    public void DepthMode()
    {
        if (cam == null) return; bool need = post != null && (OldHaze || (Enhanced && !NoAO));
        var m = need ? DepthTextureMode.Depth : DepthTextureMode.None; if (cam.depthTextureMode != m) cam.depthTextureMode = m;
        Shader.SetGlobalFloat("_GGHaze", post != null && !OldHaze ? 1 : 0);
    }
    void OnPreCull() { DepthMode(); }
    // r3ApplyWx: the weather for this round
    public void Weather(int i)
    {
        wx = Mathf.Clamp(i, 0, WX.Length - 1); var w = WX[wx];
        Shader.SetGlobalFloat("_GGCloudOn", w.cov); Shader.SetGlobalFloat("_GGWxG", w.g);
        if (sun)
        {
            sun.transform.rotation = Quaternion.LookRotation(-SunUnity);
            // SUN_COL x sun strength, linear (lightsUseLinearIntensity): colour = its normalised hue, intensity = the red channel
            sun.color = (LookTest.Light ? new Color(1, 1.68f / 1.92f, 1.3f / 1.92f) : new Color(1, 1.36f / 1.5f, 1.12f / 1.5f)).gamma; sun.intensity = (LookTest.Light ? 1.92f : 1.5f) * w.sun;
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 1;
            // no cookie: the clouds' shadows are worked out in the ground, grass and tree shaders (GolfGoBake.cginc cloudAt), as the
            // web does. A directional light with a cookie is left out of Unity's forward base pass, so the ground (noforwardadd) got
            // no sun at all: no golfer's shadow, no light raking across the turf, no light through the grass and the leaves
            sun.cookie = null;
        }
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox; float env = w.env * (LookTest.Light ? .76f * (1 + .5f * w.g) : 1);   // (the new light dims the sky against a strong sun; under cloud the sky is the light, so it comes back up: Cam, "pretty dim when it's cloudy or overcast")
        RenderSettings.ambientIntensity = env;
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom; RenderSettings.reflectionIntensity = env;
        Shader.SetGlobalVector("_GGE", Vector3.zero); Shader.SetGlobalFloat("_GGTime", Time.time);
        DynamicGI.UpdateEnvironment();   // the sky's light, worked out again for this sky
        // the sky's reflections: the sky alone, into a cube
        if (refl == null) { refl = new RenderTexture(128, 128, 16, RenderTextureFormat.ARGBHalf) { dimension = UnityEngine.Rendering.TextureDimension.Cube, useMipMap = true, autoGenerateMips = true }; refl.Create(); }
        if (reflCam == null) { var go = new GameObject("Sky reflection") { hideFlags = HideFlags.HideAndDontSave }; reflCam = go.AddComponent<Camera>(); reflCam.enabled = false; reflCam.cullingMask = 0; reflCam.clearFlags = CameraClearFlags.Skybox; reflCam.allowHDR = true; }
        reflCam.RenderToCubemap(refl, 63); RenderSettings.customReflectionTexture = refl;
    }
    void LateUpdate()
    {
        DepthMode(); var E = transform.position; Shader.SetGlobalVector("_GGE", new Vector3(E.x, E.y, -E.z)); Shader.SetGlobalFloat("_GGTime", Time.time);
        if (sun && cookie != null && cookieMat != null)
        {   // the cookie round the camera: the light sits at the origin; texels wrap every COOKIE yards in its plane
            var R = sun.transform.right; var U = sun.transform.up; sun.transform.position = Vector3.zero;
            cookieMat.SetVector("_GGLightO", new Vector4(0, 0, Vector3.Dot(E, R), Vector3.Dot(E, U)));
            cookieMat.SetVector("_GGLightR", R); cookieMat.SetVector("_GGLightU", U); cookieMat.SetFloat("_GGCookieS", COOKIE);
            Graphics.Blit(null, cookie, cookieMat);
        }
    }
    public int Posts;   // (finish passes run: for the on-screen check)
    public static System.Action AfterPost;
    // Enhanced graphics (the menu's Graphics: Enhanced / Web): ambient occlusion and sun shafts here; sharper shadows and denser
    // grass in HoleTest.ApplyGfx
    public static bool Enhanced = true;
    public static bool Bloom = true, Glare = true, NoAO; public string SrcFmt = "";   // (the picture's format: HDR is a float one)
    /* FSR 1 (Dec 25 2026, Cam: "Yes let's do it"): when the picture is drawn with fewer pixels than the screen (PerfGuard, or Low's 85%),
       AMD's FSR makes it screen size in place of plain stretching (GolfGoFsr.cginc). At full resolution nothing changes and nothing
       is added. The HUD is drawn after, at full size, as before. UpTo: the look check's way to see it off screen. */
    public static bool Fsr = true, FsrRan; public static RenderTexture UpTo; const float FSR_SHARP = .87f;
    static void Rel(RenderTexture r) { if (r != null) RenderTexture.ReleaseTemporary(r); }
    static int r111 = -1; static bool Rgb111110 { get { if (r111 < 0) r111 = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float) ? 1 : 0; return r111 == 1; } }
    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        Posts++; SrcFmt = src.format.ToString();
        if (post == null) { Graphics.Blit(src, dst); return; }
        var w = WX[wx]; post.SetFloat("_GGExpo", (LookTest.Light ? .93f * (1 + .32f * w.g) : .97f) * w.ex); post.SetFloat("_GGAsp", (float)cam.pixelWidth / cam.pixelHeight);
        post.SetFloat("_GGHazeP", OldHaze ? 1 : 0); post.SetMatrix("_GGInvProj", cam.projectionMatrix.inverse); post.SetMatrix("_GGCamToWorld", cam.cameraToWorldMatrix);
        int W = src.width, H = src.height; var fmt = Rgb111110 ? RenderTextureFormat.RGB111110Float : RenderTextureFormat.ARGBHalf;   // (Dec 18 2026: the glow and sun shafts in the lighter float format: same picture, half the memory traffic)
        RenderTexture T(int d, RenderTextureFormat f) { var r = RenderTexture.GetTemporary(Mathf.Max(1, W >> d), Mathf.Max(1, H >> d), 0, f); r.filterMode = FilterMode.Bilinear; r.wrapMode = TextureWrapMode.Clamp; return r; }
        void Blur(RenderTexture a, RenderTexture b, int pass)
        {
            post.SetVector("_GGDir", new Vector4(1f / a.width, 0)); Graphics.Blit(a, b, post, pass);
            post.SetVector("_GGDir", new Vector4(0, 1f / a.height)); Graphics.Blit(b, a, post, pass);
        }
        // Enhanced: ambient occlusion at half size (the web's High setting), then sun shafts at a quarter
        RenderTexture ao = null, aoB = null, sh = null, shB = null;
        if (Enhanced && !NoAO)
        {
            var af = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf) ? RenderTextureFormat.RGHalf : RenderTextureFormat.ARGBHalf;
            ao = T(1, af); aoB = T(1, af); var P = cam.projectionMatrix;
            post.SetVector("_GGK", new Vector4(P.m00, P.m11, 1f / ao.width, 1f / ao.height));
            Graphics.Blit(src, ao, post, 4); Blur(ao, aoB, 5);
            post.SetTexture("_GGAO", ao); post.SetFloat("_GGAOOn", 1);
        }
        else { post.SetTexture("_GGAO", Texture2D.whiteTexture); post.SetFloat("_GGAOOn", 0); }
        float shK = 0; var sv = cam.WorldToViewportPoint(cam.transform.position + SunUnity * 4000);
        if (Enhanced && !NoAO && sv.z > 0)
        {   // full strength with the sun on screen, fading out as it gets more than 60% of the screen beyond an edge
            float ox = Mathf.Max(0, Mathf.Max(-sv.x, sv.x - 1)), oy = Mathf.Max(0, Mathf.Max(-sv.y, sv.y - 1));
            shK = .35f * WX[wx].sun * Mathf.Clamp01(1 - Mathf.Max(ox, oy) / .6f);
        }
        if (shK > .01f)
        {
            sh = T(2, fmt); shB = T(2, fmt); post.SetVector("_GGSunS", new Vector4(sv.x, sv.y, 0, 0));
            Graphics.Blit(src, sh, post, 6); Blur(sh, shB, 3);
            post.SetTexture("_GGShaft", sh); post.SetFloat("_GGShaftK", shK);
        }
        else { post.SetTexture("_GGShaft", Texture2D.blackTexture); post.SetFloat("_GGShaftK", 0); }
        // the bloom (r3Post, the phones' "fast" level): bright pass at half size, blurred, then a quarter and an eighth, each blurred
        RenderTexture b1 = null, b1b = null, b2 = null, b2b = null, b3 = null, b3b = null;
        if (Bloom)
        {
            b1 = T(1, fmt); b1b = T(1, fmt); b2 = T(2, fmt); b2b = T(2, fmt); b3 = T(3, fmt); b3b = T(3, fmt);
            Graphics.Blit(src, b1, post, 1); Blur(b1, b1b, 3);
            Graphics.Blit(b1, b2, post, 2); Blur(b2, b2b, 3);
            Graphics.Blit(b2, b3, post, 2); Blur(b3, b3b, 3);
            post.SetTexture("_GGB1", b1); post.SetTexture("_GGB2", b2); post.SetTexture("_GGB3", b3); post.SetFloat("_GGBloomK", .55f);
        }
        else { post.SetTexture("_GGB1", Texture2D.blackTexture); post.SetTexture("_GGB2", Texture2D.blackTexture); post.SetTexture("_GGB3", Texture2D.blackTexture); post.SetFloat("_GGBloomK", 0); }
        // the sun's glare: where the sun is on screen (viewport, y up) and how far inside the edges (fading over 120 px)
        var sp = cam.WorldToViewportPoint(cam.transform.position + SunUnity * 4000); var sunP = Vector4.zero;
        if (Glare && sp.z > 0)
        {
            float Wp = cam.pixelWidth, Hp = cam.pixelHeight, sx = sp.x * Wp, sy = (1 - sp.y) * Hp;
            if (sx > -40 && sx < Wp + 40 && sy > -40 && sy < Hp + 40) sunP = new Vector4(sp.x, sp.y, Mathf.Clamp01(Mathf.Min(sx + 40, Wp + 40 - sx, sy + 40, Hp + 40 - sy) / 120), 0);
        }
        post.SetVector("_GGSunP", sunP);
        var to = UpTo != null ? UpTo : dst; FsrRan = false;
        bool own = UpTo != null || cam.targetTexture != null;
        int lw = own ? src.width : cam.scaledPixelWidth, lh = own ? src.height : cam.scaledPixelHeight;   // (the pixels really drawn)
        int fw = UpTo != null ? UpTo.width : own ? lw : cam.pixelWidth, fh = UpTo != null ? UpTo.height : own ? lh : cam.pixelHeight;
        if (Fsr && lw > 0 && lh > 0 && lw < fw - 2 && lh < fh - 2)
        {   // drawn small: the finish at that size, kept as the eye sees it, then made screen size along its edges, then sharpened
            var a = RenderTexture.GetTemporary(lw, lh, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var b = RenderTexture.GetTemporary(fw, fh, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            post.SetFloat("_GGRaw", 1); Graphics.Blit(src, a, post, 0); post.SetFloat("_GGRaw", 0);
            post.SetVector("_GGFsrIn", new Vector4(lw, lh, lw - 1, lh - 1)); Graphics.Blit(a, b, post, 7);
            post.SetVector("_GGFsrOut", new Vector4(fw, fh, fw - 1, fh - 1)); post.SetFloat("_GGSharp", FSR_SHARP); Graphics.Blit(b, to, post, 8);
            Rel(a); Rel(b); FsrRan = true;
        }
        else { post.SetFloat("_GGRaw", 0); Graphics.Blit(src, to, post, 0); }
        if (UpTo != null) Graphics.Blit(UpTo, dst);
        RenderTexture.active = dst; AfterPost?.Invoke();   // (what the web draws on its 2D overlay over the picture: the flames)
        Rel(b1); Rel(b1b); Rel(b2); Rel(b2b); Rel(b3); Rel(b3b); Rel(ao); Rel(aoB); Rel(sh); Rel(shB);   // (no new array each frame)
    }
}
