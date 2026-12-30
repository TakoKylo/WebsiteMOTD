// What the cinema's shaders share. Written without the render pipeline's own files, only against what it sets.
#ifndef CINEMA_PALACE
#define CINEMA_PALACE

float4x4 unity_ObjectToWorld;
float4x4 unity_MatrixVP;
float3 _WorldSpaceCameraPos;
float4 _Time;

SamplerState sampler_LinearClamp;
SamplerState sampler_LinearRepeat;
SamplerState sampler_TrilinearClamp;

// ---- set by the mod every frame (CinemaShow.cs) ----

float4 _PalaceLevel;            // the hall's house lights (0 to 1), how far the curtain is open, how bright the picture is, whether the mod sets this at all
float4 _PalaceFilmLeft, _PalaceFilmMiddle, _PalaceFilmRight;   // the picture's colour, by thirds of the screen
Texture2D _PalaceScreen;        // what is on the screen
float4 _PalaceFit;              // the picture's size on the screen, for bars at its edges (0.5 to 1), and which way up it is (w: 1 or -1)
Texture2D _PalaceSmall;         // the same, very small

float House() { return _PalaceLevel.w > 0.5 ? _PalaceLevel.x : 1; }

#define SCREEN_Z 46.2
#define SCREEN_HALF float2(12.8, 7.2)
#define SCREEN_MIDDLE float3(0, 9.4, 46.2)
// The balcony: from where on one is up there, and the parapet at its front
#define GALLERY_Y 9.1
#define PARAPET_Z 6.04
#define PARAPET_TOP 10.8

// ---- small things ----

float Luma(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }

/// The game shows colours as they are, up to 1. What is brighter bends into it.
float3 Shown(float3 c)
{
    c = max(c, 0);
    float3 over = max(c - 0.7, 0);
    return min(c, 0.7) + 0.3 * (1 - exp(-over / 0.3));
}

/// Something that shines: very bright colours get whiter in the middle, as a camera sees them
float3 Burning(float3 color, float strength)
{
    float3 c = color * strength;
    float over = max(0, max(c.r, max(c.g, c.b)) - 0.85);
    return Shown(c + over * 0.55 * strength * 0.5);
}

float Noise(float t) { float i = floor(t), f = frac(t); f = f * f * (3 - 2 * f); return lerp(frac(sin(i * 78.233) * 43758.55), frac(sin((i + 1) * 78.233) * 43758.55), f); }

/// How bright a lamp is at this moment: Shine in the builder
float Moment(float kind, float phase)
{
    float t = _Time.y;
    if (kind < 0.5) return 1;
    if (kind < 1.5) { float at = frac(phase - t * 1.15); return 0.28 + 0.9 * smoothstep(0.0, 0.10, at) * smoothstep(0.62, 0.40, at); }      // runs along a row
    if (kind < 2.5) return 0.8 + 0.3 * Noise(t * 21 + phase * 91);
    if (kind < 3.5) return 0.62 + 0.38 * sin(t * (0.9 + 1.7 * phase) + phase * 41);
    if (kind < 4.5) return House();
    if (kind < 5.5) return lerp(0.45, 1, House());
    if (kind < 6.5) return frac(t * 0.72 + phase) < 0.5 ? 1 : 0.12;
    return 0.75 + 0.25 * sin(t * 3.1 + phase * 23) * (0.6 + 0.4 * Noise(t * 5 + phase * 57));
}

// ---- shadows of players: the game's one live light, straight from above ----

float4x4 _MainLightWorldToShadow[5];
float4 _CascadeShadowSplitSpheres0, _CascadeShadowSplitSpheres1, _CascadeShadowSplitSpheres2, _CascadeShadowSplitSpheres3, _CascadeShadowSplitSphereRadii;
float4 _MainLightShadowParams;      // strength, soft, fade by distance
float4 _MainLightShadowmapSize;     // 1/w, 1/h, w, h
Texture2D _MainLightShadowmapTexture;
SamplerComparisonState sampler_LinearClampCompare;

float Shadow(float3 p)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    int cascade = 0;
    #if defined(_MAIN_LIGHT_SHADOWS_CASCADE)
        float3 a = p - _CascadeShadowSplitSpheres0.xyz, b = p - _CascadeShadowSplitSpheres1.xyz, c = p - _CascadeShadowSplitSpheres2.xyz, d = p - _CascadeShadowSplitSpheres3.xyz;
        float4 inside = float4(dot(a, a), dot(b, b), dot(c, c), dot(d, d)) < _CascadeShadowSplitSphereRadii;
        inside.yzw = saturate(inside.yzw - inside.xyz);
        cascade = (int)(4 - dot(inside, float4(4, 3, 2, 1)));
        if (cascade > 3) return 1;
    #endif
    float3 at = mul(_MainLightWorldToShadow[cascade], float4(p, 1)).xyz;
    if (at.z <= 0 || at.z >= 1) return 1;
    float3 away = p - _WorldSpaceCameraPos;
    float fade = saturate(dot(away, away) * _MainLightShadowParams.z + _MainLightShadowParams.w);
    if (fade >= 1) return 1;
    // Four softened samples, turned a little, so that they don't line up with the shadow map
    float2 texel = _MainLightShadowmapSize.xy, a1 = float2(1.35, 0.55) * texel, b1 = float2(-0.55, 1.35) * texel;
    float lit = 0.25 * (_MainLightShadowmapTexture.SampleCmpLevelZero(sampler_LinearClampCompare, at.xy + a1, at.z) + _MainLightShadowmapTexture.SampleCmpLevelZero(sampler_LinearClampCompare, at.xy - a1, at.z)
        + _MainLightShadowmapTexture.SampleCmpLevelZero(sampler_LinearClampCompare, at.xy + b1, at.z) + _MainLightShadowmapTexture.SampleCmpLevelZero(sampler_LinearClampCompare, at.xy - b1, at.z));
    return lerp(1, lerp(lit, 1, fade), _MainLightShadowParams.x);
#else
    return 1;
#endif
}

// ---- light worked out beforehand ----

Texture2D _Light;       // from the house's lamps
Texture2D _Toward;      // where most of it comes from
#if defined(HALL)
Texture2D _Extra;       // from the film by thirds of the screen, and from the lamps that stay on; square roots
#endif
#define LOW_LIGHT float3(1, 0.68, 0.38)

float Bend(float3 n, float3 flatNormal, float3 toward) { return max(0, dot(n, toward) + 0.5) / max(0.15, dot(flatNormal, toward) + 0.5); }

/// n: the normal with its relief, flat: without. "corner", "more": the light kept in the corners
float3 Baked(float3 p, float2 uv, float3 corner, float4 more, float3 n, float3 flatNormal, out float3 toward)
{
    toward = _Toward.Sample(sampler_LinearClamp, uv).rgb * 2 - 1.004;
    float3 light = _Light.Sample(sampler_LinearClamp, uv).rgb * corner * Bend(n, flatNormal, toward);
    #if defined(HALL)
        float4 extra = _Extra.Sample(sampler_LinearClamp, uv) * more;
        extra *= extra;
        float3 screen = normalize(SCREEN_MIDDLE - p);
        light = light * House() + (_PalaceFilmLeft.rgb * extra.x + _PalaceFilmMiddle.rgb * extra.y + _PalaceFilmRight.rgb * extra.z) * Bend(n, flatNormal, screen * 0.8) + LOW_LIGHT * (extra.w * lerp(0.55, 1, House()));
        toward = lerp(screen * 0.8, toward, House());
    #endif
    return light;
}

// ---- reflections ----

TextureCube _Mirror;                // the room, from _RoomFrom (w: its pixels)
float4 _RoomFrom, _RoomMin, _RoomMax;

/// What is seen from p in direction r, blurred by the angle "wide" (radians, across)
float3 Mirror(float3 p, float3 r, float wide)
{
    float3 safe = float3(abs(r.x) < 1e-4 ? 1e-4 : r.x, abs(r.y) < 1e-4 ? 1e-4 : r.y, abs(r.z) < 1e-4 ? 1e-4 : r.z);
    float3 inside = clamp(p, _RoomMin.xyz + 0.01, _RoomMax.xyz - 0.01);
    float3 t = (float3(r.x > 0 ? _RoomMax.x : _RoomMin.x, r.y > 0 ? _RoomMax.y : _RoomMin.y, r.z > 0 ? _RoomMax.z : _RoomMin.z) - inside) / safe;
    float far = max(min(t.x, min(t.y, t.z)), 0.05);
    float3 seen = inside + r * far - _RoomFrom.xyz;
    float level = log2(max(1, wide * far / max(0.3, length(seen)) * (_RoomFrom.w / 1.5708)));
    float3 c = _Mirror.SampleLevel(sampler_TrilinearClamp, seen, level).rgb;
    #if defined(HALL)
        // It was made with the house lights on
        c *= House() + 0.2 * Luma(_PalaceFilmMiddle.rgb);
    #endif
    return c;
}

#if defined(HALL)
/// The film in something shiny: a blur of a few samples around where the mirrored line meets the screen
float3 FilmMirror(float3 p, float3 r, float wide)
{
    if (r.z < 0.02 || p.z > SCREEN_Z - 0.2) return 0;
    // On the balcony the parapet stands before it
    float over = p.y > GALLERY_Y && p.z < PARAPET_Z ? saturate((p.y + r.y / r.z * (PARAPET_Z - p.z) - PARAPET_TOP) / 0.08 + 0.5) : 1;
    if (over <= 0) return 0;
    float t = (SCREEN_Z - p.z) / r.z;
    float2 at = (p.xy + r.xy * t - SCREEN_MIDDLE.xy) / (SCREEN_HALF * 2), blur = max(0.004, wide * t / (SCREEN_HALF * 2) * 0.5);
    float2 edge = saturate((0.5 + blur - abs(at)) / (2 * blur));
    float cover = edge.x * edge.y;
    if (cover <= 0) return 0;
    float3 sum = 0;
    [unroll] for (int k = 0; k < 6; k++) { float2 o; sincos(k * 2.39996, o.x, o.y); o *= sqrt((k + 0.5) / 6) * blur; sum += _PalaceSmall.SampleLevel(sampler_LinearClamp, at + o + 0.5, 0).rgb; }
    return sum / 6 * cover * over;
}
#endif

// ---- the claw machine's pointer ----

float4 _ClawPointer;        // x and z of a thin red light straight down, where it begins, how strong it is

/// Where it falls on something
float3 Pointer(float3 p, float3 n)
{
    float2 d = p.xz - _ClawPointer.xy; float away = length(d), halo = saturate(1 - away / 0.02);
    return float3(1, 0.05, 0.035) * (_ClawPointer.w * step(p.y, _ClawPointer.z) * saturate(n.y * 4 + 0.6) * (1.6 * smoothstep(0.0055, 0.0030, away) + 0.35 * halo * halo));
}

// ---- vertices ----

struct Corner
{
    float3 position : POSITION;
    float3 normal : NORMAL;
    float4 tangent : TANGENT;
    float4 tint : COLOR;        // square root of the colour; gloss / 2
    float2 uv : TEXCOORD0;
    float2 light : TEXCOORD1;
    float4 corner : TEXCOORD2;  // light kept in the corners
    float4 more : TEXCOORD3;    // the same, from the film and from what stays on
};

struct Between
{
    float4 clip : SV_POSITION;
    // centroid: at the edge of something thin the others would run away from it, and sparkle
    centroid float3 world : TEXCOORD0;
    centroid float3 normal : TEXCOORD1;
    float4 tangent : TEXCOORD2;
    float2 uv : TEXCOORD3;
    centroid float2 light : TEXCOORD4;
    centroid float3 corner : TEXCOORD5;
    float4 tint : TEXCOORD6;
    centroid float4 more : TEXCOORD7;
};

// Which of the toys in the claw machine are out of it. The number of each, from 1 on, is kept in its corners.
float _ToysGone[72];

Between Vert(Corner v)
{
    Between o;
    o.world = mul(unity_ObjectToWorld, float4(v.position, 1)).xyz;
    o.clip = mul(unity_MatrixVP, float4(o.world, 1));
    o.normal = mul((float3x3)unity_ObjectToWorld, v.normal);
    o.tangent = float4(mul((float3x3)unity_ObjectToWorld, v.tangent.xyz), v.tangent.w);
    o.uv = v.uv;
    o.light = v.light;
    o.corner = v.corner.rgb;
    o.tint = float4(v.tint.rgb * v.tint.rgb, v.tint.a * 2);
    o.more = v.more;
    if (v.corner.w > 1.5 && _ToysGone[min((uint)(v.corner.w - 1.5), 71)] > 0.5) o.clip = float4(2, 2, 2, 1);
    return o;
}

// ---- depth only, for effects that ask for it ----

float4 FragDepth(Between i) : SV_Target { return 0; }
float4 FragNormal(Between i) : SV_Target { return float4(normalize(i.normal), 0); }

#endif
