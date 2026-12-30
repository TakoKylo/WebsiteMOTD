// A picture the mod draws dot by dot: on a bulging tube with its lines and its three colours, on a board of lamps, or as it is behind a pane of glass.
Shader "Palace/Display"
{
    Properties
    {
        _Picture ("Picture", 2D) = "black" {}
        _Size ("Dots across and up, kind (0 tube, 1 lamps, 2 glass), strength", Vector) = (240, 180, 0, 1)
        _Mirror ("Mirror", Cube) = "" {}
        _RoomFrom ("Room from", Vector) = (0, 0, 0, 512)
        _RoomMin ("Room min", Vector) = (-20, 0, -20, 0)
        _RoomMax ("Room max", Vector) = (20, 10, 20, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+5" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Palace.hlsl"
            Texture2D _Picture; float4 _Size;
            struct V { float3 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct F { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; };
            F Vert(V v) { F o; o.world = mul(unity_ObjectToWorld, float4(v.position, 1)).xyz; o.clip = mul(unity_MatrixVP, float4(o.world, 1)); o.uv = v.uv; o.normal = mul((float3x3)unity_ObjectToWorld, v.normal); return o; }

            /// Sharp dots whose edges are one pixel of the screen wide; from far away, their average
            float3 Dots(float2 uv) { float2 p = uv * _Size.xy, w = max(fwidth(p), 1e-4), e = floor(p + 0.5); return _Picture.SampleGrad(sampler_TrilinearClamp, (e + clamp((p - e) / min(w, 1), -0.5, 0.5)) / _Size.xy, ddx(uv), ddy(uv)).rgb; }

            float4 Frag(F i) : SV_Target
            {
                float3 view = normalize(_WorldSpaceCameraPos - i.world), n = normalize(i.normal); n = dot(n, view) < 0 ? -n : n;
                float2 c = i.uv * 2 - 1; float3 color; float edge = 1;
                if (_Size.z < 0.5)
                {
                    c *= 1 + float2(c.y * c.y, c.x * c.x) * float2(0.030, 0.042); float2 uv = c * 0.5 + 0.5, over = smoothstep(1.0, 0.985, abs(c)); edge = over.x * over.y;
                    float2 p = uv * _Size.xy, w = fwidth(p); float near = saturate(1.2 - w.y * 1.6);
                    color = Dots(uv); float3 soft = 0; [unroll] for (int k = 0; k < 6; k++) { float2 o; sincos(k * 1.0472, o.x, o.y); soft += _Picture.SampleLevel(sampler_LinearClamp, uv + o * 2.1 / _Size.xy, 0).rgb; } color = color * 0.96 + soft / 6 * 0.24;
                    float lines = 0.5 + 0.5 * cos((p.y - 0.5) * 6.28318); color *= lerp(1, lerp(0.62, 1.22, lines), near);
                    float3 three = 0.5 + 0.5 * cos((p.x * 2 + float3(0, 0.3333, 0.6667)) * 6.28318); color *= lerp(1, lerp(0.72, 1.28, three), saturate(1.2 - w.x * 3.2));
                    n = normalize(n + cross(n, float3(0, 1, 0)) * c.x * 0.10 + float3(0, c.y * 0.08, 0)); color *= 1 - 0.28 * dot(c, c) * 0.5; color += float3(0.003, 0.0035, 0.005);
                }
                else if (_Size.z > 1.5) color = _Picture.Sample(sampler_TrilinearClamp, i.uv).rgb;
                else
                {
                    float2 p = i.uv * _Size.xy, w = fwidth(p), d = frac(p) - 0.5; float3 lamp = _Picture.Load(int3(clamp(int2(p), 0, int2(_Size.xy) - 1), 0)).rgb; float r = length(d), on = smoothstep(0.47, 0.36, r), far = saturate(max(w.x, w.y) * 1.8 - 0.35);
                    color = lerp(lamp * on * 1.35 + 0.016 * on, _Picture.Sample(sampler_TrilinearClamp, i.uv).rgb * 0.72, far);
                }
                float k0 = 1 - saturate(dot(n, view)), k1 = k0 * k0, mirror = 0.04 + 0.96 * k1 * k1 * k0;
                return float4(Burning(color * edge, _Size.w) + Shown(Mirror(i.world, reflect(-view, n), 0.02) * mirror * 0.8), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment FragDepth
            #include "Palace.hlsl"
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment FragNormal
            #include "Palace.hlsl"
            ENDHLSL
        }
    }
}
