// The buildings with real materials (BuiltLook.cs): each triangle's material is in its colour's alpha, the pictures are laid on by the
// spot's place in the world (no uvs in the data): along the wall and up it, or along the eave and up the slope.
Shader "GolfGo/Building"
{
    Properties { _BlT ("Siding, shingles, stone, board and batten", 2DArray) = "" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off   // (the neighbourhood homes' walls are wound inward: with back faces off, the two nearest you were missing)
        CGPROGRAM
        #pragma surface surf GG vertex:vert addshadow fullforwardshadows finalcolor:haze
        #pragma target 3.5
        #include "GolfGoBake.cginc"
        UNITY_DECLARE_TEX2DARRAY(_BlT);
        struct Input { float4 color : COLOR; float3 worldPos; float3 wn; float2 bw; };

        void haze (Input IN, SurfaceOutputGG o, inout fixed4 color) { color.rgb = hazeOn(color.rgb, IN.worldPos); }
        void vert (inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o);
            // a flat face seen from behind is lit as its front (walls, roofs, stone, glass and trim: material 1 and up)
            #ifndef UNITY_PASS_SHADOWCASTER
            if (v.color.a > .04 && dot(UnityObjectToWorldNormal(v.normal), _WorldSpaceCameraPos - mul(unity_ObjectToWorld, v.vertex).xyz) < 0) { v.normal = -v.normal; v.tangent.w = -v.tangent.w; }
            // the files round positions to about .03 yd and a pane stands only .015 in front of its wall, so some sank into it: glass out by .06 yd, trim a little more
            if (v.color.a > .37) v.vertex.xyz += normalize(v.normal) * (v.color.a > .43 ? .075 : .06);
            #endif
            o.wn = UnityObjectToWorldNormal(v.normal); o.bw = v.texcoord.xy; }

        // what a window shows of the world across from it (r: Unity's world): sky over a line of trees over the grass
        float3 paneSky (float3 r)
        {
            float3 s = skyFull(normalize(float3(r.x, max(r.y, .03) + .05, -r.z)), 0.);
            s *= .84 / (1. + .5 * dot(s, float3(.3, .5, .2)));   // glass is darker than the sky in it: a cloud across from it no longer turns the pane solid white
            float tr = .045 + .05 * tex2Dlod(_GGNoise, float4(atan2(-r.z, r.x) * .9, .3, 0, 0)).r;
            float3 g = lerp(float3(.15, .17, .10), float3(.05, .065, .045), smoothstep(-.3, -.16, r.y));
            return lerp(g, s, smoothstep(tr - .04, tr + .04, r.y + .17));
        }
        void surf (Input IN, inout SurfaceOutputGG o)
        {
            o.Bk = half2(1, 1); o.Cloud = cloudAt(IN.worldPos); o.Occlusion = 1; o.Alpha = 1; o.Metallic = 0;
            int m = (int)(IN.color.a * 12.75 + .5);   // (alpha = material x 20 / 255)
            float3 alb = IN.color.rgb, n = normalize(IN.wn), wp = IN.worldPos;
            float3 T = normalize(float3(n.z, 0, -n.x) + float3(1e-5, 0, 0)), B = cross(n, T);
            float sm = .15; float3 tn = float3(0, 0, 1);
            if (m >= 1 && m <= 4)
            {
                float s = m == 1 ? 1.76 : m == 2 ? 2.56 : m == 3 ? 2.4 : 1.92; float2 uv = float2(dot(wp, T), dot(wp, B)) / s;
                float4 b = UNITY_SAMPLE_TEX2DARRAY(_BlT, float3(uv, m - 1));
                alb *= b.b * 2. * (.93 + .14 * tex2D(_GGNoise, uv * .13).r); if (m == 3) alb *= .74;
                float2 q = b.rg * 2. - 1.; tn = float3(q, sqrt(max(1. - dot(q, q), .05)));
                sm = m == 1 ? .38 : m == 2 ? .05 : m == 3 ? .1 : .35;
                if (m != 2) alb *= (1. - .42 * exp(-max(IN.bw.x - wp.y, 0.) / .42)) * (1. - .3 * exp(-max(wp.y - IN.bw.y, 0.) / .55));   // shade under the eave, damp at the foot
            }
            else if (m == 5)
            {
                alb *= .55; sm = .1; float3 v = normalize(wp - _WorldSpaceCameraPos), gn = dot(n, v) > 0. ? -n : n;
                float2 pq = float2(dot(wp, T), wp.y) * .045; float2 w = float2(tex2D(_GGNoise, pq).r, tex2D(_GGNoise, pq + .37).g) - .5;
                gn = normalize(gn + (T * w.x + float3(0, 1, 0) * w.y) * .09);   // glass is never perfectly flat
                float f = .3 + .7 * pow(1. - max(dot(-v, gn), 0.), 4.);
                alb *= 1. - f; o.Emission = paneSky(reflect(v, gn)) * .95 * f;
            }
            else if (m == 6) sm = .5;
            o.Albedo = alb; o.Smoothness = sm; o.Normal = tn;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
