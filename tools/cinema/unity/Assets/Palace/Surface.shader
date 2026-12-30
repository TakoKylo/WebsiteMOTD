Shader "Palace/Surface"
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
        _RoomFrom ("Room from", Vector) = (0, 0, 0, 512)
        _RoomMin ("Room min", Vector) = (-20, 0, -20, 0)
        _RoomMax ("Room max", Vector) = (20, 10, 20, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma shader_feature_local _ PICTURE
            #pragma shader_feature_local _ HALL STREET
            #pragma shader_feature_local _ WET
            #include "Surface.hlsl"
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment FragDepth
            #include "Palace.hlsl"
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment FragNormal
            #include "Palace.hlsl"
            ENDHLSL
        }
    }
}
