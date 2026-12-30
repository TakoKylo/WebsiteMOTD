// The projector's light in the air: a pyramid from its window to the screen, in the colours of the film
Shader "Palace/Beam"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One One, Zero One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertBeam
            #pragma fragment Frag
            #include "Palace.hlsl"
            #define FROM float3(0, 14.3, 0.6)
            #define DEEP 45.6
            struct Out { float4 clip : SV_POSITION; float3 world : TEXCOORD0; };
            Out VertBeam(float3 position : POSITION) { Out o; o.world = mul(unity_ObjectToWorld, float4(position, 1)).xyz; o.clip = mul(unity_MatrixVP, float4(o.world, 1)); return o; }

            static const float KX = SCREEN_HALF.x / DEEP, KY = SCREEN_HALF.y / DEEP, MID = (9.4 - 14.3) / DEEP;
            /// How far inside each side, counted at the distance of p: x and y, both sides
            float4 Inside(float3 q) { return float4(KX * q.z - q.x, KX * q.z + q.x, (MID + KY) * q.z - q.y, q.y - (MID - KY) * q.z); }

            float Speck(float3 p) { p = frac(p * 0.3183099 + 0.1) * 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Dust(float3 p)
            {
                float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Speck(i), Speck(i + float3(1, 0, 0)), f.x), lerp(Speck(i + float3(0, 1, 0)), Speck(i + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(Speck(i + float3(0, 0, 1)), Speck(i + float3(1, 0, 1)), f.x), lerp(Speck(i + float3(0, 1, 1)), Speck(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            float4 Frag(Out i, bool front : SV_IsFrontFace) : SV_Target
            {
                float bright = _PalaceLevel.z;
                if (bright < 0.003) discard;
                float3 eye = _WorldSpaceCameraPos - FROM, d = normalize(i.world - _WorldSpaceCameraPos), q = i.world - FROM;
                float4 here = Inside(eye);
                bool within = eye.z > 0 && eye.z < DEEP && min(min(here.x, here.y), min(here.z, here.w)) > 0;
                if (within == front) discard;       // from outside through its front, from inside to its back
                float3 from = within ? eye : q;
                // Out through the first side it reaches
                float4 g = Inside(from), turn = Inside(d);
                float far = 200;
                [unroll] for (int k = 0; k < 4; k++) if (turn[k] < -1e-5) far = min(far, max(0, g[k]) / -turn[k]);
                if (d.z > 1e-4) far = min(far, (DEEP - from.z) / d.z); else if (d.z < -1e-4) far = min(far, (from.z - 0.1) / -d.z);
                const int steps = 14;
                float jitter = frac(52.9829189 * frac(dot(i.clip.xy, float2(0.06711056, 0.00583715)))), dt = far / steps;
                float3 sum = 0;
                [loop] for (int s = 0; s < steps; s++)
                {
                    float3 p = from + d * ((s + jitter) * dt);
                    float w = max(0.2, p.z);
                    float2 at = float2(p.x / (w * KX), (p.y / w - MID) / KY), edge = smoothstep(1, 0.86, abs(at));
                    float dust = 0.72 + 0.56 * Dust(p * float3(0.55, 0.9, 0.42) + float3(_Time.y * 0.07, -_Time.y * 0.045, _Time.y * 0.05));
                    sum += _PalaceSmall.SampleLevel(sampler_LinearClamp, at * 0.5 + 0.5, 0).rgb * (dust * edge.x * edge.y / (1.6 + 0.16 * w));
                }
                // Brightest when you look back at the window it comes out of
                float back = saturate(-d.z), look = 0.32 + 2.6 * back * back * back;
                return float4(sum * (dt * look * bright * 0.050), 0);
            }
            ENDHLSL
        }
    }
}
