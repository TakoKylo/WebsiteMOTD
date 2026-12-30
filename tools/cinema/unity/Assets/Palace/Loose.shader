Shader "Palace/Loose"
{
    Properties
    {
        _Color ("Colour", 2D) = "gray" {}
        _Relief ("Relief", 2D) = "bump" {}
        _Mirror ("Mirror", Cube) = "" {}
        _Scale ("Scale", Float) = 1
        _Smooth ("Smooth", Float) = 1
        _Depth ("Depth", Float) = 1
        _Fine ("Fine", Float) = 1
        _Metal ("Metal", Float) = 0
        _Sheen ("Sheen", Float) = 0
        _RoomFrom ("Room from", Vector) = (0, 0, 0, 512)
        _RoomMin ("Room min", Vector) = (-20, 0, -20, 0)
        _RoomMax ("Room max", Vector) = (20, 10, 20, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertLoose
            #pragma fragment FragLoose
            #pragma shader_feature_local _ PICTURE
            #pragma shader_feature_local _ CRUMBS
            #include "Loose.hlsl"
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertLoose
            #pragma fragment FragLooseDepth
            #pragma shader_feature_local _ CRUMBS
            #include "Loose.hlsl"
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertLoose
            #pragma fragment FragLooseNormal
            #pragma shader_feature_local _ CRUMBS
            #include "Loose.hlsl"
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertLooseShadow
            #pragma fragment FragLooseDepth
            #pragma shader_feature_local _ CRUMBS
            #include "Loose.hlsl"
            ENDHLSL
        }
    }
}
