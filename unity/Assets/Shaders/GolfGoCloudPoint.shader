// How much sun gets through the clouds at one spot (the golfer): cloudShadowAt (GolfGoSky.cginc) at _GGPt (web coordinates), into a
// 1 x 1 target that the game reads back to shade the golfer and his club (Standard materials, which the cloud shadows don't reach).
Shader "GolfGo/CloudPoint"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "GolfGoSky.cginc"
            float4 _GGPt;
            float4 frag (v2f_img i) : SV_Target { float s = cloudShadowAt(_GGPt.xyz); return float4(s, s, s, 1); }
            ENDCG
        }
    }
}
