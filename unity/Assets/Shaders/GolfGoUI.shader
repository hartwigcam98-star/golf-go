/* The HUD's shader: Unity's UI/Default, except that see-through pixels mix with what's under them the way the browser does.
   The project draws in linear colour, so the GPU mixes a layer at alpha a with the picture under it in linear light; the web
   game's browser mixes in screen (sRGB) colour. The same rgba() then looks different: a white 8% panel or a 70% glow comes out
   brighter, a dark 88% plate lighter and thinner. The GPU's blend can't be changed, so each pixel's alpha is changed instead:
   to the alpha that lands, in linear light, where the browser's mix would, over the background it most likely sits on (the
   HUD's dark panels for light colours, a mid-tone picture of the course for dark ones). Opaque pixels are untouched.
   (Dec 5 2026, Cam: make the app's HUD match the web.) */
Shader "GolfGo/UI"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; float4 worldPosition : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(o.worldPosition);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            float G2L(float c) { return GammaToLinearSpaceExact(c); }

            // the alpha that makes a linear-light mix of colour s (sRGB) over bg (sRGB) land where the browser's mix at alpha a does,
            // worked out on the channel where s and bg differ most
            float BrowserAlpha(float3 s, float a, float3 bg)
            {
                float3 d = abs(s - bg);
                float sk = s.z, bk = bg.z;
                if (d.x >= d.y && d.x >= d.z) { sk = s.x; bk = bg.x; }
                else if (d.y >= d.z) { sk = s.y; bk = bg.y; }
                float den = G2L(sk) - G2L(bk);
                if (abs(den) < 0.0005) return a;
                return saturate((G2L(bk + a * (sk - bk)) - G2L(bk)) / den);
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 c = (tex2D(_MainTex, i.texcoord) + _TextureSampleAdd) * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                #if !defined(UNITY_COLORSPACE_GAMMA)
                if (c.a > 0.0 && c.a < 1.0)
                {
                    float3 s = float3(LinearToGammaSpaceExact(c.r), LinearToGammaSpaceExact(c.g), LinearToGammaSpaceExact(c.b));
                    float lum = dot(s, float3(0.299, 0.587, 0.114));
                    // light colours sit on the HUD's dark panels: between the meter's body (#081723) and the bottom fade over the grass
                    // (~#29442b in build 72's pictures), so the faint 8% panels neither vanish nor glare; dark ones sit on the course
                    float3 bg = lum > 0.2 ? float3(0.1, 0.17, 0.15) : float3(0.45, 0.52, 0.42);
                    c.a = BrowserAlpha(s, c.a, bg);
                }
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a - 0.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
