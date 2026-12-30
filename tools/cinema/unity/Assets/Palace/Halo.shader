// The soft shine around a lamp: a card that always looks at you. The game itself has no bloom.
Shader "Palace/Halo"
{
    // The mod makes some of them brighter and darker
    Properties { _More ("More", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One One, Zero One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertHalo
            #pragma fragment Frag
            #include "Palace.hlsl"
            float _More;
            struct Out { float4 clip : SV_POSITION; float2 at : TEXCOORD0; float3 color : TEXCOORD1; };
            Out VertHalo(Corner v)
            {
                Out o;
                float3 p = mul(unity_ObjectToWorld, float4(v.position, 1)).xyz, n = mul((float3x3)unity_ObjectToWorld, v.normal), to = _WorldSpaceCameraPos - p;
                float away = length(to), radius = v.corner.x, strength = v.corner.z;
                float3 d = to / max(1e-3, away), right = normalize(cross(float3(0, 1, 0), d) + float3(1e-5, 0, 0)), up = cross(d, right);
                // Nearer to you by its size, so that the wall behind it does not cut it, and smaller for that
                float shift = min(radius * 0.9, away * 0.5);
                p += d * shift; radius *= 1 - shift / max(1e-3, away);
                strength *= Moment(round(v.tint.a * 255), v.corner.y);
                // Lamps on a wall don't shine backwards. Very near, a card in your face would only be a blot.
                if (dot(n, n) > 0.1) strength *= smoothstep(-0.05, 0.35, dot(normalize(n), d));
                strength *= smoothstep(0.15, 1.2, away) * _More;
                o.at = v.uv;
                o.clip = strength < 0.002 ? float4(2, 2, 2, 1) : mul(unity_MatrixVP, float4(p + (right * v.uv.x + up * v.uv.y) * radius, 1));
                o.color = v.tint.rgb * v.tint.rgb * strength;
                return o;
            }
            float4 Frag(Out i) : SV_Target
            {
                float r = saturate(1 - length(i.at)), soft = r * r;
                return float4(i.color * (soft * soft * 1.3 + soft * 0.35), 0);
            }
            ENDHLSL
        }
    }
}
