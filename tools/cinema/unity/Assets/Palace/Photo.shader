// The photo booth's pictures. First pass: what is behind and before people while they are photographed, a square that fills
// the camera. Second pass: how the mod puts a strip together, square by square on a canvas (CinemaCanvas.cs).
Shader "Palace/Photo"
{
    Properties
    {
        _Picture ("Picture", 2D) = "white" {}
        _Part ("Part of it: from, how wide and high", Vector) = (0, 0, 1, 1)
        _Tint ("Tint", Vector) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-60" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        HLSLINCLUDE
        #pragma target 4.5
        #include "Palace.hlsl"
        Texture2D _Picture;
        float4 _Part, _Tint;
        struct In { float3 position : POSITION; float2 uv : TEXCOORD0; };
        struct Out { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float2 own : TEXCOORD1; };
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex VertPhoto
            #pragma fragment Frag
            Out VertPhoto(In v) { Out o; o.clip = mul(unity_MatrixVP, mul(unity_ObjectToWorld, float4(v.position, 1))); o.uv = _Part.xy + v.uv * _Part.zw; o.own = v.uv; return o; }
            float4 Frag(Out i) : SV_Target { return _Picture.Sample(sampler_LinearClamp, i.uv) * _Tint; }
            ENDHLSL
        }
        Pass
        {
            ZTest Always
            HLSLPROGRAM
            #pragma vertex VertCanvas
            #pragma fragment Frag
            float4 _Canvas;     // how wide and high it is
            float4 _Rect;       // where on it: from the left and from the top, how wide and high
            float4 _Tone;       // 0 a picture, 1 letters, 2 plain, 3 a photo; its colours gone (0 to 1); brown instead (0 to 1); how round its corners are
            float4 _Seed;
            Out VertCanvas(In v)
            {
                // The canvas is a texture: its first row is the lowest
                Out o; float2 at = float2(_Rect.x + v.uv.x * _Rect.z, _Rect.y + (1 - v.uv.y) * _Rect.w) / _Canvas.xy; o.clip = float4(at * 2 - 1, 0.5, 1); o.uv = _Part.xy + v.uv * _Part.zw; o.own = v.uv; return o;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7)) + _Seed.x * 17.3) * 43758.5453); }
            float4 Frag(Out i) : SV_Target
            {
                float4 seen = _Picture.Sample(sampler_TrilinearClamp, i.uv), c = seen * _Tint;
                if (_Tone.x > 0.5 && _Tone.x < 1.5) { float d = (seen.r - 0.5) / max(1e-4, fwidth(seen.r)); c = float4(_Tint.rgb, _Tint.a * saturate(d + 0.5)); }
                else if (_Tone.x > 1.5 && _Tone.x < 2.5) c = _Tint;
                if (_Tone.x > 2.5)
                {
                    // As paper keeps it: without its colours, or in browns; a little darker to its corners, and never quite even
                    float grey = pow(max(0, Luma(c.rgb)), 1 / 2.2); float3 flat = pow(saturate((grey - 0.5) * 1.10 + 0.51), 2.2), brown = pow(lerp(float3(0.150, 0.090, 0.040), float3(0.970, 0.905, 0.775), saturate((grey - 0.5) * 1.06 + 0.5)), 2.2);
                    c.rgb = lerp(lerp(c.rgb, flat, _Tone.y), brown, _Tone.z); float2 away = i.own - 0.5; c.rgb *= 1.03 - 0.62 * dot(away, away); c.rgb *= 1 + (Hash(floor(i.own * _Rect.zw)) - 0.5) * 0.045;
                }
                if (_Tone.w > 0) { float2 p = abs(i.own - 0.5) * _Rect.zw - _Rect.zw * 0.5 + _Tone.w; float d = length(max(p, 0)) + min(max(p.x, p.y), 0) - _Tone.w; c.a *= saturate(0.5 - d); }
                return c;
            }
            ENDHLSL
        }
    }
}
