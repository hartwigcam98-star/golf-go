// The web game's far trees (real-tree-positions-from.js R3T_IMP_VS + R3.mat.imp): pictures of the tree models (the atlas r3tImpBake
// drew), each a card standing up and turned to the camera, lit as a rounded crown, alpha-tested (held up in the small mips), tinted,
// a little light through when looking toward the sun. Per tree: _Far[i] (the web's world; Unity's z is turned round here).
Shader "GolfGo/Far"
{
    Properties { _MainTex ("Tree picture atlas", 2D) = "white" {} _Cutoff ("Alpha cutoff", Float) = 0.5 }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard vertex:vert addshadow alphatest:_Cutoff finalcolor:haze   // (addshadow: the cards write the depth texture too, for Enhanced's shading)
        #pragma target 3.5
        #include "GolfGoSky.cginc"
        sampler2D _MainTex; float4 _MainTex_TexelSize;
        // one static mesh for all of a hole's far trees (FarTrees.cs): four corners a tree, its data in the vertex
        // (texcoord1: position + flip, texcoord2: size, texcoord3: atlas rect, tangent: tint); no instancing or buffers
        struct FarTree { float3 p; float4 s; float4 r; float3 c; };
        struct Input { float2 atlUV; float3 tint; float3 worldPos; };
        void haze (Input IN, SurfaceOutputStandard o, inout fixed4 color) { color.rgb = hazeOn(color.rgb, IN.worldPos); }
        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            FarTree t; t.p = v.texcoord1.xyz; t.s = float4(v.texcoord2.xy, v.texcoord1.w, 0); t.r = v.texcoord3; t.c = v.tangent.xyz;
            float3 toE = _GGE - t.p; float2 hz = normalize(toE.xz + float2(1e-4, 0)); float3 rgt = float3(hz.y, 0, -hz.x);
            float3 n = normalize(float3(hz.x, 0, hz.y) * .75 + rgt * v.vertex.x * 1.3 + float3(0, v.vertex.y * .9 - .15, 0));
            float3 p = t.p + rgt * v.vertex.x * t.s.x + float3(0, v.vertex.y * t.s.y, 0);
            v.vertex = float4(p.x, p.y, -p.z, 1); v.normal = float3(n.x, n.y, -n.z);
            float2 uv = v.texcoord.xy;
            o.atlUV = float2(lerp(t.r.x, t.r.z, t.s.z > 0 ? uv.x : 1 - uv.x), lerp(t.r.y, t.r.w, uv.y)); o.tint = t.c;
        }
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float4 c = tex2D(_MainTex, IN.atlUV);
            float2 ts = IN.atlUV * _MainTex_TexelSize.zw, qx = ddx(ts), qy = ddy(ts); float lod = .5 * log2(max(max(dot(qx, qx), dot(qy, qy)), 1e-6));
            float3 alb = c.rgb * IN.tint;
            float3 vv = normalize(_WorldSpaceCameraPos - IN.worldPos);
            o.Emission = alb * _LightColor0.rgb * .3 * pow(max(dot(-vv, _WorldSpaceLightPos0.xyz), 0), 3);
            o.Albedo = alb; o.Smoothness = 1 - .85; o.Metallic = 0; o.Alpha = c.a * (1 + max(lod, 0) * .2);
        }
        ENDCG
    }
}
