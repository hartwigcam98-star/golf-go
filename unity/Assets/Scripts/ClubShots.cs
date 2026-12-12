using UnityEngine;

// the look check's close-ups of the club head (clubShot 1: from the target, at the face; 2: from the player's eyes)
public partial class HoleTest
{
    int clubShot; float clubFov0 = -1;
    void LateUpdate()
    {
        IdleStep();   // (IdleRate.cs: half-rate drawing while the picture is still)
        if (clubShot == 0 || GF == null || !cam) { if (clubFov0 > 0 && cam) { cam.fieldOfView = clubFov0; clubFov0 = -1; } return; }
        if (clubFov0 < 0) clubFov0 = cam.fieldOfView;
        Vector3 H = GF.HeadPos, F = GF.AwayDir, U = GF.AimDir;
        Vector3 at = H + Vector3.up * .025f, from = clubShot == 1 ? H + U * .55f + Vector3.up * .09f + F * .05f : H - F * .5f + Vector3.up * .62f - U * .04f;
        cam.transform.position = from; cam.transform.rotation = Quaternion.LookRotation(at - from, Vector3.up); cam.fieldOfView = 30;
    }
}
