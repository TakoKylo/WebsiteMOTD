// A small light in the air, from no lamp: the dot and the ray of the claw machine's pointer. Its square has to face the eye.
Shader "Palace/Spark"
{
    Properties
    {
        _SparkColor ("Color, and 0 for a dot, 1 for a ray", Vector) = (1, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+5" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One One, Zero One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertSpark
            #pragma fragment Frag
            #include "Palace.hlsl"
            float4 _SparkColor;
            struct V { float3 position : POSITION; float2 uv : TEXCOORD0; };
            struct F { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; };
            F VertSpark(V v) { F o; o.clip = mul(unity_MatrixVP, mul(unity_ObjectToWorld, float4(v.position, 1))); o.uv = v.uv * 2 - 1; return o; }
            float4 Frag(F i) : SV_Target
            {
                float d = _SparkColor.w < 0.5 ? length(i.uv) : abs(i.uv.x), core = smoothstep(0.42, 0.18, d), halo = saturate(1 - d);
                return float4(Shown(_SparkColor.rgb * (core + halo * halo * 0.3)), 0);
            }
            ENDHLSL
        }
    }
}
