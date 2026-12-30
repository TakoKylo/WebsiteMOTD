// A searchlight's beam: soft at its sides, fading on its way up
Shader "Palace/Shaft"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-40" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One One, Zero One
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertShaft
            #pragma fragment Frag
            #include "Palace.hlsl"
            struct In { float3 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Out { float4 clip : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float up : TEXCOORD2; };
            Out VertShaft(In v) { Out o; o.world = mul(unity_ObjectToWorld, float4(v.position, 1)).xyz; o.normal = mul((float3x3)unity_ObjectToWorld, v.normal); o.up = v.uv.y; o.clip = mul(unity_MatrixVP, float4(o.world, 1)); return o; }
            float4 Frag(Out i) : SV_Target
            {
                float nv = saturate(dot(normalize(i.normal), normalize(_WorldSpaceCameraPos - i.world)));
                float fade = (1 - i.up) * (1 - i.up);
                return float4(float3(0.62, 0.74, 1) * (nv * nv * nv * (0.30 * exp(-i.up * 5) + 0.115 * fade)), 0);
            }
            ENDHLSL
        }
    }
}
