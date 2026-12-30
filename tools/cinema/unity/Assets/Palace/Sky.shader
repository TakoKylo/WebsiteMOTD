// The night over the street
Shader "Palace/Sky"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+440" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertSky
            #pragma fragment Frag
            #include "Palace.hlsl"
            struct Out { float4 clip : SV_POSITION; float3 way : TEXCOORD0; };
            Out VertSky(float3 position : POSITION)
            {
                Out o; o.way = position;
                o.clip = mul(unity_MatrixVP, float4(_WorldSpaceCameraPos + position * 5, 1));
                o.clip.z = o.clip.w * 2e-6;     // behind everything, but before the game's own sky
                return o;
            }
            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Soft(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y); }
            float Cloud(float2 p) { float v = 0, a = 0.5; [unroll] for (int k = 0; k < 5; k++) { v += a * Soft(p); p = p * 2.03 + 17.1; a *= 0.5; } return v; }

            float Stars(float2 p, float many)
            {
                float2 cell = floor(p), at = frac(p) - 0.5; float r = Hash(cell + 3.7);
                if (r > many) return 0;
                float2 o = float2(Hash(cell + 11.3), Hash(cell + 27.9)) * 0.7 - 0.35;
                float size = 0.03 + 0.07 * Hash(cell + 5.1) * Hash(cell + 8.8), d = length(at - o), blur = max(fwidth(p.x), 1e-4) * 0.8;
                return saturate((size + blur - d) / blur) * min(1, size / blur) * (0.4 + 0.6 * Hash(cell + 1.9)) * (0.8 + 0.2 * sin(_Time.y * (1.5 + 3 * r / many) + r * 900));
            }

            float4 Frag(Out i) : SV_Target
            {
                float3 d = normalize(i.way); float h = max(0, d.y);
                float3 c = lerp(float3(0.110, 0.058, 0.070), float3(0.020, 0.022, 0.050), 1 - exp(-h * 3.4));
                c = lerp(c, float3(0.007, 0.010, 0.028), smoothstep(0.35, 1, h));
                float2 flat = d.xz / (0.35 + h);
                float cloud = smoothstep(0.42, 0.78, Cloud(flat * 1.3 + float2(_Time.y * 0.004, 0))), clear = 1 - cloud;
                float2 grid = float2(atan2(d.x, d.z) * 24, asin(saturate(h)) * 34);
                c += (Stars(grid, 0.20) + Stars(grid * 2.1 + 40, 0.16) * 0.6) * clear * smoothstep(0.12, 0.45, h) * float3(0.80, 0.86, 1);
                // The moon, not quite full
                static const float3 moon = normalize(float3(-0.52, 0.60, 0.46)); static const float3 mr = normalize(cross(float3(0, 1, 0), moon)), mu = cross(moon, mr);
                float2 m = float2(dot(d, mr), dot(d, mu)) / 0.040; float inside = length(m);
                if (dot(d, moon) > 0)
                {
                    float disc = smoothstep(1.02, 0.98, inside), shade = smoothstep(1.32, 0.86, length(m - float2(0.62, 0.22))), seas = 0.76 + 0.24 * Cloud(m * 2.2 + 5);
                    c = lerp(c, c + float3(0.95, 0.92, 0.82) * seas * (0.03 + shade), disc * (1 - 0.75 * cloud));
                    c += float3(0.60, 0.62, 0.72) * 0.16 * exp(-max(0, inside - 0.9) * 0.55) * (1 - disc);
                }
                // Clouds with the city's light on them from below
                c = lerp(c, lerp(float3(0.105, 0.060, 0.080), float3(0.030, 0.030, 0.052), smoothstep(0, 0.7, h)), cloud * 0.72);
                return float4(c, 1);
            }
            ENDHLSL
        }
    }
}
