// A little snow over the street, around whoever looks. Not under the marquee and not inside.
Shader "Palace/Snow"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertSnow
            #pragma fragment Frag
            #include "Palace.hlsl"
            #define BOX float3(26, 16, 26)
            struct In { float3 position : POSITION; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; };
            struct Out { float4 clip : SV_POSITION; float2 at : TEXCOORD0; float alpha : TEXCOORD1; };
            Out VertSnow(In v)
            {
                Out o; float t = _Time.y, speed = 0.75 + 0.6 * v.seed.x;
                float3 place = v.position * BOX + float3(t * 0.35 + 0.35 * sin(t * (0.5 + v.seed.y) + v.seed.x * 40), -t * speed, t * 0.12 + 0.3 * sin(t * (0.4 + v.seed.x) + v.seed.y * 40));
                float3 p = (frac((place - _WorldSpaceCameraPos) / BOX) - 0.5) * BOX + _WorldSpaceCameraPos;
                float3 to = _WorldSpaceCameraPos - p; float away = length(to); float3 d = to / max(0.01, away), right = normalize(cross(float3(0, 1, 0), d)), up = cross(d, right);
                bool roofed = p.z > -34.3 || (abs(p.x) < 10.6 && p.z > -38.9 && p.y < 12.6), below = p.y < (p.z > -41.6 ? 4.82 : 4.70);
                float size = 0.010 + 0.013 * v.seed.y;
                size = max(size, away * 0.0011);
                o.alpha = 0.62 * smoothstep(0.35, 1.2, away) * smoothstep(13, 8, away) * saturate((0.010 + 0.013 * v.seed.y) / size);
                o.at = v.uv;
                o.clip = roofed || below || o.alpha < 0.01 ? float4(2, 2, 2, 1) : mul(unity_MatrixVP, float4(p + (right * v.uv.x + up * v.uv.y) * size, 1));
                return o;
            }
            float4 Frag(Out i) : SV_Target { float r = saturate(1 - dot(i.at, i.at)); return float4(0.74, 0.77, 0.86, r * i.alpha); }
            ENDHLSL
        }
    }
}
