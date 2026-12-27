// FidelityFX Super Resolution 1 (AMD), carried over from ffx_fsr1.h (github.com/GPUOpen-Effects/FidelityFX-FSR) for the finish's last
// two steps when the 3D picture is drawn with fewer pixels than the screen has (GolfGoLook.cs):
//   fsrEasu: makes the small picture screen size, following the edges; fsrRcas: sharpens it, without ringing.
// Changes from AMD's: single fetches in place of gathers (the same 12 reads), exact reciprocals guarded against zero, and a flat patch
// (sky, water, smooth turf) stops after 4 reads. Both work on the finished picture as the eye sees it (gamma, 0 to 1).
// The includer defines fsrLoad(int2) and fsrLoad2(int2), each clamped to its picture. The same text runs as GLSL in the preview tool
// (unity/SimTests/fsr/fsr.js).
/* Copyright (c) 2021 Advanced Micro Devices, Inc. All rights reserved.
   Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the
   "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish,
   distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to
   the following conditions: The above copyright notice and this permission notice shall be included in all copies or substantial portions
   of the Software. THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE
   WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS
   BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN
   CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE. */
float fsrLum (float3 c) { return c.b * .5 + (c.r * .5 + c.g); }

void fsrTap (inout float3 aC, inout float aW, float2 off, float2 dir, float2 len, float lob, float clp, float3 c)
{
    float2 v = float2(dot(off, dir), dot(off, float2(-dir.y, dir.x))) * len;
    float d2 = min(dot(v, v), clp);
    float wB = .4 * d2 - 1., wA = lob * d2 - 1.;
    wB *= wB; wA *= wA; wB = 1.5625 * wB - .5625;
    float w = wB * wA; aC += c * w; aW += w;
}
// how strong and which way the edge is at one of the four nearest (its own luma lC; a up, b left, d right, e down), weight w
void fsrSet (inout float2 dir, inout float len, float w, float lA, float lB, float lC, float lD, float lE)
{
    float lx = max(abs(lD - lC), abs(lC - lB)), dx = lD - lB; dir.x += dx * w;
    lx = min(abs(dx) / max(lx, 1e-5), 1.); len += lx * lx * w;
    float ly = max(abs(lE - lC), abs(lC - lA)), dy = lE - lA; dir.y += dy * w;
    ly = min(abs(dy) / max(ly, 1e-5), 1.); len += ly * ly * w;
}
// pp: the place in the small picture, in its pixels, less half
float3 fsrEasu (float2 pp)
{
    float2 fp = floor(pp); pp -= fp; int2 o = int2(fp);
    //    b c
    //  e f g h
    //  i j k l
    //    n o
    float3 f = fsrLoad(o), g = fsrLoad(o + int2(1, 0)), j = fsrLoad(o + int2(0, 1)), k = fsrLoad(o + int2(1, 1));
    float3 mn = min(min(f, g), min(j, k)), mx = max(max(f, g), max(j, k)), df = mx - mn;
    if (max(df.r, max(df.g, df.b)) < .012) return lerp(lerp(f, g, pp.x), lerp(j, k, pp.x), pp.y);   // (the answer is held between these four anyway: within 3 of 255)
    float3 b = fsrLoad(o + int2(0, -1)), c = fsrLoad(o + int2(1, -1)), e = fsrLoad(o + int2(-1, 0)), h = fsrLoad(o + int2(2, 0));
    float3 i = fsrLoad(o + int2(-1, 1)), l = fsrLoad(o + int2(2, 1)), n = fsrLoad(o + int2(0, 2)), q = fsrLoad(o + int2(1, 2));
    float bL = fsrLum(b), cL = fsrLum(c), eL = fsrLum(e), fL = fsrLum(f), gL = fsrLum(g), hL = fsrLum(h);
    float iL = fsrLum(i), jL = fsrLum(j), kL = fsrLum(k), lL = fsrLum(l), nL = fsrLum(n), qL = fsrLum(q);
    float2 dir = float2(0., 0.); float len = 0.;
    fsrSet(dir, len, (1. - pp.x) * (1. - pp.y), bL, eL, fL, gL, jL);
    fsrSet(dir, len, pp.x * (1. - pp.y), cL, fL, gL, hL, kL);
    fsrSet(dir, len, (1. - pp.x) * pp.y, fL, iL, jL, kL, nL);
    fsrSet(dir, len, pp.x * pp.y, gL, jL, kL, lL, qL);
    float dr = dot(dir, dir);
    if (dr < 1. / 32768.) dir = float2(1., 0.); else dir *= 1. / sqrt(dr);
    len *= .5; len *= len;
    float st = 1. / max(abs(dir.x), abs(dir.y));   // (dir is exactly one long here)
    float2 len2 = float2(1. + (st - 1.) * len, 1. - .5 * len);
    float lob = .5 + (.21 - .5) * len, clp = 1. / lob;
    float3 aC = float3(0., 0., 0.); float aW = 0.;
    fsrTap(aC, aW, float2(0., -1.) - pp, dir, len2, lob, clp, b); fsrTap(aC, aW, float2(1., -1.) - pp, dir, len2, lob, clp, c);
    fsrTap(aC, aW, float2(-1., 1.) - pp, dir, len2, lob, clp, i); fsrTap(aC, aW, float2(0., 1.) - pp, dir, len2, lob, clp, j);
    fsrTap(aC, aW, float2(0., 0.) - pp, dir, len2, lob, clp, f); fsrTap(aC, aW, float2(-1., 0.) - pp, dir, len2, lob, clp, e);
    fsrTap(aC, aW, float2(1., 1.) - pp, dir, len2, lob, clp, k); fsrTap(aC, aW, float2(2., 1.) - pp, dir, len2, lob, clp, l);
    fsrTap(aC, aW, float2(2., 0.) - pp, dir, len2, lob, clp, h); fsrTap(aC, aW, float2(1., 0.) - pp, dir, len2, lob, clp, g);
    fsrTap(aC, aW, float2(1., 2.) - pp, dir, len2, lob, clp, q); fsrTap(aC, aW, float2(0., 2.) - pp, dir, len2, lob, clp, n);
    return min(mx, max(mn, aC / aW));
}
// sharp: 1 the most, halving for each stop less. The noise guard is on: grass and leaves are fine detail already
float3 fsrRcas (int2 p, float sharp)
{
    float3 b = fsrLoad2(p + int2(0, -1)), d = fsrLoad2(p + int2(-1, 0)), e = fsrLoad2(p), f = fsrLoad2(p + int2(1, 0)), h = fsrLoad2(p + int2(0, 1));
    float bL = fsrLum(b), dL = fsrLum(d), eL = fsrLum(e), fL = fsrLum(f), hL = fsrLum(h);
    float hi = max(max(max(bL, dL), max(fL, hL)), eL), lo = min(min(min(bL, dL), min(fL, hL)), eL);
    float nz = 1. - .5 * min(abs(.25 * (bL + dL + fL + hL) - eL) / max(hi - lo, 1e-4), 1.);
    float3 mn = min(min(b, d), min(f, h)), mx = max(max(b, d), max(f, h));
    float3 hitMin = min(mn, e) / max(4. * mx, float3(1e-4, 1e-4, 1e-4));
    float3 hitMax = (1. - max(mx, e)) / min(4. * mn - 4., float3(-1e-4, -1e-4, -1e-4));
    float3 lb = max(-hitMin, hitMax);
    float lobe = max(-.1875, min(max(lb.r, max(lb.g, lb.b)), 0.)) * sharp * nz;
    return (lobe * (b + d + f + h) + e) / (4. * lobe + 1.);
}
