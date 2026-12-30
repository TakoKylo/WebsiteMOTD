// Lamps, tubes, bulbs, lit panes: what shines by itself
Shader "Palace/Glow"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+5" }
        HLSLINCLUDE
        #pragma target 4.5
        #include "Palace.hlsl"
        struct Out { float4 clip : SV_POSITION; float3 color : TEXCOORD0; float3 normal : TEXCOORD1; float3 world : TEXCOORD2; };
        Out VertGlow(Corner v)
        {
            Out o;
            o.world = mul(unity_ObjectToWorld, float4(v.position, 1)).xyz;
            o.clip = mul(unity_MatrixVP, float4(o.world, 1));
            o.normal = mul((float3x3)unity_ObjectToWorld, v.normal);
            float kind = round(v.tint.a * 255);
            o.color = Burning(v.tint.rgb * v.tint.rgb, v.uv.y * Moment(kind, v.uv.x));
            return o;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex VertGlow
            #pragma fragment Frag
            float4 Frag(Out i) : SV_Target
            {
                // A little darker towards its edge, so that a ball looks round
                float nv = saturate(dot(normalize(i.normal), normalize(_WorldSpaceCameraPos - i.world)));
                return float4(i.color * (0.72 + 0.28 * sqrt(nv)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex VertGlow
            #pragma fragment Frag
            float4 Frag(Out i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex VertGlow
            #pragma fragment Frag
            float4 Frag(Out i) : SV_Target { return float4(normalize(i.normal), 0); }
            ENDHLSL
        }
    }
}
