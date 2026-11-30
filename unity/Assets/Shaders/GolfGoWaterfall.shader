// The web game's waterfalls (per-hole-scene-content.js R3_WF_VS / R3_WF_FS): two layers of falling sheet (kind 0 and .4) streaked by
// moving noise, brighter as it drops and soft at its edges, and the foam pool where it lands (kind 1) with rings running outward.
// uv: the sheet's (across, down) or the pool's (radius, angle); uv2.x: the kind. Blended over the scene, no depth write, both sides.
Shader "GolfGo/Waterfall"
{
    Properties { }
    SubShader
    {
        Tags { "Queue" = "Transparent+5" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float k : TEXCOORD1; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.k = v.uv2.x; return o; }
            float wh(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float wn(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3. - 2. * f); return lerp(lerp(wh(i), wh(i + float2(1, 0)), f.x), lerp(wh(i + float2(0, 1)), wh(i + float2(1, 1)), f.x), f.y); }
            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y; float3 c; float al;
                if (i.k < .9)
                {
                    float a = i.uv.x, s = i.uv.y, sp = 1.6 + i.k * 1.4;
                    float f1 = wn(float2(a * 9. + i.k * 7., s * 4. - t * sp * 1.9)), f2 = wn(float2(a * 21. + 3., s * 10. - t * sp * 3.)), st = smoothstep(.38, .92, f1 * .62 + f2 * .38);
                    c = lerp(float3(.36, .52, .6), float3(.95, .97, 1.), saturate(.2 + st * .8 + s * s * .55));
                    float edge = smoothstep(0., .2, a) * smoothstep(1., .8, a) * (.75 + .25 * wn(float2(a * 5., s * 3. - t * 2.)));
                    al = saturate((.55 + .35 * st + .25 * s) * edge * smoothstep(0., .05, s) * (1. - i.k * .4));
                }
                else
                {
                    float r = i.uv.x, an = i.uv.y, ring = .5 + .5 * sin(r * 24. - t * 6.5), fz = wn(float2(an * 7., r * 5. - t * 1.4));
                    float foam = pow(max(0., 1. - r), 1.4) * (.5 + .5 * fz) * (.65 + .35 * ring); c = float3(.93, .96, .98); al = clamp(foam, 0., .95);
                }
            #ifdef UNITY_COLORSPACE_GAMMA
                c = LinearToGammaSpace(c);
            #endif
                return fixed4(c, al);
            }
            ENDCG
        }
    }
}
