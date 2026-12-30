Shader "Palace/Glass"
{
    Properties
    {
        _Mirror ("Mirror", Cube) = "" {}
        _Marks ("Marks", 2D) = "gray" {}
        _RoomFrom ("Room from", Vector) = (0, 0, 0, 512)
        _RoomMin ("Room min", Vector) = (-20, 0, -20, 0)
        _RoomMax ("Room max", Vector) = (20, 10, 20, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ HALL STREET
            #include "Palace.hlsl"
            Texture2D _Marks; SamplerState sampler_Marks;
            float4 Frag(Between i) : SV_Target
            {
                float3 view = normalize(_WorldSpaceCameraPos - i.world), n = normalize(i.normal);
                n = dot(n, view) < 0 ? -n : n;
                float nv = dot(n, view), k = 1 - nv, k2 = k * k, mirror = 0.05 + 0.95 * k2 * k2 * k;
                float2 place = abs(n.y) > 0.5 ? i.world.xz : float2(i.world.x + i.world.z, i.world.y);
                float dust = _Marks.Sample(sampler_Marks, place / 2.3).g;
                // More than 1: glass with a colour in it, as much of it as goes over 1
                float body = saturate(i.tint.a - 1);
                float3 color = Shown(Mirror(i.world, reflect(-view, n), 0.006) * mirror) + dust * 0.006 + Shown(i.tint.rgb * i.corner) * body;
                return float4(color, saturate(mirror * 0.9 + 0.03 + dust * 0.03 + body));
            }
            ENDHLSL
        }
    }
}
