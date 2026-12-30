Shader "Palace/Letters"
{
    Properties
    {
        _Letters ("Letters", 2D) = "black" {}
        _Marks ("Marks", 2D) = "gray" {}
        _Mirror ("Mirror", Cube) = "" {}
        _Light ("Light", 2D) = "white" {}
        _Toward ("Toward", 2D) = "gray" {}
        _Extra ("Extra", 2D) = "black" {}
        _Scale ("Scale", Float) = 1
        _Smooth ("Smooth", Float) = 1
        _Depth ("Depth", Float) = 0
        _Fine ("Fine", Float) = 1
        _Metal ("Metal", Float) = 0
        _Sheen ("Sheen", Float) = 0
        _Grime ("Grime", Float) = 0
        _Balance ("Balance", Vector) = (1, 1, 1, 1)
        _RoomFrom ("Room from", Vector) = (0, 0, 0, 512)
        _RoomMin ("Room min", Vector) = (-20, 0, -20, 0)
        _RoomMax ("Room max", Vector) = (20, 10, 20, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma shader_feature_local _ HALL STREET
            #define PAINTED
            #include "Surface.hlsl"
            ENDHLSL
        }
    }
}
