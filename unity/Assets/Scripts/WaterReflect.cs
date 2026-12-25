using UnityEngine;

/* The water's mirror (Stage 6): the web game reflects the scene in its water (a planar reflection render target, rfT). This renders
   the same: a second camera mirrored in the water's plane (y = level), clipped at the plane (oblique near plane) so nothing below
   the water shows, at half the screen's size, without shadows and without the water itself, into a texture the water shader samples
   at each pixel's screen position. Called once a frame, before the main camera renders. */
public class WaterReflect
{
    Camera rc; RenderTexture rt; readonly Material mat; float level; public bool on = true;
    public static bool TestOff;   // (PerfLab's test switch)
    Renderer water; readonly Plane[] planes = new Plane[6]; bool hid;
    public void SetWater(Renderer r) => water = r;
    public const int WaterLayer = 4;   // Unity's built-in "Water" layer
    public WaterReflect(Material m) { mat = m; }
    public void SetLevel(float y) => level = y;
    public void Render(Camera cam)
    {
        if (!on || HoleTest.GfxLow || TestOff || mat == null) { if (mat) mat.SetFloat("_ReflOn", 0); return; }
        // (Dec 18 2026) no mirror drawn while no water is in view: behind the camera, off to the side, or the camera below the water's
        // level. The last mirror picture is kept for when the water comes back into view (it's redrawn on the next drawn frame anyway).
        if (water != null)
        {
            if (cam.transform.position.y < level) { hid = true; return; }
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            if (!GeometryUtility.TestPlanesAABB(planes, water.bounds)) { hid = true; return; }
        }
        // (a quarter of the screen each way, and every other frame: it is blurred and rippled anyway; it was half, every frame)
        if (rt != null && !hid && (Time.frameCount & 1) == 1) return;
        hid = false;   // (back in view: drawn at once, so an old picture never shows)
        int w = Mathf.Max(64, cam.pixelWidth / 4), h = Mathf.Max(64, cam.pixelHeight / 4);
        if (rt == null || rt.width != w || rt.height != h) { if (rt) Object.Destroy(rt); rt = new RenderTexture(w, h, 16) { name = "WaterRefl", hideFlags = HideFlags.DontSave }; }
        if (rc == null) { var go = new GameObject("Water reflection") { hideFlags = HideFlags.HideAndDontSave }; rc = go.AddComponent<Camera>(); rc.enabled = false; }
        rc.CopyFrom(cam); rc.cullingMask = cam.cullingMask & ~(1 << WaterLayer); rc.targetTexture = rt; rc.allowMSAA = false; rc.depthTextureMode = DepthTextureMode.None;   // (copied from the main camera, it drew the mirror twice)
        // mirror the camera in the plane y = level
        var n = Vector3.up; var p = new Vector3(0, level, 0); float d = -Vector3.Dot(n, p);
        var R = Reflection(new Vector4(n.x, n.y, n.z, d));
        rc.worldToCameraMatrix = cam.worldToCameraMatrix * R;
        // clip everything below the water: an oblique near plane on the mirror plane (a hair above it)
        var cp = CameraSpacePlane(rc, p + n * .02f, n);
        rc.projectionMatrix = cam.CalculateObliqueMatrix(cp);
        var sd = QualitySettings.shadowDistance; QualitySettings.shadowDistance = 0;
        float hz = Shader.GetGlobalFloat("_GGHaze"); Shader.SetGlobalFloat("_GGHaze", 0);   // (the water hazes its whole picture, mirror and all)
        GL.invertCulling = true; rc.Render(); GL.invertCulling = false; Shader.SetGlobalFloat("_GGHaze", hz);
        QualitySettings.shadowDistance = sd;
        mat.SetTexture("_ReflTex", rt); mat.SetFloat("_ReflOn", 1);
    }
    static Vector4 CameraSpacePlane(Camera c, Vector3 pos, Vector3 normal)
    {
        var m = c.worldToCameraMatrix; var cpos = m.MultiplyPoint(pos); var cn = m.MultiplyVector(normal).normalized;
        return new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cpos, cn));
    }
    static Matrix4x4 Reflection(Vector4 pl)
    {
        var m = new Matrix4x4();
        m.m00 = 1 - 2 * pl[0] * pl[0]; m.m01 = -2 * pl[0] * pl[1]; m.m02 = -2 * pl[0] * pl[2]; m.m03 = -2 * pl[3] * pl[0];
        m.m10 = -2 * pl[1] * pl[0]; m.m11 = 1 - 2 * pl[1] * pl[1]; m.m12 = -2 * pl[1] * pl[2]; m.m13 = -2 * pl[3] * pl[1];
        m.m20 = -2 * pl[2] * pl[0]; m.m21 = -2 * pl[2] * pl[1]; m.m22 = 1 - 2 * pl[2] * pl[2]; m.m23 = -2 * pl[3] * pl[2];
        m.m30 = 0; m.m31 = 0; m.m32 = 0; m.m33 = 1; return m;
    }
}
