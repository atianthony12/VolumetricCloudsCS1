// Shared by CloudRaymarch.shader (what you see) and CloudShadowMap.shader (what lands on the
// ground). Both must march the *same* density function, or clouds and their shadows drift
// apart -- which is the whole reason this lives in one place.
//
//   _WeatherTex : 2D tiling density field. Thresholded here with _Threshold/_Softness, so
//                 coverage is a single uniform rather than a texture rewrite.
//   _NoiseTex   : 3D tiling noise. R = Perlin-Worley base shape, G = Worley detail.

#ifndef VOLUMETRIC_CLOUDS_COMMON_INCLUDED
#define VOLUMETRIC_CLOUDS_COMMON_INCLUDED

sampler2D _WeatherTex;
sampler3D _NoiseTex;

float _CloudBottom;
float _CloudTop;
float _Threshold;
float _Softness;
float _WeatherTile;
float _NoiseTile;
float _DensityScale;
float _Absorption;
float _DetailStrength;   // how hard the fine noise eats into the cloud: 0 = solid blocks, ~0.3 default, higher = ragged and wispy
float _DetailScale;      // frequency of that fine noise relative to the base shape

// The wind, as each lookup sees it: how far through ONE REPEAT of that lookup the drift has
// gone, 0..1 per axis (CloudWind / Drift.Phase, worked out in doubles on the CPU). A lookup is
// p / tile - phase; the true drift differs by whole repeats, which read the same texel. The
// drift itself is never sent: a city keeps its sky in its save, so it grows without limit,
// and a float at 8000 km moves in whole-metre steps.
float2 _WeatherPhase;    // over the weather map (_WeatherTile)
float3 _NoisePhase;      // over the 3D noise, which drifts 1.25x as fast (CloudWind.NoiseDrift)
float3 _DetailPhase;     // the same, for the erosion lookup at _DetailScale x the frequency

// CURVED CLOUDS (trial, 2026-10-23, Sky/CurvedClouds.cs): the layer follows the curved Earth, centred on
// the map's centre, and the march carries on to the horizon. x = 1 / 2R' per metre (0: off, and nothing
// of it runs), y = the ring the far sky's patches begin at (m from the map's centre), z = 1 / the
// distance they come in over, w = how much of them there is, 0..1 (CurvedClouds.Share: 1 from 25% up).
float4 _Curve;

// VC_LITE (CloudRaymarchLite / CloudShadowMapLite, "Simpler clouds", Sky/CloudShaders.cs): no Curved
// clouds, no far sky, no Soft or Mixed. Their parts below are left out and the lookups that use them
// are the plain ones -- exactly what the whole shader computes with them off, which the C# side makes
// sure of while the light shaders are drawn.
#ifdef VC_LITE

float CurveHeight(float3 p)
{
    return p.y;
}

struct FarLook
{
    float unused;
};

FarLook FarLookAt(float2 xz)
{
    FarLook f;
    f.unused = 0.0;
    return f;
}

float FarWeather(FarLook f, float2 uv)
{
    return tex2Dlod(_WeatherTex, float4(uv, 0, 0)).r;
}

#else

// A point's height over the curved Earth: its own y, plus how far the ground has fallen away under it.
float CurveHeight(float3 p)
{
    return p.y + dot(p.xz, p.xz) * _Curve.x;
}

// THE FAR SKY'S PATCHES AND FRONTS (2026-10-30, CurvedClouds.Patches / Front are the C# twins: change one,
// change the other). Marched to the horizon the map came back every repeat (54 km with Larger weather
// pattern) as the same clouds: the warp before this moved them at most 3.6 km. Past the ring each patch
// of a triangular lattice (hexagons, half a repeat across) reads the map turned by its own multiple of 90
// degrees, mirrored or not, and shifted to its own place on it; patches meet in narrow blends that keep
// the map's contrast. Whole quarter turns only: the map's drift (_WeatherPhase) wraps by whole repeats,
// which any other turn would make a jump. The lattice rides with the wind (its own phase, a repeat of
// _CurvePatch.z cells), so a cloud never crosses into another patch. The fronts: slow waves, 100 km and
// more, raise or lower the map past the ring by up to ~1.5 of its standard deviations x _CurveFront.x:
// stretches of clear sky and of overcast out there, whatever the city has.
//
// THE NOISE (2026-11-05, the author: "the pattern is still super obvious when the clouds are curved"; CurvedClouds.
// NoiseShift is the C# twin). The patches only ever moved the MAP. The noise that carves it (Soft's puffs repeat
// every 2300 m, their fine read every 575 m; measured on his shot: peaks at 600 m along the sky and its multiples)
// ran on as one straight grid to the horizon. Past the ring it is read in cells of the same lattice, each about a
// repeat across (_CurveFront.z of them to a patch's side), each from its own place in the noise. A shift, no turn:
// the noise's drift stays the wind's. Where cells meet, each READ of the density picks one at random by the
// weights (never three more 3D reads a sample): a ray out there crosses many cells over its march, so the picks
// average into a blend along it, and over the frames with Smoother clouds.
float4 _CurvePatch;     // xy = the lattice's drift (cells, 0..z), z = its repeat (cells), w = 1 / the patches' spacing (m)
float4 _CurveFront;     // x = the fronts' strength (standard deviations), y = 1 / the distance they come in over (m),
                        // z = the noise's cells to a patch's side, whole (0: the noise is left alone)
float4 _CurveStats;     // the map as read: x = its mean, y = its standard deviation; its scores: z, w the same

// How far a cell's noise may be moved (m): past every noise's repeat.
#define FAR_NOISE_SHIFT 50000.0

#ifdef VC_PLUS
// CLOUD LIFECYCLES (2026-11-25; Sky/CloudLifecycle.cs is the C# twin: change one, change the other; the twin test is
// tools/test-lifeshader.ps1). The near read of the weather map (FarLookAt's w.x, and the fog's read) is TWO reads of
// the same texture at two offsets; each layer's weight is a triangle over a per-place phase P(x) + the clock, half a
// cycle apart, and the blend keeps the variance (LifeBlend). A layer's offset changes only at its weight 0. Off (the
// drawn row 0: _LifeClock.z = 0) every read is the plain one.
float4 _LifeClock;     // x = frac(t), y = the cycle index floor(t) mod 256, z = 1 while the lifecycle runs, w = the offsets' snap (repeats)
float4 _LifeGrid;      // x = the phase lattice's cells per repeat, y, z = the seed's two salts, w = Span (cycles)
float4 _LifeWindow;    // x = a layer's window of offsets (repeats), y = where layer 1's window starts (repeats)
float4 _LifeEqual[9];  // the phase's equaliser: 33 entries (CloudLifecycle.EqualiserTable; 36 floats in 9 float4s)

// The two layers' weights and offsets at a place: w = (w0, w1, sqrt(w0^2 + w1^2), 0), off = (U0, V0, U1, V1).
struct LifeLook
{
    float4 w;
    float4 off;
};

#endif

struct FarLook
{
    float4 w;           // x = the map's own lookup (inside the ring: 1), yzw = the three patches round p
    float2 uv1, uv2, uv3;
    float shift;        // the front here, in standard deviations
    float2 noise;       // what the noise's lookups move by here (m)
#ifdef VC_PLUS
    float lifeOn;       // 1 where the near read is the lifecycle's blend (the drawn row, and the map's own part here)
    LifeLook life;      // this place's two layers (computed once per density read, in FarLookAt)
#endif
};

// Three numbers 0..1 for a cell, from its place in a lattice that repeats every `repeat` cells (Hoskins'
// hash: no sines).
float3 CellHash(float2 id, float repeat)
{
    id -= repeat * floor(id / repeat);
    float3 p3 = frac(float3(id.xyx) * float3(0.1031, 0.1030, 0.0973) + 0.37);
    p3 += dot(p3, p3.yxz + 33.33);
    return frac((p3.xxy + p3.yzz) * p3.zyx);
}

#ifdef VC_PLUS
// The equaliser's entry i (0..35; 0..32 are the table).
float LifeEq(int i)
{
    float4 q = _LifeEqual[i >> 2];
    int c = i & 3;
    return dot(q, float4(c == 0 ? 1.0 : 0.0, c == 1 ? 1.0 : 0.0, c == 2 ? 1.0 : 0.0, c == 3 ? 1.0 : 0.0));
}

// The raw noise through the equaliser (CloudLifecycle.Equalise: linear between entries, 1 at the top).
float LifeEqualise(float value)
{
    float t = saturate(value) * 32.0;
    float i = min(floor(t), 31.0);
    float f = t - i;
    int k = (int)i;
    return LifeEq(k) + (LifeEq(k + 1) - LifeEq(k)) * f;
}

// CloudLifecycle.Hash: the lattice wraps first, then the map's seed enters the hash itself.
float LifeHash(float x, float y, float cells)
{
    float xm = x - cells * floor(x / cells);
    float ym = y - cells * floor(y / cells);
    return CellHash(float2(xm + 64.0 * _LifeGrid.y, ym + 64.0 * _LifeGrid.z), 4096.0).x;
}

// CloudLifecycle.Noise: smooth value noise on `cells` lattice cells per repeat, uv in repeats of the drifting frame.
float LifeNoise(float2 uv)
{
    float cells = _LifeGrid.x;
    float2 x = uv * cells;
    float2 f0 = floor(x);
    float2 t = x - f0;
    float2 s = t * t * (3.0 - 2.0 * t);
    float h00 = LifeHash(f0.x, f0.y, cells);
    float h10 = LifeHash(f0.x + 1.0, f0.y, cells);
    float h01 = LifeHash(f0.x, f0.y + 1.0, cells);
    float h11 = LifeHash(f0.x + 1.0, f0.y + 1.0, cells);
    float a = h00 + (h10 - h00) * s.x;
    float b = h01 + (h11 - h01) * s.x;
    return a + (b - a) * s.y;
}

// CloudLifecycle.LookAt: the phase of a place, its two triangle weights and the two offsets (each snapped to the
// map's cells). Layer k's offset depends on its own cycle index only: n_k = cycle + floor(s_k). Computed once per read.
LifeLook LifeLookAt(float2 uv)
{
    float p = _LifeGrid.w * LifeEqualise(LifeNoise(uv));
    float s0 = _LifeClock.x + p;
    float s1 = s0 + 0.5;
    float phi0 = s0 - floor(s0);
    float phi1 = s1 - floor(s1);
    float w0 = 1.0 - abs(2.0 * phi0 - 1.0);
    float w1 = 1.0 - abs(2.0 * phi1 - 1.0);
    float n0 = _LifeClock.y + floor(s0);
    float n1 = _LifeClock.y + floor(s1);
    float2 h0 = CellHash(float2(n0, 0.0), 256.0).xy;
    float2 h1 = CellHash(float2(n1, 1.0), 256.0).xy;
    float snap = _LifeClock.w;
    float2 o0 = floor((h0 * _LifeWindow.x) / snap) * snap;
    float2 o1 = floor((_LifeWindow.y + h1 * _LifeWindow.x) / snap) * snap;

    LifeLook L;
    L.w = float4(w0, w1, sqrt(w0 * w0 + w1 * w1), 0.0);
    L.off = float4(o0, o1);
    return L;
}

// CloudLifecycle.Blend: mean + sum w (a - mean) / sqrt(sum w^2) (the variance-keeping blend). Also the score's, in
// the texture's stored units (affine, so the same formula with the score's mean, _CurveStats.z).
float LifeBlend(float a0, float a1, float mean, float4 w)
{
    return mean + (w.x * (a0 - mean) + w.y * (a1 - mean)) / w.z;
}

// The near read of the weather map at uv (FarLookAt's w.x): the lifecycle's two-read blend where it runs, the plain read
// otherwise. `uv` is the plain lookup (the lifecycle's offsets are added to it).
float LifeNearWeather(FarLook f, float2 uv)
{
    float r;
    [branch]
    if (f.lifeOn > 0.5)
    {
        r = LifeBlend(tex2Dlod(_WeatherTex, float4(uv + f.life.off.xy, 0, 0)).r,
                      tex2Dlod(_WeatherTex, float4(uv + f.life.off.zw, 0, 0)).r, _CurveStats.x, f.life.w);
    }
    else
    {
        r = tex2Dlod(_WeatherTex, float4(uv, 0, 0)).r;
    }
    return r;
}

// The fog's read of the weather map (CloudMedia): the same two-read blend at the fog's own lookup.
float LifeWeatherAt(float2 uv)
{
    float r;
    [branch]
    if (_LifeClock.z > 0.5)
    {
        LifeLook L = LifeLookAt(uv);
        r = LifeBlend(tex2Dlod(_WeatherTex, float4(uv + L.off.xy, 0, 0)).r,
                      tex2Dlod(_WeatherTex, float4(uv + L.off.zw, 0, 0)).r, _CurveStats.x, L.w);
    }
    else
    {
        r = tex2Dlod(_WeatherTex, float4(uv, 0, 0)).r;
    }
    return r;
}
#endif

float3 PatchHash(float2 id)
{
    return CellHash(id, _CurvePatch.z);
}

// What the noise moves by at xz: `sk` = xz in the noise's skewed cells, `repeat` their repeat, `into` how far in
// past the ring (0..1: the share of reads moved, so the noise comes in as the map's patches do).
float2 FarNoiseShift(float2 sk, float repeat, float2 xz, float into)
{
    // Fresh for every read: where along the ray it falls.
    float3 r = frac(float3(xz.xyx) * float3(0.1031, 0.1030, 0.0973));
    r += dot(r, r.yxz + 33.33);
    float pick = frac((r.x + r.y) * r.z);
    float keep = frac((r.y + r.z) * r.x);

    // The three cells round it, as FarLookAt's patches, a wider meeting (^4, not ^16).
    float2 cell = floor(sk);
    float3 t = float3(sk - cell, 0.0);
    t.z = 1.0 - t.x - t.y;
    float s = t.z < 0.0 ? 1.0 : 0.0;
    float s2 = 2.0 * s - 1.0;
    float3 b = max(float3(-t.z * s2, s - t.y * s2, s - t.x * s2), 0.0);
    b *= b;
    b *= b;
    b /= dot(b, float3(1.0, 1.0, 1.0));

    float2 id = pick < b.x ? cell + float2(s, s)
              : (pick < b.x + b.y ? cell + float2(s, 1.0 - s) : cell + float2(1.0 - s, s));
    float moved = keep < into ? 1.0 : 0.0;
    return CellHash(id, repeat).yz * (FAR_NOISE_SHIFT * moved);
}

// The map's uv as patch `id` reads it: turned by a quarter turn h.x picks (mirrored for half of them),
// then shifted. A whole repeat in uv is still a whole repeat after it.
float2 PatchUV(float2 uv, float2 id)
{
    float3 h = PatchHash(id);
    float2 r = h.x < 0.5 ? uv : float2(-uv.x, uv.y);
    float q = frac(h.x * 2.0) * 4.0;
    r = q < 1.0 ? r : (q < 2.0 ? float2(-r.y, r.x) : (q < 3.0 ? -r : float2(r.y, -r.x)));
    return r + h.yz;
}

// The fronts at xz, about -1.5..1.5: three slow waves (90-160 km) whose crossings make the stretches.
float FrontAt(float2 xz)
{
    return 0.5 * (sin(dot(xz, float2(5.3e-5, 4.1e-5)) + 0.9)
                + sin(dot(xz, float2(-4.4e-5, 2.6e-5)) + 2.3)
                + sin(dot(xz, float2(1.5e-5, -6.1e-5)) + 4.4));
}

// Which lookups p's weather is made of. Inside the ring (or off): the map's own, alone.
FarLook FarLookAt(float2 xz)
{
    FarLook f;
    f.w = float4(1.0, 0.0, 0.0, 0.0);
    f.uv1 = f.uv2 = f.uv3 = float2(0.0, 0.0);
    f.shift = 0.0;
    f.noise = float2(0.0, 0.0);

    float beyond = _Curve.w > 0.0 ? length(xz) - _Curve.y : 0.0;
    [branch]
    if (beyond > 0.0)
    {
        f.shift = _CurveFront.x * saturate(beyond * _CurveFront.y) * FrontAt(xz);

        // The lattice (Mikkelsen's hex tiling): p in skewed cells, moved with the wind; the three
        // patch centres round it and their barycentric weights, sharpened so most of a patch reads
        // one lookup (^16: 85% of the far sky reads one), then each lessened by 0.05 so the ones too light
        // to matter drop out without a step.
        float2 st = xz * _CurvePatch.w;
        float2 sk = float2(st.x - 0.57735027 * st.y, 1.15470054 * st.y) - _CurvePatch.xy;
        float2 cell = floor(sk);
        float3 t = float3(sk - cell, 0.0);
        t.z = 1.0 - t.x - t.y;
        float s = t.z < 0.0 ? 1.0 : 0.0;
        float s2 = 2.0 * s - 1.0;
        float3 b = max(float3(-t.z * s2, s - t.y * s2, s - t.x * s2), 0.0);
        b *= b;
        b *= b;
        b *= b;
        b *= b;
        b /= dot(b, float3(1.0, 1.0, 1.0));
        b = max(b - 0.05, 0.0);
        b /= dot(b, float3(1.0, 1.0, 1.0));

        float into = saturate(beyond * _Curve.z) * _Curve.w;
        f.w = float4(1.0 - into, b * into);

        float2 uv = xz / _WeatherTile - _WeatherPhase;
        f.uv1 = PatchUV(uv, cell + float2(s, s));
        f.uv2 = PatchUV(uv, cell + float2(s, 1.0 - s));
        f.uv3 = PatchUV(uv, cell + float2(1.0 - s, s));

        if (_CurveFront.z > 0.0)
            f.noise = FarNoiseShift(sk * _CurveFront.z, _CurvePatch.z * _CurveFront.z, xz, into);
    }

#ifdef VC_PLUS
    // The lifecycle's look, once per read, where the map's own lookup is part of the weather (w.x > 0): the drifting frame's
    // uv, as the plain lookup uses it. Past the ring the patches stay as they are (the far sky reads exactly as before).
    f.lifeOn = (_LifeClock.z > 0.5 && f.w.x > 0.0) ? 1.0 : 0.0;
    f.life.w = float4(1.0, 0.0, 1.0, 0.0);
    f.life.off = float4(0.0, 0.0, 0.0, 0.0);
    [branch]
    if (f.lifeOn > 0.5)
        f.life = LifeLookAt(xz / _WeatherTile - _WeatherPhase);
#endif
    return f;
}

// Lookups blended so the contrast stays the map's own: mean + the weighted differences / the weights'
// length (two equal halves of two unrelated reads spread like one). Then the front. `v` holds the mean
// where a lookup is not read.
float FarBlend(FarLook f, float4 v, float mean, float sd)
{
    return mean + dot(f.w, v - mean) / sqrt(dot(f.w, f.w)) + f.shift * sd;
}

// The map's value (as the GPU reads it, r) at p. `uv` = its own lookup there.
// One return each, here and in FarScore / FarMixType: this compiler calls an early one from inside a
// [branch] "potentially uninitialized", and build-bundle.ps1 refuses any warning.
float FarWeather(FarLook f, float2 uv)
{
    float weather;
    [branch]
    if (f.w.x >= 1.0)
    {
#ifdef VC_PLUS
        weather = LifeNearWeather(f, uv);
#else
        weather = tex2Dlod(_WeatherTex, float4(uv, 0, 0)).r;
#endif
    }
    else
    {
        float4 v = _CurveStats.xxxx;
#ifdef VC_PLUS
        [branch] if (f.w.x > 0.0) v.x = LifeNearWeather(f, uv);
#else
        [branch] if (f.w.x > 0.0) v.x = tex2Dlod(_WeatherTex, float4(uv, 0, 0)).r;
#endif
        [branch] if (f.w.y > 0.0) v.y = tex2Dlod(_WeatherTex, float4(f.uv1, 0, 0)).r;
        [branch] if (f.w.z > 0.0) v.z = tex2Dlod(_WeatherTex, float4(f.uv2, 0, 0)).r;
        [branch] if (f.w.w > 0.0) v.w = tex2Dlod(_WeatherTex, float4(f.uv3, 0, 0)).r;
        weather = FarBlend(f, v, _CurveStats.x, _CurveStats.y);
    }
    return weather;
}

#endif // VC_LITE

float Remap(float v, float a, float b, float c, float d)
{
    return c + (v - a) / max(b - a, 1e-4) * (d - c);
}

// HOW DEEP IN ITS CLOUD a density read was (Sky/DeepLight.cs, "Light through clouds"): 0 at the cloud's edge,
// 1 well inside. Each kind of cloud already works out a value that is 0 at its surface and grows inwards, then
// loses it when it squeezes it into a density; this keeps it, times the kind's _DeepBody, in an out parameter
// (DEEP_OUT; the read's is that of the kind that won). The density itself is computed exactly as before. All 0
// while the row is off (_DeepBody is 0). Only in the whole cloud pass (CloudRaymarchPass defines VC_DEEP): not
// in the light shader, the shadow map or the rain streaks, whose programs stay as they were (even an unused
// uniform moves the others in a D3D11 program); there DEEP_OUT and DEEP_ARG are nothing.
#ifdef VC_DEEP
float4 _DeepBody;       // what each kind's inside value is times: x = heaps, y = puffs, z = layer
#define DEEP_OUT , out float bodyOut
#define DEEP_ARG(x) , x
#else
#define DEEP_OUT
#define DEEP_ARG(x)
#endif

// SOFTER SHADE INSIDE THE CLOUDS (2026-11-16, Sky/DeepLight.cs: the same 100 -> 200% half of "Glow and softer
// shade"). Against the path tracer the shade inside the heaps had crisp edges: the sun's looks (SunDepth) and
// the sky's (CloudRadiance) read the very cloud that is drawn, 97% hard, so each lobe threw a sharp shadow on
// the next, where real light, scattered many times, blurs it. The light's looks that read the big shape only
// (`detailed` false: the sun's farther looks and the sky's) see a softer cloud: each kind's edge hardness
// divided by 1 + _DeepSoft.x x its scale (DeepLight.Soften*) -- the edge ramps in over a deeper skin, from
// the same surface (nothing outside it gets denser). The cloud drawn and the near, detailed looks are
// untouched. 0 = the hardness as it always was, exactly (selected, so the old value is used as it was).
// Only in the whole cloud pass. (Tried 2026-11-16: the softened edges worked out on the CPU and a bool
// selecting them: 1-2.5 ms dearer at 4K than this, with the row off.)
#ifdef VC_DEEP
float4 _DeepSoft;       // x = how much (0: off), y, z, w = its scale for the heaps, the puffs, the layer
#define DEEP_SOFT_IN , float soft
#define DEEP_SOFT(x) , x
#else
#define DEEP_SOFT_IN
#define DEEP_SOFT(x)
#endif

// Rounded base, tapering top: what makes a slab read as cumulus rather than fog.
float HeightShape(float h)
{
    return saturate(h * 5.0) * saturate((1.0 - h) * 2.5);
}

// CLOUD FRAGMENTS (Sky/CloudFragments.cs): small, thin shreds clustered round the big clouds,
// in the same layer and on the same base. _FragAmount == 0 means off: every use sits behind
// that uniform branch, and nothing else of it is even set.
float _FragAmount;
float _FragThreshold;    // weather value where a fragment starts (solved: a share of the sky)
float4 _FragPhase;       // xy: the fragment lookup's turned drift, zw: the area lookup's (shifts folded in)
float4 _FragParams;      // x = multiple (whole), yz = cos, sin of the turn, w = height in metres
float4 _FragArea;        // the area lookup: x = multiple (whole), yz = cos, sin, w = its threshold
float4 _FragEdge;        // x = threshold drop at a big cloud's edge, y = how far out, z = density,
                         // w = the fragments' own break-up strength, or -1 for the clouds' own

// The weather map read turned by (c, s) at a whole-number multiple of its frequency. Turning is
// linear, so the drift's phase for it is the drift turned too (CloudWind.TurnedPhase).
float TurnedWeather(float2 xz, float multiple, float c, float s, float2 phase)
{
    float2 q = xz / _WeatherTile;
    q = float2(q.x * c - q.y * s, q.x * s + q.y * c);
    return tex2Dlod(_WeatherTex, float4(q * multiple - phase, 0, 0)).r;
}

// A fragment's shape at p, 0..1 like `shaped` below: the same weather map read again, turned,
// finer and shifted so its pieces line up with nothing of the big pattern; a little more likely
// just outside a big cloud; only in the random areas a coarser lookup lets them into, so no two
// stretches of sky look alike; a short column from the same base.
float FragmentShape(float3 p, float weather, float h01Frag)
{
    float wf = TurnedWeather(p.xz, _FragParams.x, _FragParams.y, _FragParams.z, _FragPhase.xy);
    float nearBig = saturate((weather - (_Threshold - _FragEdge.y)) / _FragEdge.y);
    float cover = saturate((wf - _FragThreshold + _FragEdge.x * nearBig) / _Softness);
    if (cover <= 0.0)
        return 0.0;

    float wa = TurnedWeather(p.xz, _FragArea.x, _FragArea.y, _FragArea.z, _FragPhase.zw);
    cover *= saturate((wa - _FragArea.w) / _Softness);

    return cover * HeightShape(h01Frag);
}

// CLOUD DETAIL (Sky/CloudDetail.cs, 1.2): crisp edges and puffy billows. Documented techniques,
// each chosen from offline renders of this formula: Horizon Zero Dawn's erosion rule (wispy in
// the bottom tenth, billowy above), EVE-Redux V5's "spherical" Worley texture, edge hardness and
// density curve. _DetailAmount == 0 means off: every use sits behind that uniform branch, and
// SampleDensity then computes exactly what it did before the feature existed.
sampler3D _DetailTex;    // Sky/CloudDetail3D: 128^3 ARGB32, mipmapped, puffy Worley; the value is
                         // read from ALPHA, which is never sRGB-decoded (the RGB copies are)
float _DetailAmount;     // 0..1
float4 _DetailParams;    // x = erosion strength, y = edge softness (1 - hardness),
                         // z = density lost at the base (denser tops), w = erosion multiplier on the tops
float4 _DetailLookup;    // x = 1 / its repeat in metres, y = the anti-tiling shift (repeats),
                         // z = the fragments' own erosion in these units (-1 = the clouds'),
                         // w = 1: the value is in alpha (always, since R8 crashed Unity 5.6;
                         // 0 would read red, for a single-channel texture)
float3 _DetailTexPhase;  // the wind's drift over one repeat of it (CloudWind.NoisePhase), like _DetailPhase

// THE CUMULUS STYLE (Sky/CloudStyle.cs, 1.2): EVE-Redux V5's cloud model for the HEAPS -- every one
// carved out of ONE big noise, the weather map only saying where they gather, gently (EVE's
// "in-between" coverage: the noise decides the shapes, so each gets its own height, a flat base
// and a heaped top) -- with the CLASSIC LAYER among and under them (the author's idea: "combine the
// classic and cumulus clouds"), its thickness following the map. _CloudStyle == 0 is Classic: the
// layer alone, computed exactly as it always was.
#ifdef VC_CLASSIC
// The variant drawn while the cloud style is Classic (Sky/CloudShaderParams.cs): the compiler drops the other
// styles from every density and lighting sample.
static const float _CloudStyle = 0.0;
float _ClassicCover;        // the drawn cover, 0..1: the shape eases back to the plain layer over a closed deck
#else
float _CloudStyle;          // 0 Classic, 1 Cumulus, 2 Mixed and Auto (the type: puffs, heaps, layer), 3 Soft
#endif
                            // (below); above 0.5 the Cumulus light
float4 _LayerShape;         // the layer under the Cumulus style: x = Layer thickness in metres; its
                            // factor on that is a line in the map's score, y + z * score (thick where
                            // the map is high), within w .. _LayerShapeMax
float _LayerShapeMax;
float _DetailLodShift;      // under the Cumulus style `lod` is the Cumulus noise's; the detail's is this
                            // much more (log2 of the ratio of their texels)
sampler3D _CumulusTex;      // Sky/CumulusNoise3D: 128^3 ARGB32, mipmapped, 8 octaves of puffy
                            // Worley; the value is read from ALPHA, which is never sRGB-decoded

// A 2D texture read at level 0 through ANOTHER texture's sampler (1.5.0): the cloud pass uses 15 of
// the 16 samplers a pixel shader may have, so a new data texture brings no sampler of its own.
// Every API the bundles carry (D3D11; GLCore and Metal through HLSLcc) has separate textures and
// samplers -- HLSLSupport.cginc's own test; the other branch only keeps the file compiling elsewhere.
#if defined(SHADER_API_D3D11) || defined(SHADER_API_XBOXONE) || defined(UNITY_COMPILER_HLSLCC) || defined(SHADER_API_PSSL)
    #define VC_TEX2D_LOD0(tex, samplertex, uv) tex.SampleLevel(sampler##samplertex, uv, 0)
#else
    #define VC_TEX2D_LOD0(tex, samplertex, uv) tex2Dlod(tex, float4(uv, 0, 0))
#endif

UNITY_DECLARE_TEX2D(_WeatherScoreTex); // CloudDensityField.ScoreTexture: the weather map's NORMAL SCORES (each
                            // texel's rank on its own map as a normal z, 0..1 stored), LINEAR, read
                            // from alpha; the same share of every city's map lies above any score.
                            // Bilinear, repeating: the Mixed map borrows its sampler.
float4 _CumulusShape;       // xy = the coverage as a line in the score, x + y * score (CloudStyle.Line),
                            // z = the most coverage anywhere, w = 1 / the coverage curve's span in metres
float4 _CumulusNoise;       // x = 1 / its repeat in metres, y = erosion depth, z = 1 / (1 - edge
                            // hardness), w = the density at full, in _Absorption's units
float3 _CumulusPhase;       // the wind's drift over one repeat of it (CloudWind.NoisePhase)
float4 _CumulusCurve0;      // EVE's cumulus coverage curve, first segment, as a cubic in s: a, b, c, d
float4 _CumulusCurve1;      // ... second segment
float4 _CumulusCurveKeys;   // x, y, z = the keys' heights (fractions of the span); w = the value past
                            // the last key (before the first it is the first segment's d)

// THE MIXED STYLE (Sky/CloudMix.cs, 1.5.0): the Soft style's puffs (SoftDensity below) with the Classic
// layer coming in as the intensity rises (from ~25%, Classic's own cover from ~85%, its 100% at 100%).
// A slow TYPE pattern (Sky/CloudMixMap: baked once per city's seed, the map's alpha) tips each stretch
// of sky towards the layer (it comes in earlier, fewer puffs) or towards the puffs: both cuts are lerped
// between three thresholds by it, and it fades out by 100%. _CloudStyle == 2; nothing of it is read
// otherwise. (Until 2026-10-17 its puffs were separate clouds baked into the map per intensity -- "ugly
// in low intensity", similar-sized cut-outs with hard edges.)
// THE HEAPS (2026-11-06): a second pattern gives a share of the sky to the Cumulus style's heaps. Where the
// sky leans to them it leans to the layer too (the type x 1 - lean), so its three corners are the three
// styles. Auto draws this same sky, the share following the cover, until it is Cumulus (_CloudStyle 1).
UNITY_DECLARE_TEX2D_NOSAMPLER(_MixMap); // bilinear, LINEAR, through the score texture's sampler: a = the
                        // type (0 tips towards layer, 1 towards puffs); r = the heaps' pattern, even (a
                        // share of its values is that share of the sky); g, b unused
float4 _MixThreshold;   // the layer's threshold: x in a layer area, y between, z in a puff area;
                        // w = the type's strength (0 at 100%)
float4 _MixHeaps;       // x = the heaps' coverage line where the sky does not lean to them (where it does
                        // all the way: _CumulusShape.x); y = where the lean starts on the pattern, z = 1 / its
                        // width (CloudMix.Lean); w = the light's lift where it leans all the way

#ifdef VC_LITE

// The map's normal score at p (Cumulus's heaps, the layer's thickness): the plain lookup.
float FarScore(FarLook f, float2 uv)
{
    return VC_TEX2D_LOD0(_WeatherScoreTex, _WeatherScoreTex, uv).a;
}

#else

// The map at the weather's uv: x = the type as baked, y = the heaps' pattern.
float2 MixRead(float2 uvWeather)
{
    return VC_TEX2D_LOD0(_MixMap, _WeatherScoreTex, uvWeather).ar;
}

// How far the sky leans to heaps, 0..1, where their pattern reads k. CloudMix.Lean is its twin.
float MixLean(float k)
{
    return saturate((k - _MixHeaps.y) * _MixHeaps.z);
}

// The type where the sky leans so far to heaps, its strength applied: 0 tips towards layer, 1 towards
// puffs, 0.5 neither.
float MixType(float type, float lean)
{
    return 0.5 + (type * (1.0 - lean) - 0.5) * _MixThreshold.w;
}

#ifdef VC_PLUS
// The near read of the normal scores (the lifecycle's blend at the same two offsets as the weather, LifeNearWeather).
float LifeNearScore(FarLook f, float2 uv)
{
    float s;
    [branch]
    if (f.lifeOn > 0.5)
    {
        s = LifeBlend(VC_TEX2D_LOD0(_WeatherScoreTex, _WeatherScoreTex, uv + f.life.off.xy).a,
                      VC_TEX2D_LOD0(_WeatherScoreTex, _WeatherScoreTex, uv + f.life.off.zw).a, _CurveStats.z, f.life.w);
    }
    else
    {
        s = VC_TEX2D_LOD0(_WeatherScoreTex, _WeatherScoreTex, uv).a;
    }
    return s;
}
#endif

// The map's normal score at p (Cumulus's heaps, the layer's thickness), blended as FarWeather.
float FarScore(FarLook f, float2 uv)
{
    float score;
    [branch]
    if (f.w.x >= 1.0)
    {
#ifdef VC_PLUS
        score = LifeNearScore(f, uv);
#else
        score = VC_TEX2D_LOD0(_WeatherScoreTex, _WeatherScoreTex, uv).a;
#endif
    }
    else
    {
        float4 v = _CurveStats.zzzz;
#ifdef VC_PLUS
        [branch] if (f.w.x > 0.0) v.x = LifeNearScore(f, uv);
#else
        [branch] if (f.w.x > 0.0) v.x = VC_TEX2D_LOD0(_WeatherScoreTex, _WeatherScoreTex, uv).a;
#endif
        [branch] if (f.w.y > 0.0) v.y = VC_TEX2D_LOD0(_WeatherScoreTex, _WeatherScoreTex, f.uv1).a;
        [branch] if (f.w.z > 0.0) v.z = VC_TEX2D_LOD0(_WeatherScoreTex, _WeatherScoreTex, f.uv2).a;
        [branch] if (f.w.w > 0.0) v.w = VC_TEX2D_LOD0(_WeatherScoreTex, _WeatherScoreTex, f.uv3).a;
        score = FarBlend(f, v, _CurveStats.z, _CurveStats.w);
    }
    return score;
}

// The type map at p (MixRead): a slow control, so a plain weighted mean of the lookups (no front: the
// fronts move the cover, not the kind of cloud).
float2 FarMixRead(FarLook f, float2 uv)
{
    float2 t = float2(0.0, 0.0);
    [branch]
    if (f.w.x >= 1.0)
    {
        t = MixRead(uv);
    }
    else
    {
        [branch] if (f.w.x > 0.0) t += f.w.x * MixRead(uv);
        [branch] if (f.w.y > 0.0) t += f.w.y * MixRead(f.uv1);
        [branch] if (f.w.z > 0.0) t += f.w.z * MixRead(f.uv2);
        [branch] if (f.w.w > 0.0) t += f.w.w * MixRead(f.uv3);
    }
    return t;
}

// What the clouds' light is times at p: under the type the heaps' stretches are lifted from the sky's
// level to their own (CloudStyle.HeapLightBoost); 1 otherwise, the map not read. Once per lit step.
float MixLight(float3 p)
{
    float light = 1.0;
    [branch]
    if (_CloudStyle > 1.5 && _CloudStyle < 2.5 && _MixHeaps.w > 0.0)
    {
        FarLook look = FarLookAt(p.xz);
        light += _MixHeaps.w * MixLean(FarMixRead(look, p.xz / _WeatherTile - _WeatherPhase).y);
    }
    return light;
}

// A threshold where the type is t: between its value in a layer area (x), between (y) and in a puff
// area (z) -- the middle one once the type's strength is gone.
float MixThresholdAt(float4 thresholds, float t)
{
    return t < 0.5 ? lerp(thresholds.x, thresholds.y, t * 2.0) : lerp(thresholds.y, thresholds.z, t * 2.0 - 1.0);
}

#endif // VC_LITE

// Coverage over height: the cloud's silhouette. A cloud only reaches as high as its coverage lets
// it (cg below): what makes every cloud its own height.
float CumulusCurve(float h)
{
    if (h <= _CumulusCurveKeys.x)
        return _CumulusCurve0.w;
    if (h >= _CumulusCurveKeys.z)
        return _CumulusCurveKeys.w;

    bool first = h < _CumulusCurveKeys.y;
    float4 k = first ? _CumulusCurve0 : _CumulusCurve1;
    float start = first ? _CumulusCurveKeys.x : _CumulusCurveKeys.y;
    float end = first ? _CumulusCurveKeys.y : _CumulusCurveKeys.z;
    float s = (h - start) / (end - start);
    return ((k.x * s + k.y) * s + k.z) * s + k.w;
}

// SOFTER CUMULUS (2026-11-16, the row "Softer cumulus", Sky/CloudStyle.cs Softness*): the heaps read as cotton,
// as the Soft style's puffs do. Behind the row (_HeapSoft.x > 0), in the cloud pass's and the shadow map's extras
// variant only (VC_PLUS: clouds and their shadows share one density); 0 = the heaps exactly as they always were.
// - the edge: soft over 1 / _HeapSoft.y of `inside` where it was hard over 1/33, the skin starting at _HeapSoft.z,
//   so the half-density surface stays where the hard one was: a soft skin outwards, thinner just inside, the core
//   as dense as before;
// - the push: the noise lookup moved about by the 64^3 noise (_HeapSoft.w metres), as Soft's are; the coverage
//   (cg) is never moved, so nothing is drawn where cg is 0 (the empty-sky skip, the slab and the rain hold);
// - the fray, in detailed reads only and gone with distance: a finer read of the same noise (_HeapFray.y times
//   the heaps' repeat) carving strands near the base and billows higher;
// - the fringe: a faint, see-through edge of strands from that read (_HeapFringe).
// CloudStyle.SofterDensity is its C# twin.
#ifdef VC_PLUS
float4 _HeapSoft;       // x = the row as drawn (0: off), y = the edge's hardness, z = where the edge starts (in
                        // `inside`, at or under 0), w = the push in metres
float4 _HeapFray;       // the fine read: x = how deep it carves, y = its multiple (whole), z = log2 of that,
                        // w = 1 / the height (m above the base) over which its strands turn to billows
float4 _HeapFringe;     // x = the fringe's density, y = 1 / its reach, z = the fine read's middle, w = its contrast
float4 _HeapWarp;       // xy = the 64^3 noise's R and G middles, as read (sRGB-decoded), z = 1 / the cg over which
                        // the skin and the fringe come in, w = what the fray gives back on average (the sky's amount)
// The read (`detailed`) and its mip level before the heaps' own clamp (`lodHere`): for the fray only. `variety`: Cloud
// variety's stretch here (x, 1 = none) and the line's move (y, already in heapLine), below.
#define HEAP_PLUS_IN , bool detailed, float lodHere, float2 variety
#define HEAP_PLUS(d, l, v) , d, l, v
// True while the cloud pass works out a step's light (CloudRaymarchPass CloudRadiance sets it around its looks;
// nothing else does, so the march's own reads and the shadow map never see it). 2026-11-17: the light's looks
// read the heaps without the fray -- its fine strands are drawn, but the light they cast on themselves changed
// the picture by under 0.1/255 on average and cost a fine read in each of the sun's near looks.
static bool heapLightLook = false;

// CLOUD VARIETY (2026-11-19, the row "Cloud variety", Sky/CloudVariety.cs is its C# twin with CloudStyle.Density): "same
// base, different tops". A slow pattern in the mix map's GREEN (CloudMix.BakeVariety, even by rank) says how vigorous each
// stretch of sky is: calm stretches keep flatter, smaller heaps, vigorous ones tower and spread. The heaps' coverage curve
// is stretched above its widest level only (the bases stay), by a stretch that comes in with the heap's own coverage (a
// lone small heap stays its height); their coverage line moves with it (a tower is a big heap). Only the curve's height
// argument changes: the noise is read where it always was. Behind the row (_VarietyShape.w > 0), in the extras' variant
// only; 0 = the heaps exactly as they always were, the map's green never read.
float4 _VarietyKind;    // the plateaus on the even pattern: x = calm up to, y = 1 / its rise to the middle, z = the middle up
                        // to, w = 1 / its rise to the towers
float4 _VarietyShape;   // x = the row x the calm stretches' drop, y = the row x the towers' rise, z = the held curve height
                        // (the widest level's share of the span), w = the row as drawn (0: off)
float4 _VarietyLine;    // the heaps' line's move: x = the row x the calm one, y = the row x the towers', z = the most it moves
                        // anywhere (the empty-sky skip's bound), w = the row x the move everywhere
float4 _VarietyGrow;    // a tower's stretch comes in with the coverage: x = from, y = 1 / the coverage it takes

#ifndef VC_LITE
// The pattern at p, blended over Curved clouds' far patches as FarMixRead.
float VarietyAt(FarLook f, float2 uv)
{
    float v = 0.0;
    [branch]
    if (f.w.x >= 1.0)
    {
        v = VC_TEX2D_LOD0(_MixMap, _WeatherScoreTex, uv).g;
    }
    else
    {
        [branch] if (f.w.x > 0.0) v += f.w.x * VC_TEX2D_LOD0(_MixMap, _WeatherScoreTex, uv).g;
        [branch] if (f.w.y > 0.0) v += f.w.y * VC_TEX2D_LOD0(_MixMap, _WeatherScoreTex, f.uv1).g;
        [branch] if (f.w.z > 0.0) v += f.w.z * VC_TEX2D_LOD0(_MixMap, _WeatherScoreTex, f.uv2).g;
        [branch] if (f.w.w > 0.0) v += f.w.w * VC_TEX2D_LOD0(_MixMap, _WeatherScoreTex, f.uv3).g;
    }
    return v;
}
#endif

// Which plateau the pattern's value v is on: -1 calm, 0 middle, 1 towers, smooth between (CloudVariety.Kind).
float VarietyKind(float v)
{
    float a = saturate((v - _VarietyKind.x) * _VarietyKind.y);
    float b = saturate((v - _VarietyKind.z) * _VarietyKind.w);
    return a * a * (3.0 - 2.0 * a) - 1.0 + b * b * (3.0 - 2.0 * b);
}
#else
#define HEAP_PLUS_IN
#define HEAP_PLUS(d, l, v)
#endif

// EVE V5: cg = saturate(coverage + curve(h) - 1); the noise carves erosion-depth deep into it,
// and the edge hardness gives what is left a surface. CloudStyle.Density is its C# twin.
// `score`: the map's normal score here (the same lookup as the weather map's: repeat and drift). `heapLine`:
// the coverage line's start, _CumulusShape.x (under the type, by how far the sky leans to heaps).
float CumulusDensity(float3 p, float lod, float score, float heapLine HEAP_PLUS_IN DEEP_SOFT_IN DEEP_OUT)
{
#ifdef VC_DEEP
    bodyOut = 0.0;
#endif
    float coverage = clamp(heapLine + _CumulusShape.y * score, 0.0, _CumulusShape.z);
    if (coverage <= 0.0)
        return 0.0;

#ifdef VC_PLUS
    // Cloud variety (above): the curve stretched above its widest level; a stretch of 1 (off, or the middle plateau)
    // leaves the height as it always was.
    float hCurve = (p.y - _CloudBottom) * _CumulusShape.w;
    [branch]
    if (variety.x != 1.0)
    {
        float stretch = variety.x;
        if (stretch > 1.0)
        {
            float grow = saturate((coverage - _VarietyGrow.x) * _VarietyGrow.y);
            stretch = 1.0 + (stretch - 1.0) * grow * grow * (3.0 - 2.0 * grow);
        }
        hCurve = hCurve > _VarietyShape.z ? _VarietyShape.z + (hCurve - _VarietyShape.z) / stretch : hCurve;
    }
    float cg = saturate(coverage + CumulusCurve(hCurve) - 1.0);
#else
    float cg = saturate(coverage + CumulusCurve((p.y - _CloudBottom) * _CumulusShape.w) - 1.0);
#endif
    if (cg <= 0.0)
        return 0.0;

#ifdef VC_PLUS
    // Softer cumulus (above). Off, the heaps below, as they always were.
    [branch]
    if (_HeapSoft.x > 0.0)
    {
        // The push: the noise lookup only, never cg.
        float2 push = tex3Dlod(_NoiseTex, float4(p / _NoiseTile - _NoisePhase, 0)).rg - _HeapWarp.xy;
        float3 uvSoft = (p + float3(push.x, (push.x - push.y) * 0.5, push.y) * _HeapSoft.w) * _CumulusNoise.x - _CumulusPhase;
        float inSoft = cg - (1.0 - tex3Dlod(_CumulusTex, float4(uvSoft, lod)).a) * _CumulusNoise.y;

        // The fray: strands at the base (the fine read's middles carved), billows higher.
        float wisps = 0.0;
        float f = 0.0;
        if (detailed && !heapLightLook)
        {
            float fineLod = lodHere + _HeapFray.z;
            wisps = saturate(1.0 - fineLod * 0.5);
            [branch]
            if (wisps > 0.0)
            {
                f = saturate((tex3Dlod(_CumulusTex, float4(uvSoft * _HeapFray.y, max(fineLod, 0.0))).a - _HeapFringe.z) * _HeapFringe.w + 0.5);
                inSoft -= _HeapFray.x * wisps * (f + (1.0 - 2.0 * f) * saturate((p.y - _CloudBottom) * _HeapFray.w) - _HeapWarp.w);
            }
        }

        // The edge starts _HeapSoft.z out, less where the cloud thins to nothing (cg towards 0), so a heap's top
        // and its foot still fade to nothing where cg does.
        float skin = saturate(cg * _HeapWarp.z);
        float fromEdge = inSoft - _HeapSoft.z * skin;
        float hardSoft = _HeapSoft.y;
#ifdef VC_DEEP
        bodyOut = saturate(fromEdge * _DeepBody.x);
        // A light's look at the big shape: the softer of this edge and the softer shade's (never both at once).
        hardSoft = min(hardSoft, _CumulusNoise.z / (1.0 + soft * _DeepSoft.y));
#endif
        float dSoft = saturate(fromEdge * hardSoft);

        // The fringe: a faint, see-through edge of strands.
        if (wisps > 0.0 && _HeapFringe.x > 0.0)
            dSoft = max(dSoft, _HeapFringe.x * wisps * skin * f * f * saturate(1.0 + inSoft * _HeapFringe.y));
        return dSoft * _CumulusNoise.w;
    }
#endif

    float3 uv = p * _CumulusNoise.x - _CumulusPhase;
    float noise = tex3Dlod(_CumulusTex, float4(uv, lod)).a;
    float inside = cg - (1.0 - noise) * _CumulusNoise.y;
#ifdef VC_DEEP
    bodyOut = saturate(inside * _DeepBody.x);
    // A light's look at the big shape sees a softer edge (_DeepSoft); off, the hardness itself.
    float hardness = soft > 0.0 ? _CumulusNoise.z / (1.0 + soft * _DeepSoft.y) : _CumulusNoise.z;
    return saturate(inside * hardness) * _CumulusNoise.w;
#else
    return saturate(inside * _CumulusNoise.z) * _CumulusNoise.w;
#endif
}

// NATURAL CLASSIC CLOUDS (2026-11-17, the row "Natural Classic clouds", Sky/ClassicShape.cs is its C# twin): the layer's
// clouds shaped as clouds rather than one slab. HeightShape gave every cloud the same thickness out to its edge. With the
// row on, how far inside its cloud a point is (c, from the map, over a span wider than _Softness) sets how tall the cloud
// stands there: thin at the edge, a dome over the middle, the underside rounding up at the rim, widest _ClassicShape.w of
// the way up (Soft's body). Never over HeightShape at any height: no cloud grows taller, no core is pushed up, the base
// stays. And near the rim the detail's edge ramps in over a deeper skin (x 1 + _ClassicRim (1 - c); the core keeps its
// edge; none over a closed deck, C# fades it), so a cloud thins to its edge instead of ending in a wall. Behind the row, in
// the extras' variant only (VC_PLUS: the cloud pass and the shadow map share it); 0 = the layer exactly as it always was.
#ifdef VC_PLUS
float4 _ClassicShape;   // x = the row as drawn (0: off), y = 1 / the span over which c reaches 1 (map units), z = c's gain,
                        // w = the widest level (share of the layer)
float _ClassicRim;      // how much wider the detail's edge is right at the rim (0: as before)
#endif

#ifdef VC_CLASSIC
// The Classic style's cloud body (C# twin: Sky/ClassicShape.cs Dome): a broad base under a narrower crown. `inside` is in
// units of the weather edge before the cover saturates, so adjacent columns can have different tops.
float ClassicDome(float inside, float h)
{
    float below = saturate(1.0 - 4.0 * h);
    float above = saturate((h - 0.25) * (4.0 / 3.0));
    return min(saturate(2.85 * inside - below * below - above * (0.7 + 0.6 * above)), HeightShape(h));
}
#endif

// THE CLASSIC LAYER at p: `h` its height through the layer (0 at the base, 1 at the top), `weather`
// the map there, `lod` cloud detail's mip level, `threshold` the map value it starts at (_Threshold,
// except under Mixed, whose type varies it across the sky). The layer the mod has always drawn; the
// Cumulus, Mixed and Soft styles draw it too, beside their own clouds.
float LayerDensity(float3 p, bool detailed, float lod, float h, float weather, float threshold DEEP_SOFT_IN DEEP_OUT)
{
#ifdef VC_DEEP
    bodyOut = 0.0;
#endif
    float coverage = saturate((weather - threshold) / _Softness);

    // The big clouds' shape. (Zero exactly when coverage is, so with fragments off this returns
    // in the same cases, with the same numbers, as before they existed.)
    float shaped = coverage * HeightShape(h);

#if defined(VC_PLUS) || defined(VC_CLASSIC)
    // Natural Classic clouds (above). Off, the slab as it always was, and the detail's edge times exactly 1.
    float classicEdge = 1.0;
#ifdef VC_CLASSIC
    // (C# twin: Sky/ClassicShape.cs Body.) The plain layer again as the deck closes.
    float inside = saturate((weather - threshold) * (0.5 / _Softness));
    float slab = shaped;
    float weight = 1.0 - smoothstep(0.95, 1.0, _ClassicCover);
    shaped = lerp(slab, ClassicDome(inside, h), weight);
    classicEdge += weight * 3.0 * (1.0 - inside);

    // Read only where the cloud stands at its full height (or a fragment may): elsewhere nothing is drawn (below).
    // An if round it, not a return: the compiler warns of a return here, and the bundle build stops at a warning.
    float base = 0.0;
    [branch]
    if (shaped > 0.0 || _FragAmount > 0.0)
    {
        base = tex3Dlod(_NoiseTex, float4(p / _NoiseTile - _NoisePhase, 0)).r;

        // How tall the cloud stands here, a share of the layer: half at its edge, all of it where the map is highest,
        // and the 64^3 noise humps the crown. Without it every column half an edge in reached the same lid. The part
        // under h 0.25 stays, so the underside is level; never over ClassicDome at the full height.
        float tall = lerp(0.5, 1.0, saturate((weather - threshold) / max(0.05, 0.75 - threshold)));
        tall = clamp(tall + 2.5 * (base - 0.62), 0.25, 1.0);
        shaped = lerp(slab, ClassicDome(inside, h > 0.25 ? 0.25 + (h - 0.25) / tall : h), weight);
    }
#else
    [branch]
    if (_ClassicShape.x > 0.0)
    {
        float c = saturate((weather - threshold) * _ClassicShape.y);
        classicEdge = 1.0 + _ClassicRim * (1.0 - c);
        float mid = _ClassicShape.w;
        float off = h < mid ? (mid - h) / mid : (h - mid) / (1.0 - mid);
        off = h < mid ? off * off : off;
        float natural = min(saturate(c * _ClassicShape.z - off), HeightShape(h));
        shaped = lerp(shaped, natural, _ClassicShape.x);
    }
#endif
#endif

    // Fragments: where both are present the larger shape wins, so the big clouds are untouched.
    // fragWeight says how much of this point is fragment rather than big cloud (a soft blend,
    // so no seam where one meets the other): there the density is the fragments' own.
    float fragWeight = 0.0;
    if (_FragAmount > 0.0)
    {
        float hFrag = (p.y - _CloudBottom) / _FragParams.w;
        if (hFrag < 1.0)
        {
            float fragShape = FragmentShape(p, weather, hFrag);
            fragWeight = saturate((fragShape - shaped) / 0.1);
            shaped = max(shaped, fragShape);
#if defined(VC_PLUS) || defined(VC_CLASSIC)
            // A fragment keeps its own edge (2026-11-18): Natural Classic clouds' soft rim is the big clouds' only.
            // Without it every fragment point (outside the big clouds, where the rim is widest) got the soft edge too.
            classicEdge = lerp(classicEdge, 1.0, fragWeight);
#endif
        }
    }

    if (shaped <= 0.0)
        return 0.0;

    // The volume drifts slightly faster than the weather so clouds churn instead of
    // sliding as a rigid sheet (the 1.25 is in _NoisePhase).
#ifndef VC_CLASSIC
    float3 uvNoise = p / _NoiseTile - _NoisePhase;
    float base = tex3Dlod(_NoiseTex, float4(uvNoise, 0)).r;
#endif

    float d = saturate(Remap(base, 1.0 - shaped, 1.0, 0.0, 1.0)) * shaped;
#ifdef VC_DEEP
    // How deep in the layer (the shape before any break-up; the detail's branch below refines it).
    bodyOut = saturate(d * _DeepBody.z);
#endif

    if (_DetailAmount > 0.0)
    {
        if (detailed && d > 0.0)
        {
            // Two values this lookup has already read -- the base noise (hundreds of metres) and
            // the weather (kilometres) -- shift where each stretch of cloud reads the detail, in
            // different directions: its 500 m repeat made a grid of billows in the distance.
            float3 uvDetail = p * _DetailLookup.x - _DetailTexPhase;
            float shiftBase = (base - 0.5) * _DetailLookup.y;
            float shiftWeather = (weather - threshold) * _DetailLookup.y * 2.0;
            uvDetail += float3(shiftBase + shiftWeather * 0.6, shiftBase * 0.5, shiftWeather - shiftBase * 0.8);

            float4 texel = tex3Dlod(_DetailTex, float4(uvDetail, lod));
            float billow = max(texel.r, texel.a * _DetailLookup.w);

            // HZD: carve the billows' centres at the very base (wisps), between them above (puffs).
            float erosion = lerp(billow, 1.0 - billow, saturate(h * 10.0));

            // Gentler on the tops: from above, full erosion read as clutter; from below you see
            // the bases and sides, which keep all of it.
            float erode = _DetailParams.x * lerp(1.0, _DetailParams.w, saturate((h - 0.45) * 2.5));
            if (_FragAmount > 0.0 && _DetailLookup.z >= 0.0)
                erode = lerp(erode, _DetailLookup.z, fragWeight);
            float threshold = erosion * erode;

            // Below 100% the old break-up (detail off's, below) keeps the share the amount leaves.
            // This erosion alone is scaled by the amount: just above 0% the clouds had almost no
            // break-up left -- smooth blobs, and floating shreds the old one eats -- and at 0% they
            // changed shape again. With it 0% hands over to 100% without a step (Sky/CloudDetail).
            if (_DetailAmount < 1.0 && _DetailStrength > 0.0)
            {
                float3 uvOld = p / _NoiseTile * _DetailScale - _DetailPhase;
                float oldBreakup = tex3Dlod(_NoiseTex, float4(uvOld, 0)).g;
                float oldErode = _DetailStrength;
                if (_FragAmount > 0.0 && _FragEdge.w >= 0.0)
                    oldErode = lerp(_DetailStrength, _FragEdge.w, fragWeight);
                threshold += (1.0 - _DetailAmount) * oldBreakup * oldErode;
            }

            d = saturate(Remap(d, threshold, 1.0, 0.0, 1.0));
        }

        // Edge hardness: full density a short way in, so a cloud has a surface rather than an
        // inside made of noise. Then the density curve: denser tops, softer bases.
#ifdef VC_DEEP
        bodyOut = saturate(d * _DeepBody.z);
        // A light's look at the big shape sees a softer edge (_DeepSoft); off, the softness itself. Natural Classic clouds'
        // soft rim (classicEdge, 1 with it off) on the drawn edge; a light's look takes the softer of the two, never both.
        float edge = _DetailParams.y * classicEdge;
        if (soft > 0.0)
            edge = max(edge, _DetailParams.y * (1.0 + soft * _DeepSoft.w));
        d = saturate(d / edge);
#elif defined(VC_PLUS) || defined(VC_CLASSIC)
        // The shadow map's extras variant: the same soft rim as the clouds (invariant 1).
        d = saturate(d / (_DetailParams.y * classicEdge));
#else
        d = saturate(d / _DetailParams.y);
#endif
        d *= 1.0 - _DetailParams.z * (1.0 - h);
    }
    // Detail off, the soft look from before: subtract fine cellular noise from the solid shape.
    // This is what breaks a cloud up from one smooth mass into lobes, tufts and ragged edges.
    // Thin parts of the cloud vanish first, so raising the strength also opens gaps through it.
    else if (detailed && d > 0.0 && _DetailStrength > 0.0)
    {
        // Its own phase: _DetailScale is not a whole number, so uvNoise * _DetailScale would
        // jump every time _NoisePhase wraps.
        float3 uvDetail = p / _NoiseTile * _DetailScale - _DetailPhase;
        float detail = tex3Dlod(_NoiseTex, float4(uvDetail, 0)).g;

        // A fragment style may tear its shreds harder than the big clouds are torn.
        float erode = _DetailStrength;
        if (_FragAmount > 0.0 && _FragEdge.w >= 0.0)
            erode = lerp(_DetailStrength, _FragEdge.w, fragWeight);

        d = saturate(Remap(d, detail * erode, 1.0, 0.0, 1.0));
    }

    // Fragments are see-through: a full shape (a faint one is eaten whole by the noise above)
    // at a fraction of the density. Inside the branch, so with them off nothing changes.
    if (_FragAmount > 0.0)
        d *= lerp(1.0, _FragEdge.z, fragWeight);

    return d * _DensityScale;
}

// THE SOFT STYLE (Sky/CloudSoft.cs, 1.5.0): fair-weather clouds made of puffs, soft at the edges. The
// weather map over the puffs' threshold (_SoftThreshold: CloudSoft.PuffCoverage, never inside Classic's
// clouds up to its cap) says where they gather and how big they may grow (c); the Cumulus noise at
// Soft's own repeat carves them deep -- a cloud is a bunch of clumps, small lone puffs where the map is
// low -- and a fine read of it frays the edges (strands near the base, billows higher, a faint fringe
// round every puff), both lookups pushed about by the 64^3 noise. Beside them, at high intensity, the
// Classic layer (cut at _Threshold: CloudSoft.LayerCover), as under Cumulus (SampleDensityLod).
// _CloudStyle == 3, and Mixed's puffs (2); nothing of it is read otherwise. CloudSoft.Density is its
// C# twin: change one, change the other.
float4 _SoftThreshold;  // the puffs' threshold: under Soft y, the one cut; under Mixed x in a layer area,
                        // y between, z in a puff area (MixThresholdAt)
float4 _SoftShape;      // x = 1 / the span (weather over the cut where c reaches 1), y = the tallest cloud
                        // (m above the base), z = the widest level (share of the tallest), w = the density
                        // at full, in _Absorption's units
float4 _SoftNoise;      // the Cumulus noise: x = 1 / its repeat (m), y = its middle, z = its contrast, w = how deep it carves
float4 _SoftCarve;      // x = 1 / the softness, y = the carving gone deep in the biggest clouds, z = 1 / the span
                        // of that past c = 1
float4 _SoftWisp;       // the fine read: x = how deep, y = its multiple (whole), z = log2 of that,
                        // w = 1 / the height (m) over which its strands turn to billows
float4 _SoftFringe;     // x = the fringe's density, y = 1 / its reach, z = the edge fade, w = the push (m)
float2 _SoftWarpMiddle; // the 64^3 noise's R and G middles, as read (sRGB-decoded)
float3 _SoftPhase;      // the Cumulus noise's drift over Soft's repeat (CloudWind.NoisePhase)

// The Cumulus noise as read, stretched round its middle (CloudSoft: (n - middle) x contrast + 0.5).
float SoftStretch(float n)
{
    return saturate((n - _SoftNoise.y) * _SoftNoise.z + 0.5);
}

// `lod`: the Cumulus noise's mip level at Soft's repeat (CloudShaderParams.NoiseTexel; negative near).
// The fine read's is _SoftWisp.z more and fades out above 0, where it would only shimmer. Not `detailed`
// (the light's looks): a level blurrier, no fine read. `weather`: the map at p; `threshold`: the puffs' cut.
float SoftDensity(float3 p, bool detailed, float lod, float weather, float threshold DEEP_SOFT_IN DEEP_OUT)
{
#ifdef VC_DEEP
    bodyOut = 0.0;
#endif
    float excess = weather - threshold;
    if (excess <= 0.0)
        return 0.0;

    // How big the cloud is here (CloudSoft.Size), and its body at this height: c less how far it is
    // from the widest level, the underside rounding up quickly (Body).
    float size = excess * _SoftShape.x;
    float c = saturate(size);
    float y = p.y - _CloudBottom;
    float h = y / _SoftShape.y;
    float mid = _SoftShape.z;
    float off = h < mid ? (mid - h) / mid : (h - mid) / (1.0 - mid);
    float body = saturate(c - (h < mid ? off * off : off));
    if (body <= 0.0)
        return 0.0;

    // The push: both lookups moved by the 64^3 noise at the Classic layer's lookup.
    float2 push = tex3Dlod(_NoiseTex, float4(p / _NoiseTile - _NoisePhase, 0)).rg - _SoftWarpMiddle;
    float3 uv = (p + float3(push.x, (push.x - push.y) * 0.5, push.y) * _SoftFringe.w) * _SoftNoise.x - _SoftPhase;

    // The carving, eased off deep inside the biggest clouds (c past 1).
    float fill = _SoftCarve.y * saturate((size - 1.0) * _SoftCarve.z);
    float n = SoftStretch(tex3Dlod(_CumulusTex, float4(uv, max(detailed ? lod : lod + 1.0, 0.0))).a);
    float v = body - _SoftNoise.w * (1.0 - fill) * (1.0 - n);

    float wisps = 0.0;
    float f = 0.0;
    if (detailed)
    {
        float fineLod = lod + _SoftWisp.z;
        wisps = saturate(1.0 - fineLod * 0.5);
        [branch]
        if (wisps > 0.0)
        {
            // Strands at the base (the fine puffs' middles carved, their borders left), billows higher.
            f = SoftStretch(tex3Dlod(_CumulusTex, float4(uv * _SoftWisp.y, max(fineLod, 0.0))).a);
            v -= _SoftWisp.x * wisps * (f + (1.0 - 2.0 * f) * saturate(y * _SoftWisp.w));
        }
    }

#ifdef VC_DEEP
    // A light's look at the big shape sees a softer edge (_DeepSoft); off, the carving's softness itself.
    float carve = soft > 0.0 ? _SoftCarve.x / (1.0 + soft * _DeepSoft.z) : _SoftCarve.x;
    float d = saturate(v * carve);
    bodyOut = saturate(v * _DeepBody.y);
#else
    float d = saturate(v * _SoftCarve.x);
#endif

    // The fringe: a faint, see-through edge of strands round every puff.
    if (wisps > 0.0 && _SoftFringe.x > 0.0)
        d = max(d, _SoftFringe.x * wisps * f * f * saturate(1.0 + v * _SoftFringe.y));

    // The puffs out where the map is low fainter (the edge fade).
    return d * (1.0 - _SoftFringe.z * (1.0 - c)) * _SoftShape.w;
}

// `lod` is the mip level of the style's noise (Classic: cloud detail's texture; Cumulus: the
// Cumulus noise, the detail's being _DetailLodShift more; Soft and Mixed: the Cumulus noise at the
// puffs' repeat, the detail's _DetailLodShift more): distant detail averages away instead of aliasing
// (the raymarch works it out from the pixel's footprint, the shadow map from its texel).
// With VC_DEEP, `bodyOut`: how deep in its cloud p is (see _DeepBody); the overload below without it is
// what every other read calls.
float SampleDensityLod(float3 p, bool detailed, float lod DEEP_OUT)
{
#ifdef VC_DEEP
    bodyOut = 0.0;
#endif

    // Curved clouds: everything below measures heights over the curved Earth (the noise rides the curve
    // too). Off, this adds 0.
    p.y = CurveHeight(p);

    float h = (p.y - _CloudBottom) / (_CloudTop - _CloudBottom);
    if (h <= 0.0 || h >= 1.0)
        return 0.0;

    // Curved clouds' far sky: past the ring the map is read in patches, under the fronts (FarLookAt).
    // Inside it, or off, every Far* read below is the plain lookup at uvWeather.
    float2 uvWeather = p.xz / _WeatherTile - _WeatherPhase;
    FarLook look = FarLookAt(p.xz);

    // One copy each of the puffs, the heaps and the layer, the style choosing which run: this function is
    // inlined at every look along a ray, and with a copy of the layer per style CloudRaymarch took 19 of
    // the 20 minutes Unity gives a shader compile (2026-11-06; over it, the build fails).
    // Classic: the layer alone. Cumulus: the heaps and the layer. Soft: the puffs and the layer. Mixed and
    // Auto (2): all three, the type saying which each stretch of sky leans to. Where several are, the denser wins.
    float weather = FarWeather(look, uvWeather);
    float threshold = _Threshold;
    float clouds = 0.0;
#ifdef VC_DEEP
    float body = 0.0;
    float kindBody = 0.0;
    // The light's looks at the big shape see the softer cloud (_DeepSoft); the drawn cloud, never.
    float soft = detailed ? 0.0 : _DeepSoft.x;
#endif
    bool heaps = _CloudStyle > 0.5 && _CloudStyle < 2.5;
    float heapLine = _CumulusShape.x;
    bool layer = true;
    float hLayer = h;
    float lodLayer = lod;

#ifndef VC_LITE
    // Past the ring every noise lookup below reads from its cell's own place (the map's are done: uvWeather, look).
    p.xz += look.noise;

    [branch]
    if (_CloudStyle > 1.5)
    {
        // The puffs. Under the type it tips both cuts and says where the heaps are (nothing of them is read
        // where it does not lean to them). The layer only where the map passes its cut (none at Soft's low
        // intensities: the score is not even read there).
        float puffThreshold = _SoftThreshold.y;
        [branch]
        if (_CloudStyle < 2.5)
        {
            float2 kinds = FarMixRead(look, uvWeather);
            float lean = MixLean(kinds.y);
            float t = MixType(kinds.x, lean);
            threshold = MixThresholdAt(_MixThreshold, t);
            puffThreshold = MixThresholdAt(_SoftThreshold, t);
            heaps = lean > 0.0;
            heapLine = lerp(_MixHeaps.x, _CumulusShape.x, lean);
        }

        clouds = SoftDensity(p, detailed, lod, weather, puffThreshold DEEP_SOFT(soft) DEEP_ARG(body));
        layer = weather > threshold || _FragAmount > 0.0;
    }
#endif

    [branch]
    if (_CloudStyle > 0.5 && (layer || heaps))
    {
        float score = FarScore(look, uvWeather);
        [branch]
        if (heaps)
        {
#ifdef VC_PLUS
            // Cloud variety (CumulusDensity): the stretch and the line's move here; off, neither is read.
            float2 variety = float2(1.0, 0.0);
#ifndef VC_LITE
            [branch]
            if (_VarietyShape.w > 0.0)
            {
                float k = VarietyKind(VarietyAt(look, uvWeather));
                variety = float2(k < 0.0 ? 1.0 + k * _VarietyShape.x : 1.0 + k * _VarietyShape.y,
                                 (k < 0.0 ? -k * _VarietyLine.x : k * _VarietyLine.y) + _VarietyLine.w);
                heapLine += variety.y;
            }
#endif
#endif
            float heap = CumulusDensity(p, max(lod, 0.0), score, heapLine HEAP_PLUS(detailed, lod, variety) DEEP_SOFT(soft) DEEP_ARG(kindBody));
#ifdef VC_DEEP
            body = heap > clouds ? kindBody : body;
#endif
            clouds = max(clouds, heap);
        }

        // Beside its own clouds the layer is thick where the map is high and thin where it is low: variety
        // over kilometres, so a full sky is not one even carpet of the same puffs.
        float thickness = _LayerShape.x * clamp(_LayerShape.y + _LayerShape.z * score, _LayerShape.w, _LayerShapeMax);
        hLayer = (p.y - _CloudBottom) / thickness;
        lodLayer = max(lod + _DetailLodShift, 0.0);
    }

    [branch]
    if (layer && hLayer < 1.0)
    {
        float deck = LayerDensity(p, detailed, lodLayer, hLayer, weather, threshold DEEP_SOFT(soft) DEEP_ARG(kindBody));
#ifdef VC_DEEP
        body = deck > clouds ? kindBody : body;
#endif
        clouds = max(clouds, deck);
    }

#ifdef VC_DEEP
    bodyOut = body;
#endif
    return clouds;
}

#ifdef VC_DEEP
float SampleDensityLod(float3 p, bool detailed, float lod)
{
    float body;
    return SampleDensityLod(p, detailed, lod, body);
}
#endif

float SampleDensity(float3 p, bool detailed)
{
    return SampleDensityLod(p, detailed, 0.0);
}

// ---------------------------------------------------------------------------------------------
// Rain. One definition of WHERE it rains, used by the rain curtains (CloudRaymarch), the
// streaks near the camera (RainDrops) and -- ported to C# in CloudRain.LocalRain -- the rain
// sound and wet roads. Same rule as the density above: never fork it.
//
// It rains where the weather field clears a HIGHER threshold than the clouds' own, i.e. under
// the thickest part of the cover. The C# side picks that threshold from the same solved table
// (the threshold for a smaller coverage), so the rain cells are a subset of the clouds by
// construction: light rain is a few showers under the biggest clouds, heavy rain is
// everywhere there is cloud.
float _RainAmount;       // the game's rain, 0..1
float _RainThreshold;
float3 _RainSlant;       // xz: metres a drop drifts downwind per metre it falls

// How hard it is raining at p, 0..1. Zero above the cloud base.
float SampleRain(float3 p)
{
    // Under the curved base with Curved clouds (it adds 0 off).
    float below = _CloudBottom - CurveHeight(p);
    if (below < 0.0)
        return 0.0;

    // A drop at this height left the cloud base upwind of where it is now, so the curtains
    // lean with the wind exactly as the streaks fall.
    float2 xz = p.xz - _RainSlant.xz * below;
    // Past Curved clouds' ring: the same patches and fronts as the clouds above (the C# twin only looks
    // on the map, inside it).
    float2 uv = xz / _WeatherTile - _WeatherPhase;
    float weather = FarWeather(FarLookAt(xz), uv);
    return _RainAmount * saturate((weather - _RainThreshold) / _Softness);
}

#endif
