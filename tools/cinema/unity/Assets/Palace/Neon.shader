// Letters of neon: white hot along the middle, in colour at the edge, and a glow around them
Shader "Palace/Neon"
{
    Properties { _Letters ("Letters", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-30" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertNeon
            #pragma fragment Frag
            #include "Palace.hlsl"
            Texture2D _Letters; SamplerState sampler_Letters;
            struct Out { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float4 color : TEXCOORD1; };
            Out VertNeon(Corner v)
            {
                Out o;
                o.clip = mul(unity_MatrixVP, float4(mul(unity_ObjectToWorld, float4(v.position, 1)).xyz, 1));
                o.uv = v.uv;
                o.color = float4(v.tint.rgb * v.tint.rgb, Moment(round(v.tint.a * 255), v.uv.x));
                return o;
            }
            float4 Frag(Out i) : SV_Target
            {
                float d = _Letters.Sample(sampler_Letters, i.uv).r, w = max(1e-4, fwidth(d));
                float cover = saturate((d - 0.5) / w + 0.5), core = smoothstep(0.5, 0.86, d);
                float3 tube = Burning(i.color.rgb, (1.35 + 0.9 * core) * i.color.a), glow = i.color.rgb * (0.55 * pow(saturate(d * 2), 2.6) * (1 - cover) * i.color.a);
                return float4(tube * cover + glow, cover);
            }
            ENDHLSL
        }
    }
}
