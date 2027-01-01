/* The bag screen's clubs, bag and ball (BagStage.cs, Jan 1 2027): a little photo studio worked out in the shader (a white softbox
   overhead, a strip light each side, a grassy floor), so they look the same whatever course, sky and hour are loaded behind the
   home screen, or none at all. No textures, no scene lights. _Dimple = 1: the ball's dimples. */
Shader "GolfGo/Bag"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _Metallic ("Metal", Range(0,1)) = 0
        _Rough ("Rough", Range(0,1)) = 0.4
        _Dimple ("Dimples", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _Color;
            float _Metallic, _Rough, _Dimple;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 wn : TEXCOORD1; float3 op : TEXCOORD2; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.op = v.vertex.xyz;
                return o;
            }

            // the studio, seen in direction d; r widens every edge as a rough surface does
            float3 Studio(float3 d, float r)
            {
                float w = 0.04 + r * 0.55;
                float3 c = lerp(float3(0.07, 0.12, 0.05), float3(0.22, 0.34, 0.46), smoothstep(-w - 0.1, w + 0.1, d.y));
                float soft = 1.0 - r * 0.55;
                c += float3(1.0, 1.0, 1.0) * 1.9 * soft * smoothstep(0.72 - w, 0.72 + w, d.y);
                c += float3(1.0, 1.0, 1.0) * 1.2 * soft * smoothstep(0.80 - w, 0.80 + w, dot(d, float3(-0.88, 0.28, -0.38)));
                c += float3(0.85, 0.95, 1.0) * 0.9 * soft * smoothstep(0.84 - w, 0.84 + w, dot(d, float3(0.90, 0.16, -0.40)));
                return c;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 N = normalize(i.wn), V = normalize(_WorldSpaceCameraPos - i.wp);
                if (_Dimple > 0.5)
                {   // 17 rows of round dents; each leans the normal toward its own middle
                    float3 p = normalize(i.op);
                    float PI_ = 3.14159265;
                    float row = clamp(floor(acos(clamp(p.y, -1.0, 1.0)) / PI_ * 17.0), 0.0, 16.0);
                    float a = (row + 0.5) / 17.0 * PI_, sa = sin(a), n = max(4.0, floor(34.0 * sa + 0.5));
                    float off = frac(row * 0.5);
                    float k = floor(atan2(p.z, p.x) / (2.0 * PI_) * n - off + 0.5) + off;
                    float ph = k / n * 2.0 * PI_;
                    float3 t = p - float3(sa * cos(ph), cos(a), sa * sin(ph));
                    float q = length(t) / 0.074;
                    if (q < 1.0) N = normalize(N - UnityObjectToWorldNormal(normalize(t + float3(1e-5, 0.0, 0.0))) * 0.30 * sin(q * PI_));
                }
                float nv = dot(N, V);
                if (nv < 0.0) { N = N - 2.0 * nv * V; nv = -nv; }
                float3 L = normalize(float3(-0.35, 0.75, -0.6));
                float nl = saturate(dot(N, L)), up = N.y * 0.5 + 0.5;
                float3 base = _Color.rgb;
                float3 diff = base * (1.0 - _Metallic) * (lerp(float3(0.16, 0.19, 0.13), float3(0.50, 0.54, 0.60), up) + nl * float3(0.62, 0.59, 0.53));
                float3 F0 = lerp(float3(0.04, 0.04, 0.04), base, _Metallic);
                float f = pow(1.0 - saturate(nv), 5.0) * (1.0 - _Rough);
                float3 F = F0 + (float3(1.0, 1.0, 1.0) - F0) * f;
                float3 H = normalize(L + V);
                float gl = exp2(10.0 * (1.0 - _Rough) + 1.0);
                float3 spec = Studio(reflect(-V, N), _Rough) * F + F * pow(saturate(dot(N, H)), gl) * (gl + 2.0) * 0.06 * nl;
                float3 c = diff + spec;
                c = c * (1.0 + c * 0.16) / (1.0 + c * 0.55) * 1.18;   // (the brightest highlights roll off instead of clipping)
                return float4(saturate(c), 1.0);
            }
            ENDCG
        }
    }
}
