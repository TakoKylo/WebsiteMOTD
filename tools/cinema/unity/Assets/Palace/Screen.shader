// The screen: the film, bars around it if it has another shape, or one of the house's slides
Shader "Palace/Screen"
{
    Properties { _Slides ("Slides", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        HLSLINCLUDE
        #pragma target 4.5
        #include "Palace.hlsl"
        struct In { float3 position : POSITION; float2 uv : TEXCOORD0; };
        struct Out { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; };
        Out VertScreen(In v) { Out o; o.clip = mul(unity_MatrixVP, float4(mul(unity_ObjectToWorld, float4(v.position, 1)).xyz, 1)); o.uv = v.uv; return o; }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex VertScreen
            #pragma fragment Frag
            Texture2D _Slides; SamplerState sampler_Slides;
            float4 _PalaceShow;             // how bright: the film, the slides; which slide now, and the one before
            float4 _PalaceTurn;             // x: from the slide before (0) to the one now (1); yz: the picture's pixels

            float3 Film(float2 at, float2 dx, float2 dy)
            {
                // The browser's picture has no smaller copies of itself: far away, several samples for each pixel
                float2 px = _PalaceTurn.yz, size = max(abs(dx), abs(dy));
                int2 n = clamp((int2)ceil(size * px * 0.75), 1, 4);
                float3 sum = 0;
                [loop] for (int y = 0; y < n.y; y++) [loop] for (int x = 0; x < n.x; x++)
                {
                    float2 o = (float2(x, y) + 0.5) / n - 0.5, q = saturate(at + dx * o.x + dy * o.y);
                    sum += _PalaceScreen.SampleLevel(sampler_LinearClamp, _PalaceFit.w < 0 ? float2(q.x, 1 - q.y) : q, 0).rgb;
                }
                return sum / (n.x * n.y);
            }
            float3 Slide(float2 uv, float2 dx, float2 dy, float number) { float2 cell = float2(fmod(number, 2), 1 - floor(number / 2)); return _Slides.SampleGrad(sampler_Slides, (clamp(uv, 0.002, 0.998) + cell) / 2, dx / 2, dy / 2).rgb; }

            float4 Frag(Out i) : SV_Target
            {
                // How fast things change from pixel to pixel: before any branch, or it is nonsense at the edges
                float3 c = 0;
                float2 dx = ddx(i.uv), dy = ddy(i.uv), at = (i.uv - 0.5) / max(0.05, _PalaceFit.xy) + 0.5, fx = dx / max(0.05, _PalaceFit.xy), fy = dy / max(0.05, _PalaceFit.xy);
                [branch] if (_PalaceShow.x > 0.001)
                {
                    float2 edge = saturate((0.5 - abs(at - 0.5)) / max(1e-6, max(abs(fx), abs(fy))) + 1);
                    c += Film(at, fx, fy) * (_PalaceShow.x * edge.x * edge.y);
                }
                [branch] if (_PalaceShow.y > 0.001) c += lerp(Slide(i.uv, dx, dy, _PalaceShow.w), Slide(i.uv, dx, dy, _PalaceShow.z), saturate(_PalaceTurn.x)) * _PalaceShow.y;
                float2 d = i.uv - 0.5;
                // White cloth: never quite black in a lit room
                c = c * (1 - 0.16 * dot(d, d)) + float3(0.014, 0.012, 0.010) * House();
                return float4(c, 1);
            }
            ENDHLSL
        }
        Pass { Tags { "LightMode" = "DepthOnly" } ColorMask R HLSLPROGRAM
            #pragma vertex VertScreen
            #pragma fragment Frag
            float4 Frag(Out i) : SV_Target { return 0; }
            ENDHLSL }
        Pass { Tags { "LightMode" = "DepthNormals" } HLSLPROGRAM
            #pragma vertex VertScreen
            #pragma fragment Frag
            float4 Frag(Out i) : SV_Target { return float4(0, 0, -1, 0); }
            ENDHLSL }
    }
}
