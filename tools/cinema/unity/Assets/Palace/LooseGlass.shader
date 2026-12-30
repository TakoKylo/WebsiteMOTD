Shader "Palace/LooseGlass"
{
    Properties
    {
        _Mirror ("Mirror", Cube) = "" {}
        _RoomFrom ("Room from", Vector) = (0, 0, 0, 512)
        _RoomMin ("Room min", Vector) = (-20, 0, -20, 0)
        _RoomMax ("Room max", Vector) = (20, 10, 20, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertLoose
            #pragma fragment Frag
            #include "Loose.hlsl"
            float4 Frag(Loose i) : SV_Target
            {
                float3 view = normalize(_WorldSpaceCameraPos - i.world), n = normalize(i.normal); n = dot(n, view) < 0 ? -n : n;
                float nv = dot(n, view), k = 1 - nv, k2 = k * k, mirror = 0.05 + 0.95 * k2 * k2 * k, body = saturate(i.tint.a - 1);
                float3 light = max(float3(dot(_LooseR.xyz, n) + _LooseR.w, dot(_LooseG.xyz, n) + _LooseG.w, dot(_LooseB.xyz, n) + _LooseB.w), 0);
                float3 color = Shown(Mirror(i.world, reflect(-view, n), 0.006) * mirror * _LooseMirror.rgb) + Shown(i.tint.rgb * light) * body;
                return float4(color, saturate(mirror * 0.9 + 0.03 + body));
            }
            ENDHLSL
        }
    }
}
