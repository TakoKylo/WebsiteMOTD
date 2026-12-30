// What is carried, thrown and played with. It is nowhere for long, so its light is not in its corners (there is only how
// open they lie) but comes as numbers from the mod (CinemaProps.cs), for each thing.
#include "Palace.hlsl"

Texture2D _Color; SamplerState sampler_Color;
Texture2D _Relief; SamplerState sampler_Relief;
float _Scale, _Smooth, _Depth, _Fine, _Metal, _Sheen;

float4 _LooseR, _LooseG, _LooseB;   // a surface facing n gets dot(xyz, n) + w of each colour
float4 _LooseMirror;                // how bright the room is in something shiny
float4 _LooseHeld;                  // held in front of one's own eyes: 1, how much narrower that is seen, how much nearer it counts
float4 _LooseBites[4];              // where teeth have been: places in the thing, and how wide (0: nobody has bitten)
float4 _LooseInside;                // what it looks like there

#if defined(CRUMBS)
struct Crumb { float3 at; float size; float4 turn; float4 r, g, b; float4 tint; };
StructuredBuffer<Crumb> _Crumbs;
int _CrumbsFrom;
float3 Turned(float3 v, float4 q) { return v + 2 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }
#endif

struct Loose
{
    float4 clip : SV_POSITION;
    centroid float3 world : TEXCOORD0;
    centroid float3 normal : TEXCOORD1;
    float4 tangent : TEXCOORD2;
    float2 uv : TEXCOORD3;
    float3 own : TEXCOORD4;
    centroid float3 open : TEXCOORD5;
    float4 tint : TEXCOORD6;
    #if defined(CRUMBS)
    nointerpolation uint which : TEXCOORD7;
    #endif
};

float4 Held(float4 clip)
{
    if (_LooseHeld.x < 0.5) return clip;
    clip.xy *= _LooseHeld.y; clip.z = lerp(clip.z, clip.w, _LooseHeld.z);       // near is 1 in depth
    return clip;
}

Loose VertLoose(Corner v, uint id : SV_InstanceID)
{
    Loose o;
    #if defined(CRUMBS)
        Crumb c = _Crumbs[_CrumbsFrom + id];
        o.world = c.at + Turned(v.position * c.size, c.turn); o.normal = Turned(v.normal, c.turn); o.tangent = float4(Turned(v.tangent.xyz, c.turn), v.tangent.w);
        o.tint = float4(v.tint.rgb * v.tint.rgb * c.tint.rgb, v.tint.a * 2 * c.tint.a); o.which = _CrumbsFrom + id;
        o.clip = mul(unity_MatrixVP, float4(o.world, 1));
    #else
        o.world = mul(unity_ObjectToWorld, float4(v.position, 1)).xyz;
        o.normal = mul((float3x3)unity_ObjectToWorld, v.normal); o.tangent = float4(mul((float3x3)unity_ObjectToWorld, v.tangent.xyz), v.tangent.w);
        o.tint = float4(v.tint.rgb * v.tint.rgb, v.tint.a * 2);
        o.clip = Held(mul(unity_MatrixVP, float4(o.world, 1)));
    #endif
    o.uv = v.uv; o.own = v.position; o.open = v.corner.rgb;
    return o;
}

/// Takes away what was bitten off. Returns the way to the nearest bite's middle.
float3 Bitten(float3 own)
{
    float3 best = 0; float least = 1e6;
    #if !defined(CRUMBS)
    [unroll] for (int k = 0; k < 4; k++)
    {
        float4 bite = _LooseBites[k]; if (bite.w <= 0) continue;
        float3 d = own - bite.xyz; float a = atan2(d.z, d.x + d.y * 0.6), r = bite.w * (1 + 0.07 * abs(sin(a * 5.5 + k)) + 0.03 * sin(own.y * 900 + own.x * 700)), l = length(d);
        clip(l - r); if (l - r < least) { least = l - r; best = -d; }
    }
    #endif
    return best;
}

float4 FragLoose(Loose i, bool front : SV_IsFrontFace) : SV_Target
{
    float3 bite = Bitten(i.own), flat = normalize(i.normal), view = normalize(_WorldSpaceCameraPos - i.world);
    #if defined(CRUMBS)
        Crumb c = _Crumbs[i.which]; float4 lr = c.r, lg = c.g, lb = c.b;
    #else
        float4 lr = _LooseR, lg = _LooseG, lb = _LooseB;
    #endif
    float4 color = _Color.Sample(sampler_Color, i.uv); float3 relief = _Relief.Sample(sampler_Relief, i.uv * _Fine).rgb, tint = i.tint.rgb; float gloss = i.tint.a;
    #if defined(PICTURE)
        gloss = 1; color.a = 0.5;
    #endif
    float2 slope = (relief.xy * 2 - 1.004) * _Depth; float3 albedo = color.rgb * _Scale * tint; float smooth = saturate(color.a * _Smooth * gloss), metal = _Metal;
    if (!front)
    {
        // Looking into it: only after somebody bit
        flat = -flat; if (dot(bite, bite) > 0) { flat = normalize(mul((float3x3)unity_ObjectToWorld, bite)); albedo = _LooseInside.rgb * (0.86 + 0.28 * color.rgb * _Scale); smooth = 0.25; metal = 0; }
    }
    float3 t = normalize(i.tangent.xyz), b = cross(flat, t) * i.tangent.w; float3 n = normalize(t * slope.x + b * slope.y + flat * sqrt(max(0.05, 1 - dot(slope, slope))));

    float open = lerp(1, relief.b, 0.85); float3 light = max(float3(dot(lr.xyz, n) + lr.w, dot(lg.xyz, n) + lg.w, dot(lb.xyz, n) + lb.w), 0.25 * float3(lr.w, lg.w, lb.w)) * i.open * open;
    float3 toward = (lr.xyz * 0.2126 + lg.xyz * 0.7152 + lb.xyz * 0.0722) / max(1e-4, lr.w * 0.2126 + lg.w * 0.7152 + lb.w * 0.0722); toward /= max(1, length(toward));
    float nv = saturate(dot(n, view)), rough = 1 - smooth, a = max(0.015, rough * rough), k = 1 - nv, k2 = k * k, k5 = k2 * k2 * k;
    float3 f0 = lerp(float3(0.04, 0.04, 0.04), albedo, metal), mirror = (f0 + (max(smooth.xxx, f0) - f0) * k5) * open; float reached = saturate(Luma(light) * lerp(2.2, 3.2, metal) + 0.04);
    float3 r = reflect(-view, n); r = normalize(r + flat * max(0, -dot(r, flat)) * 1.02); float3 shine = Mirror(i.world + flat * 0.02, r, a * 2.2) * reached * _LooseMirror.rgb;
    float3 l = normalize(toward + flat * 0.05); float nh = saturate(dot(n, normalize(l + view))), under = nh * nh * (a * a - 1) + 1; shine += light * (length(toward) * min(6, a * a / (under * under)) * 0.25);
    float3 seen = albedo * light * (1 - metal) * (1 - Luma(mirror)) + shine * mirror + albedo * light * (metal * 0.22) + light * tint * (_Sheen * k2 * k * 1.4) + Pointer(i.world, flat);
    return float4(Shown(seen), 1);
}

float4 FragLooseDepth(Loose i) : SV_Target { Bitten(i.own); return 0; }
float4 FragLooseNormal(Loose i) : SV_Target { Bitten(i.own); return float4(normalize(i.normal), 0); }

// The game's one live light comes straight down: what is in its way casts a shadow
Loose VertLooseShadow(Corner v, uint id : SV_InstanceID)
{
    Loose o = VertLoose(v, id); o.world -= normalize(o.normal) * 0.004; o.clip = mul(unity_MatrixVP, float4(o.world, 1)); o.clip.z = min(o.clip.z, o.clip.w); return o;
}
