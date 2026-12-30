// A puddle on the floor, or a wet spot on a wall: grows, shines, dries.
Shader "Palace/Stain"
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
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-40" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Palace.hlsl"
            float4 _LooseR, _LooseG, _LooseB, _LooseMirror;
            float4 _StainColor;     // and how much of the floor it hides
            float4 _StainShape;     // how far it has spread (0 to 1), how wet it still is (1 to 0), a number of its own
            struct V { float3 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct F { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; };
            F Vert(V v) { F o; o.world = mul(unity_ObjectToWorld, float4(v.position, 1)).xyz; o.clip = mul(unity_MatrixVP, float4(o.world, 1)); o.uv = v.uv; o.normal = normalize(mul((float3x3)unity_ObjectToWorld, v.normal)); return o; }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7)) + _StainShape.z * 17.3) * 43758.5453); }

            /// How deep it is here: a lump in the middle, arms, and drops around
            float Deep(float2 p)
            {
                float a = atan2(p.y, p.x), l = length(p), s = _StainShape.z * 6.28; float r = 0.56 + 0.10 * sin(a * 3 + s) + 0.07 * sin(a * 5 - s * 2) + 0.045 * sin(a * 9 + s * 3);
                float d = (r - l) * 2.4;
                [unroll] for (int k = 0; k < 7; k++) { float w = k * 0.8976 + Hash(float2(k, 1)) * 0.7, q = 0.66 + 0.26 * Hash(float2(k, 2)), z = 0.035 + 0.065 * Hash(float2(k, 3)); d = max(d, (z - length(p - q * float2(cos(w), sin(w)))) * 6); }
                return d;
            }
            float4 Frag(F i) : SV_Target
            {
                float2 p = (i.uv * 2 - 1) / max(0.05, _StainShape.x); float d = Deep(p), cover = saturate(d / max(0.02, fwidth(d) * 1.2)); clip(cover - 0.004);
                float e = 0.02; float2 slope = float2(Deep(p + float2(e, 0)) - Deep(p - float2(e, 0)), Deep(p + float2(0, e)) - Deep(p - float2(0, e))) / (2 * e) * saturate(1 - d * 4) * 0.22;
                float3 flat = normalize(i.normal), t = abs(flat.y) > 0.9 ? float3(1, 0, 0) : normalize(cross(float3(0, 1, 0), flat)), b = cross(flat, t), n = normalize(flat - (t * slope.x + b * slope.y)), view = normalize(_WorldSpaceCameraPos - i.world);
                float k0 = 1 - saturate(dot(n, view)), k1 = k0 * k0, wet = _StainShape.y, mirror = (0.03 + 0.97 * k1 * k1 * k0) * wet; float hide = _StainColor.a * lerp(0.55, 1, saturate(d * 3)) * lerp(0.35, 1, wet) * cover;
                float3 light = max(float3(dot(_LooseR.xyz, n) + _LooseR.w, dot(_LooseG.xyz, n) + _LooseG.w, dot(_LooseB.xyz, n) + _LooseB.w), 0);
                return float4(Shown(_StainColor.rgb * light) * hide + Shown(Mirror(i.world, reflect(-view, n), 0.01) * mirror * _LooseMirror.rgb) * cover, saturate(hide + mirror * 0.6 * cover));
            }
            ENDHLSL
        }
    }
}
