// Everything solid: one picture for colour (alpha: how smooth), one for relief (blue: how open), dirt over both outside.
#include "Palace.hlsl"

Texture2D _Color; SamplerState sampler_Color;
Texture2D _Relief; SamplerState sampler_Relief;
Texture2D _Marks; SamplerState sampler_Marks;
float _Scale;           // what to multiply the picture by to get the tint as its average
float _Smooth;
float _Depth;           // of the relief
float _Fine;            // how often the relief repeats for each repeat of the colour
float _Metal;
float _Sheen;           // velvet, carpet: bright where you look along it
float _Grime;
float4 _Balance;        // of the light's colours, as eyes or a camera get used to them
#if defined(PAINTED)
Texture2D _Letters; SamplerState sampler_Letters;
#endif

float4 Frag(Between i) : SV_Target
{
    float3 flat = normalize(i.normal), view = normalize(_WorldSpaceCameraPos - i.world);
    float3 tint = i.tint.rgb;
    float gloss = i.tint.a, alpha = 1, behind = 0;

    #if defined(PAINTED)
        // Letters as distances to their edge (0.5). The tint's alpha is where to cut: lower is fatter.
        float distance = _Letters.Sample(sampler_Letters, i.uv).r;
        alpha = saturate((distance - i.tint.a) / max(1e-4, fwidth(distance)) + 0.5);
        float4 color = float4(1, 1, 1, 0.45); float3 relief = float3(0.502, 0.502, 1); gloss = 1;
    #else
        float4 color = _Color.Sample(sampler_Color, i.uv);
        float3 relief = _Relief.Sample(sampler_Relief, i.uv * _Fine).rgb;
    #endif
    #if defined(PICTURE)
        behind = step(i.tint.a, 0.02);      // without gloss: a lamp of its own behind it
        gloss = 1; color.a = 0.5;
    #endif

    float2 slope = (relief.xy * 2 - 1.004) * _Depth;
    float3 albedo = color.rgb * _Scale * tint;
    float smooth = saturate(color.a * _Smooth * gloss);

    #if defined(STREET)
        // Dirt in two sizes that never line up, and rain that has not dried everywhere
        float2 place = abs(flat.y) > 0.5 ? i.world.xz : float2(i.world.x + i.world.z, i.world.y);
        float3 fine = _Marks.Sample(sampler_Marks, place / 2.9).rgb, wide = _Marks.Sample(sampler_Marks, place.yx / 9.7 + 0.37).rgb;
        float dirt = saturate(fine.g * 0.55 + wide.b * 0.75 - 0.35) * _Grime;
        albedo = lerp(albedo, albedo * float3(0.70, 0.68, 0.66), dirt);
        #if defined(WET)
            float up = saturate(flat.y * 8 - 7), damp = smoothstep(0.25, 0.75, wide.g * 0.6 + wide.b * 0.6), pool = smoothstep(0.50, 0.60, wide.b * 0.62 + fine.b * 0.18 + wide.r * 0.3) * up;
            albedo *= lerp(0.80, 0.52, max(damp * 0.6, pool));
            smooth = lerp(saturate(smooth + 0.16 + 0.22 * damp), 0.985, pool);
            slope *= 1 - 0.97 * pool;
        #endif
    #endif

    float3 t = normalize(i.tangent.xyz), b = cross(flat, t) * i.tangent.w;
    float3 n = normalize(t * slope.x + b * slope.y + flat * sqrt(max(0.05, 1 - dot(slope, slope))));

    float3 toward;
    float3 light = Baked(i.world, i.light, i.corner, i.more, n, flat, toward);
    float open = lerp(1, relief.b, 0.85);
    light *= open * _Balance.rgb;
    float down = saturate(flat.y * 4 - 1);
    [branch] if (down > 0) light *= lerp(1, Shadow(i.world), 0.55 * down);
    if (behind > 0.5) return float4(Shown(albedo * 1.12), 1);

    float nv = saturate(dot(n, view)), rough = 1 - smooth, a = max(0.015, rough * rough), k = 1 - nv, k2 = k * k, k5 = k2 * k2 * k;
    float3 f0 = lerp(float3(0.04, 0.04, 0.04), albedo, _Metal);
    float3 mirror = (f0 + (max(smooth.xxx, f0) - f0) * k5) * open;
    float reached = saturate(Luma(light) * lerp(2.2, 3.2, _Metal) + 0.04);       // what no light gets to mirrors little
    float3 r = reflect(-view, n);
    r = normalize(r + flat * max(0, -dot(r, flat)) * 1.02);
    float3 shine = Mirror(i.world + flat * 0.02, r, a * 2.2) * reached * _Balance.rgb;
    #if defined(HALL)
        [branch] if (smooth > 0.42) shine += FilmMirror(i.world, r, a * 1.4 + 0.015) * _PalaceLevel.z * saturate(smooth * 2 - 0.8);
    #endif
    // The lamps' light itself, from where most of it comes
    float3 l = normalize(toward + flat * 0.05);
    float nh = saturate(dot(n, normalize(l + view))), under = nh * nh * (a * a - 1) + 1;
    shine += light * (length(toward) * min(6, a * a / (under * under)) * 0.25);

    float3 seen = albedo * light * (1 - _Metal) * (1 - Luma(mirror)) + shine * mirror;
    // A brass rail in even light is not black: it mirrors the light it stands in
    seen += albedo * light * (_Metal * 0.22);
    seen += light * tint * (_Sheen * k2 * k * 1.4);
    #if !defined(STREET) && !defined(HALL)
        seen += Pointer(i.world, flat);
    #endif
    return float4(Shown(seen), alpha);
}
