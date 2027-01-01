// Mountains on the horizon (per-hole-scene-content.js r3Mountains; Scenery.cs builds the shapes): a backdrop like the sky. Each vertex is a
// direction from the eye, drawn at the far plane just after the sky, so all the land and trees stand in front. No light and no haze on it:
// the haze the hills fade into would hide anything this far away. Linear colours, finished by GolfGo/Post like the rest.
Shader "GolfGo/Mountains"
{
    SubShader
    {
        Tags { "Queue" = "Geometry+501" "RenderType" = "Background" "IgnoreProjector" = "True" }
        Cull Off ZWrite Off ZTest LEqual
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 c : TEXCOORD0; };
            v2f vert (float4 v : POSITION, float4 col : COLOR)
            {
                v2f o; o.pos = mul(UNITY_MATRIX_VP, float4(_WorldSpaceCameraPos + v.xyz * 3000., 1));
            #if defined(UNITY_REVERSED_Z)
                o.pos.z = o.pos.w * 1e-6;
            #else
                o.pos.z = o.pos.w * (1 - 1e-6);
            #endif
                o.c = col.rgb; return o;
            }
            float4 frag (v2f i) : SV_Target { return float4(i.c, 1); }
            ENDCG
        }
    }
}
