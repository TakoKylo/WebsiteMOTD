// The curtain: the model has it shut, this bunches it up at the side it belongs to (CurtainZ, CurtainHalf and Folds in Hall.cs)
Shader "Palace/Curtain"
{
    Properties
    {
        _Color ("Colour", 2D) = "gray" {}
        _Relief ("Relief", 2D) = "bump" {}
        _Marks ("Marks", 2D) = "gray" {}
        _Mirror ("Mirror", Cube) = "" {}
        _Light ("Light", 2D) = "white" {}
        _Toward ("Toward", 2D) = "gray" {}
        _Extra ("Extra", 2D) = "black" {}
        _Scale ("Scale", Float) = 1
        _Smooth ("Smooth", Float) = 1
        _Depth ("Depth", Float) = 1
        _Fine ("Fine", Float) = 1
        _Metal ("Metal", Float) = 0
        _Sheen ("Sheen", Float) = 0
        _Grime ("Grime", Float) = 0
        _Balance ("Balance", Vector) = (1, 1, 1, 1)
        _Side ("Side", Float) = 1
        _RoomFrom ("Room from", Vector) = (0, 0, 0, 512)
        _RoomMin ("Room min", Vector) = (-20, 0, -20, 0)
        _RoomMax ("Room max", Vector) = (20, 10, 20, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #pragma target 4.5
        #define HALL
        #include "Surface.hlsl"
        float _Side;
        #define FOLDS (22 * 6.2831853)
        #define SHUT 15.2
        #define BUNCHED 1.95

        Between VertCurtain(Corner v)
        {
            Between o = Vert(v);
            float3 p = v.position;
            float u = abs(p.x) / SHUT, high = saturate((p.y - 0.83) / 17.3), low = 1 - high;
            // Pulled from the top: below it comes after, and swings a little when it stops
            float open = saturate(_PalaceLevel.y * (1 + 0.10 * low) - 0.10 * low * (1 - _PalaceLevel.y));
            open = open * open * (3 - 2 * open);
            float moving = 4 * _PalaceLevel.y * (1 - _PalaceLevel.y), wide = lerp(SHUT, BUNCHED, open), amp = lerp(0.17, 0.27, open) * (0.86 + 0.14 * low);
            float phase = u * FOLDS + 0.6 * sin(u * 9 + p.y * 0.21) * low;
            p.x = _Side * (lerp(0, 13.1, open) + u * wide);
            p.z = 45.4 + amp * sin(phase) + 0.035 * sin(u * 13 + p.y * 0.5 + _Time.y * 0.35) + moving * 0.10 * low * sin(u * 21 - _Time.y * 2.3);
            float3 n = normalize(float3(amp * cos(phase) * FOLDS / wide * _Side, 0, -1));
            o.world = p; o.normal = n; o.tangent = float4(0, 1, 0, _Side);
            o.clip = mul(unity_MatrixVP, float4(p, 1));
            return o;
        }

        float4 FragCurtain(Between i) : SV_Target
        {
            // Deep in a fold less light arrives
            float deep = saturate((i.world.z - 45.4) / 0.30 * 0.5 + 0.5);
            float4 c = Frag(i);
            return float4(c.rgb * lerp(1, 0.30, deep * deep), 1);
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex VertCurtain
            #pragma fragment FragCurtain
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex VertCurtain
            #pragma fragment FragDepth
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex VertCurtain
            #pragma fragment FragNormal
            ENDHLSL
        }
    }
}
