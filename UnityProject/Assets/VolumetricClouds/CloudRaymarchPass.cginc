// THE CLOUD PASS: clouds, rain curtains, fog, lightning flashes and the rainbow's arch, one view ray a
// pixel. Included by two shaders, each with its own pragmas:
//
//   CloudRaymarch.shader       the whole of it (VC_FUNNELS: the waterspouts' variant).
//   CloudRaymarchLite.shader   with VC_LITE defined: "Simpler clouds" (Sky/CloudShaders.cs), about 1.4.0's
//                              size and its 11 textures, for a graphics driver that cannot build the whole
//                              of it (a 2017 iMac's Radeon lost the clouds with 1.5's, no message, no log).
//                              Left out: Smoother clouds, Curved clouds and the far sky, the Soft and Mixed
//                              styles, the empty-sky skip, the bolt map, the painted sky, fog
//                              in valleys and over water, the funnels. The C# side switches every one of
//                              them off while it is drawn (CloudShaders.Lite), so the light shader is never
//                              asked for what it cannot do, and the shadow map (CloudShadowMapLite) agrees.
//
// Both have _VCProbe: 1 makes the fragment write one known colour, so CloudShaders can draw it once
// into a tiny target and read it back -- whether this machine's driver really runs the program, which
// Shader.isSupported does not say on Metal (the GPU's own compile comes when it is first drawn).
//
// The density is CloudCommon's (invariant 1): one function, compiled with or without the parts the light
// shader leaves out; with those parts off it computes the same numbers either way.

#include "UnityCG.cginc"
// The waterspouts' variant draws the air alone, never the clouds (CloudVolume.UpdateParts: only the air's material has the
// keyword, its _DrawPart 2), so the clouds' march is left out of it (1.7.0). With both in one program it was the one that
// ran into Unity's limit on a shader's compile time.
#if defined(VC_FUNNELS) && !defined(VC_LITE)
#define VC_AIR_ONLY
#endif
// Light through clouds (Sky/DeepLight.cs): CloudCommon keeps how deep in its cloud each density read was, in
// the whole cloud pass's extras variant only (VC_PLUS, CloudRaymarch.shader; never the light shader; nothing
// else that includes CloudCommon defines it). Without the extras the pass has none of its code.
#if defined(VC_PLUS) && !defined(VC_LITE)
#define VC_DEEP 1
#endif
#include "CloudCommon.cginc"
// The distance fade, the rain curtains, the fog and the jitter (CloudMedia.cginc).
#include "CloudMedia.cginc"
// Where the lightning bolts are: BoltStop (1.5.0). Not in the light shader: there a cloud far behind a
// bolt covers it, as before 1.5.0.
#ifndef VC_LITE
#include "LightningBoltMap.cginc"
#endif

float _VCProbe;         // 1: write PROBE_COLOUR and nothing else (Sky/CloudShaders.cs)
#define PROBE_COLOUR float4(0.25, 0.5, 0.75, 1.0)

// Three savings on the cloud march (2026-11-07), measured together at 15-20% of a frame for under 1/255
// on average. Simpler clouds keep the march they were checked with.
// FAR_LIGHT: past this many metres a pixel is wider than the sun's first looks: SunDepth starts at its
// 24 m stretch and the sky light looks up once.
// DEEP_LIGHT: a lit step behind less than this share of the ray's light takes the step before's light.
// MARCH_STOP: the march ends with this much of the ray left (MarchCloudsRaw stretches it to 0).
#define FAR_LIGHT 8000.0
#define DEEP_LIGHT 0.1
// MIN_STEP (2026-11-17; not the light shader): the march's shortest step, in metres.
#define MIN_STEP 15.0
// Softer cumulus (2026-11-17, extras' program only, with the row on): a lit step under this share of the heaps' full
// density takes the far light and the sky's look of the last thick lit step (see the march); and from this much of
// the ray's light left a step takes the step before's light (DEEP_LIGHT's 0.1 otherwise).
#define HEAP_THIN_LIGHT 0.5
#define HEAP_DEEP_LIGHT 0.2
#ifdef VC_PLUS
// (2026-11-18) A thin step right after a thin step that worked out its light takes that light, while the march's
// steps are no longer than this many metres (CloudStyle.SoftThinHold; 0: never): every other thin step of a run
// looks at the sun.
float _HeapThinHold;
static bool heapThinLight = false;  // this step's light is a thin step's (set by the march around CloudRadiance)
static bool heapAboveKept = false;  // the ray has had a thick lit step: heapAbove is its cloud above
static float heapAbove = 0.0;
#endif
#ifdef VC_LITE
#define MARCH_STOP 0.02
#else
#define MARCH_STOP 0.05
#endif

// The stretch of ray the fog's step count (Quality^2 / 160) is set for: 9 km, as far as
// the fog went until its distance became a setting. A longer stretch gets more steps.
#define FOG_STEP_STRETCH 9000.0

// Rain and fog together (1.6.2, MarchRainThroughFog): the fog's march notes where its transmittance first falls
// under each of these, so the rain is laid into the fog's light where it is (bright in a sunlit gap, dim under
// the shower's own cloud), not into its mean. 0 = a break not used.
#define FOG_BREAK_T float3(0.7, 0.4, 0.15)
#define LUMINANCE float3(0.2126, 0.7152, 0.0722)

sampler2D_float _CameraDepthTexture;

float _Steps;
float _UseDepth;

// Which part of the picture this draw makes (Sky/CloudVolume.cs, 1.3.0): 0 = all of it,
// 1 = the clouds alone, 2 = the air under them alone (rain, fog, the rainbow's arch).
// With the camera under the cloud base the clouds are drawn on their own BEFORE the
// city's see-through objects and the air after them, as two blends that make exactly
// Over(lower, clouds) below: power lines, halos and smoke are never behind a cloud from
// there, but drawn under the one pass they had the whole cloud behind them painted over
// them (the author: the clouds "blend" with the power lines).
float _DrawPart;

// SMOOTHER CLOUDS (Sky/CloudTemporal.cs, 1.5.0): the clouds marched into a half-size target just
// before the main camera draws (mode 1), blended with the last frames' (mode 2), and read back by
// the camera's own draw (mode 0 with _TemporalOn) wherever nothing of the scene stands inside the
// cloud slab and no bolt shows. Modes 1 and 2 draw a quad over the target, not the box.
float _TemporalMode;        // 0 = the camera's draw, 1 = march into the target, 2 = blend
float _TemporalOn;          // mode 0: 1 while there is a blend to read -- by the camera standing at
                            // _TemporalEye only (the main camera): any other marches
sampler2D _TemporalTex;     // mode 0: the blend; mode 2: this frame's march (rgb = light,
                            // a = 1 - transmittance, before the distance fade)
float4x4 _TemporalVP;       // mode 0: the view-projection it was marched with (OpenGL convention)
float4 _TemporalCorner0;    // modes 1, 2: the camera's rays (world, not normalised) at the target's
float4 _TemporalCorner1;    // corners (0, 0), (1, 0), (0, 1), (1, 1); mode 1's moved by this frame's
float4 _TemporalCorner2;    // sub-texel shift
float4 _TemporalCorner3;
float4 _TemporalEye;        // modes 1, 2: xyz = the camera; w = the target's up (+1 / -1)
float4 _TemporalSize;       // modes 1, 2: the target's width, height, 1 / width, 1 / height
float _TemporalJitter;      // mode 1: this frame's shift of the march's jitter, 0..1
// Mode 2 reads two targets, and a pass has 16 samplers: the clouds, fog, rain, bolt and rainbow
// take 14, _TemporalTex the 15th. So the blend reads this frame's march through _TemporalTex and
// the blend until last frame through the rainbow's _BowTex, which it never reads as the rainbow
// (Sky/CloudTemporal sets both on its own material; the camera's draw keeps its own).
float4x4 _TemporalPrevVP;   // mode 2: last frame's view-projection
float4 _TemporalParams;     // mode 2: x = how much of the last frames is kept (0: none), yz = how far
                            // the clouds drifted since then (m, x and z)
// THE SMALLER MARCH (2026-11-18, Sky/CloudTemporal.cs UpFactor): the march's target smaller than the blend's by
// _TemporalUp.z each way (1: the same size, and everything below as it was). Each frame's march is moved by a
// different part of one of its texels (the R2 walk it always had), so over a few frames its rays land on every
// pixel of the blend in turn: a pixel takes much of a ray that lands on it and little of one that lands beside it,
// and the blend builds up the detail of a march of its own size from marches a quarter of the pixels.
float4 _TemporalUp;         // mode 2: xy = this frame's shift of the march, in its texels; z = the factor; w = how
                            // many times the usual share of this frame a ray right on the pixel gives
float4 _TemporalUp2;        // mode 2: x = how fast that falls with the ray's distance from the pixel (exp(-x d^2), d
                            // in the blend's pixels), y = the least of it (a ray far off), z = the variance clip's
                            // width, times the usual; w (1.6.1) = while a lightning flash is alight, the keep where
                            // the flash changed the clouds (0: no flash)
// (2026-12-14) What replaces the past as it is given up: a smooth read of this frame's march, never the raw ray, and
// the clip box round the pixel rather than round the nearest march texel (Sky/CloudTemporal.cs SoftGain, UpSoftGain,
// UpSmooth, UpOwnBox). All zeros (also what a DLL from before it gives, which never sets it) = the blend as it was.
float4 _TemporalSoft;       // mode 2: x = the march at the blend's size: how much faster the share given up comes from
                            // the 3x3 tent instead of the ray; y = the smaller march: how fast, as the past is given up,
                            // the pixel the ray landed on stops taking most of the frame from that ray and every pixel
                            // takes the same share from the smooth read (0: never); z = the smaller march: how much of
                            // that smooth read is the nine-texel B-spline rather than the bilinear read (0..1); w = the
                            // smaller march: how far the clip box's centre moves from the nearest texel's 3x3 mean to
                            // the pixel's own smooth value as the three depths disagree (0: not at all)
float4 _TemporalSoft2;      // mode 2 (2026-12-14): x (UpSoftKeep) = the smaller march, y (SoftKeep) = the march at the
                            // blend's size: ADDED to the least share of the usual keep that is held while the three
                            // depths disagree (0.55; so 0.15 makes it 0.70); z (UpSmoothBox) = the smaller march: how far
                            // the clip box becomes the pixel's own (its smooth value and the spread round it) as the
                            // depths disagree (0: not at all); w (UpSmoothBoxWide) = that own box widened, 1 + w times
                            // (0: as wide as the usual box). All zeros (also a DLL that never sets it) = as before.

float3 _SunColor;      // (_SunDir, towards the light, is in CloudMedia)
float3 _AmbientColor;
#ifndef VC_LITE
// The horizon haze (1.7.0, Sky/HorizonHaze.cs): x = its strength (0: nothing of it runs), y = how closed the sky
// is, 0..1, z = the ray's height (dir.y) where it is gone, w = the air's light against the clouds'.
float4 _HorizonHaze;
#endif

// Lightning: point sources INSIDE the cloud layer (CloudLightning.cs). The clouds
// only ever knew the sun, the moon and the ambient, so the game's strikes lit the
// whole city and left the sky dark.
#define MAX_FLASHES 4
float _FlashCount;
float4 _FlashPos[MAX_FLASHES];     // xyz world position, w = reach in metres
float4 _FlashColor[MAX_FLASHES];   // rgb, already scaled by this frame's flicker

// Night glow: a small, even, pale luminance on the underside of the clouds, which
// is how clouds over settled land look at night -- lit faintly from below by
// diffuse skyglow, not black. Deliberately NOT derived from where the city is: a
// first version projected a map of the buildings onto the cloud base in sodium
// orange, and an orange slab following the street plan looked "very weird".
float3 _NightGlow;         // colour * strength * how much it is night; 0 by day

// The city's lights, as the fog sees them (FogLampMap + FogLamps.shader): a map,
// centred on the camera, of the light each lamp and vehicle sheds into the air
// round it. Globals, set in the same frame as the map is drawn, so the two can
// never disagree about where the map is.
sampler2D _VCLampMap;      // rgb = light, a = luminance x the altitude it comes from
float4 _VCLampMapRect;     // xy = minimum corner (world xz), z = 1 / size
float4 _VCLampParams;      // x = strength, y = 3 / R^2, z = 1 while on, w = how far out

sampler2D _CloudShadowTex; // CloudShadowMap: light reaching the ground, 1 - darkness .. 1
float _ShadowAvailable;
float3 _ShadowOrigin;
float3 _ShadowRight;
float3 _ShadowUp;
float _ShadowSize;
float _ShadowDarkness;

// The rainbow (Sky/Rainbow.cs, Sky/RainbowTable.cs, 1.3.0): its colours by the angle from
// the point opposite the sun, one row per colour (R, G, B, an empty fourth), the value
// in every channel of a LINEAR texture and read from alpha, never sRGB-decoded.
sampler2D _BowTex;
float4 _BowParams;     // x = the table's width per radian, y = what 1.0 in it stands for,
                       // z = 1 while a bow can show (0: nothing of it runs),
                       // w = the height of the ground the arch stands on
float3 _BowSun;        // the cloud's sun, untinted like the rain's, x the Rainbows setting
                       // x how far the arch is in
float4 _BowArch;       // the arch (Sky/RainbowArch.cs): xyz = the spot it is seen from,
                       // w = how far from it it stands

struct v2f
{
    float4 pos : SV_POSITION;
    float3 worldPos : TEXCOORD0;
    float4 screenPos : TEXCOORD1;
};

v2f vert(appdata_base v)
{
    v2f o;

#ifdef VC_LITE
    // The box alone: no Smoother clouds here.
    float4 boxPos = UnityObjectToClipPos(v.vertex);
    o.pos = boxPos;
    o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
    o.screenPos = ComputeScreenPos(boxPos);
#else
    // Smoother clouds' passes: a quad whose corners are 0..1 over the half-size target, the
    // camera's rays between them (Sky/CloudTemporal.cs). Its up as GL.GetGPUProjectionMatrix
    // says the target has it (probed in the 5.6 editor, 2026-10-12: -1 on D3D11), so a texel
    // written at uv is read back at uv.
    //
    // Both outputs are made and one is picked, each written once: NO early return. 1.5.0 returned
    // from inside the quad's branch, and under OpenGL (NVIDIA, Linux and -force-glcore alike) the
    // box's outputs then reached the pixels divided by w -- every ray pointed straight down, and
    // no cloud showed (issue #2; reproduced in the 5.6 editor under -force-glcore, 2026-10-21).
    bool quad = _TemporalMode > 0.5;
    float2 uv = v.vertex.xy;
    float4 quadPos = float4(uv.x * 2.0 - 1.0, (uv.y * 2.0 - 1.0) * _TemporalEye.w, 0.5, 1.0);
    float3 quadWorld = _TemporalEye.xyz + lerp(lerp(_TemporalCorner0.xyz, _TemporalCorner1.xyz, uv.x),
                                               lerp(_TemporalCorner2.xyz, _TemporalCorner3.xyz, uv.x), uv.y);
    float4 boxPos = UnityObjectToClipPos(v.vertex);

    o.pos = quad ? quadPos : boxPos;
    o.worldPos = quad ? quadWorld : mul(unity_ObjectToWorld, v.vertex).xyz;
    o.screenPos = quad ? float4(uv, 0.0, 1.0) : ComputeScreenPos(boxPos);
#endif
    return o;
}

float HenyeyGreenstein(float cosTheta, float g)
{
    float g2 = g * g;
    return (1.0 - g2) / pow(1.0 + g2 - 2.0 * g * cosTheta, 1.5);
}

// Cloud detail's light (Sky/CloudDetail.cs; only while _DetailAmount > 0).
float4 _DetailLight;    // x, y, z = Wrenninge's a, b, c; w = the gain that keeps a
                        // side-lit sunny face as bright as the light below made it
                        // (_DetailLight2, the rest of it, is in CloudMedia.cginc,
                        // with CloudLod, which reads its lod offset)

// The Cumulus style's light (Sky/CloudStyle.cs; only while _CloudStyle > 0: Mixed and Soft too): EVE-Redux
// V5's four phase lobes -- two of single scattering (the silver lining), two of multiple
// scattering (the soft glow deep inside, through a reduced extinction).
float4 _CumulusLight;   // x = the multiple scattering's share of the extinction, y = the
                        // gain that keeps a side-lit sunny face as bright as before,
                        // z = the single lobes' cap, w = 1 / the span the sky light's
                        // height is measured over
float4 _CumulusLobes;   // strengths: single 1, single 2, multiple 1, multiple 2
float4 _CumulusLobeG;   // their eccentricities, in the same order

// SUNLIGHT THROUGH THE CLOUDS (Sky/LightThrough.cs; only while _LightThrough.x > 0): the
// multiple-scattering light falls off no faster than 1 / (1 + k tau)^2, so thin and
// middling cloud glows with the sun behind it and a thick deck's far side stays dark.
// Never darker than without it; tau = 0, a sunlit face, unchanged.
float4 _LightThrough;   // x = amount (0 = off), y = k

float Soak(float transmittance, float tau)
{
    float tail = 1.0 / (1.0 + _LightThrough.y * tau);
    return transmittance + _LightThrough.x * (max(transmittance, tail * tail) - transmittance);
}

#ifndef VC_LITE
// LIGHT THROUGH CLOUDS (Sky/DeepLight.cs; only while _DeepLight.x > 0; never in the light shader). Against a
// path tracer through these same clouds the light above stops in a thin shell: the body of a cloud is about four
// times too dark and a cloud with the sun behind it stays grey. Three things, none of which reads a texture:
// a slow light that builds up a couple of optical depths in and then falls off as 1 / (1 + k tau) (the light a
// real cloud is full of), never under the light above; the scattered light dimmed towards a cloud's edge (bounced
// light needs cloud around it: CloudCommon's body), which shades a cloud like a lit ball -- so the outer skin of
// a lit face IS dimmer than before; and a middle lobe towards the sun for thin and middling cloud, which adds
// nothing side-on.
float4 _DeepLight;      // x = the slow light's share (0: off, nothing of this runs), y = its k, z = 1 / the optical
                        // depth it builds up over, w = the scattered light at a cloud's very edge (1: not dimmed)
float4 _DeepLight2;     // the middle lobe: x = its weight, y = its g, z = how fast it dies (x tau), w = its value
                        // side-on, taken off (only what it adds towards the sun)
#endif

// THE LIGHT IN THE SHADE (Sky/CloudShade.cs), on the same two lights: the sky light at the
// base as a share of the top's (0.45 before), and the sunlit ground's light on the
// undersides, strongest at the base, none at the top (Frostbite's ground ambient).
float4 _ShadeLight;     // x = the sky light at the base (0.45 = as before), y = the ground's
                        // light as a share of _SunColor (0 = none)

// The sky light at height hSky, before its occlusion by the cloud above.
float3 ShadeSky(float hSky)
{
    return _AmbientColor * (_ShadeLight.x + (1.0 - _ShadeLight.x) * hSky);
}

// SUNSET LIGHT (Sky/SunsetLight.cs; only while _SunsetEdge.w > 0, round sunset and sunrise):
// the Earth's shadow. A point y metres up still sees the sun sqrt(2 y / R) radians under the
// horizontal, so the tops stay lit after the bases. 1 while the sun is up for it, 0 once
// it has set for it, smooth over the sun's disc.
float4 _SunsetEdge;     // x + y sqrt(y - z) = the edge's 0..1; w = how much of it is used

float EarthShadow(float y)
{
    float e = saturate(_SunsetEdge.x + _SunsetEdge.y * sqrt(max(y - _SunsetEdge.z, 0.0)));
    return 1.0 - _SunsetEdge.w * (1.0 - e * e * (3.0 - 2.0 * e));
}

// A forward peak (silver linings towards the sun, capped so the rim cannot blow out)
// over a weak back lobe; octave c flattens both (Wrenninge 2013).
float DetailPhase(float cosTheta, float c)
{
    return 0.75 * min(HenyeyGreenstein(cosTheta, 0.8 * c), 10.0)
         + 0.25 * HenyeyGreenstein(cosTheta, -0.3 * c);
}

// The sun's optical depth at p: seven stretches towards it, 0-6-12-24 m read WITH the
// detail (the small billows shading each other), then four growing ones out to about
// the layer's thickness from the big shape only. Under Soft and Mixed only the first is read
// with the detail (their cost, 2026-10-17: offline under 0.5/255 from all three, at 100%).
// `far` (past FAR_LIGHT): the first three stretches as one, from the big shape only.
// 2026-11-17: everywhere but the light shader the first three stretches are one look (0-24 m, at 12 m), read with the
// detail unless far. The picture moved under 0.02/255 on average at Glow 100 and under 0.5/255 at 150 (Classic, Cumulus,
// Soft, Auto; day, a low sun, night), for a third of the sun's looks fewer. Simpler clouds keep the three.
float SunDepth(float3 p, float lod, bool far)
{
    float tau = 0.0;
    float prev = 0.0;
#ifdef VC_LITE
    float s = far ? 24.0 : 6.0;
    int first = far ? 2 : 0;
    int detailedLooks = far ? 0 : (_CloudStyle > 1.5 ? 1 : 3);
#else
    float s = 24.0;
    int first = 2;
    int detailedLooks = far ? 0 : 3;
#endif

    // (2026-11-18, tried and taken out: a thin step's five looks as two over the same reach. The undersides came out
    // lit -- 5.7/255 on average looking up, 40% of the pixels off by over 2/255: one look per 800 m misses the cloud's
    // body above.)
    [loop]
    for (int k = first; k < 7; k++)
    {
        float segment = s - prev;
        tau += SampleDensityLod(p + _SunDir * (prev + segment * 0.5), k < detailedLooks, lod) * segment;
        prev = s;
        s *= k < 2 ? 2.0 : _DetailLight2.y;
    }

    return tau * _Absorption;
}

// How much sunlight reaches p: a short march towards the light.
float SunTransmittance(float3 p)
{
    const int LIGHT_STEPS = 5;
    float stepLen = (_CloudTop - _CloudBottom) * 0.11;
    float sum = 0.0;

    for (int i = 1; i <= LIGHT_STEPS; i++)
    {
        // Lengthening steps: nearby detail matters, the far end only has to
        // know "is there a lot of cloud in the way".
        float3 lp = p + _SunDir * stepLen * (float)i * (0.6 + 0.2 * (float)i);
        sum += SampleDensity(lp, false);
    }

    float depth = sum * stepLen * _Absorption;
    // Beer plus a slower-falling term so thick clouds keep some interior
    // light instead of going pitch black.
    return max(exp(-depth), 0.7 * exp(-depth * 0.25));
}

// Light reaching p from the lightning sources. An inverse-square core, softened so
// the source itself never blows out, times an exponential reach standing in for
// the cloud the light has to cross. There is no march towards the source: the
// cloud between the glow and the CAMERA already dims it, because this is added to
// the radiance inside the front-to-back march -- which is what makes a flash read
// as coming from within the cloud rather than painted on it.
float3 Lightning(float3 p)
{
    float3 sum = 0;

    for (int k = 0; k < MAX_FLASHES; k++)
    {
        if ((float)k >= _FlashCount)
            break;

        float reach = _FlashPos[k].w;
        float r = length(p - _FlashPos[k].xyz);
        float core = reach * 0.2;
        sum += _FlashColor[k].rgb * (exp(-r / reach) / (1.0 + (r * r) / (core * core)));
    }

    return sum;
}

// Direct sun reaching p through the clouds, 0..1, from the same map that shadows
// the ground: CloudShadowMap marches one sun ray per texel, and every point on a
// sun ray shares its texel, so this is exact for anything below the clouds. The
// map stores 1 - darkness .. 1; undo that, or the shafts would only be as strong
// as the ground shadows are set to be.
float SunShaft(float3 p)
{
    if (_ShadowAvailable < 0.5)
        return 1.0;

    float3 rel = p - _ShadowOrigin;
    float2 uv = float2(dot(rel, _ShadowRight), dot(rel, _ShadowUp)) / _ShadowSize + 0.5;
    float lit = tex2Dlod(_CloudShadowTex, float4(uv, 0, 0)).r;
    return saturate((lit - (1.0 - _ShadowDarkness)) / max(_ShadowDarkness, 0.01));
}

// SunShaft for the rainbow, which is only drawn with the map there: nothing where the
// map has no answer. Past its tile (26 km round the map's centre) the lookup would wrap
// onto the far side of the city and light a drop that is in shadow, or darken a lit one.
float BowShaft(float3 p)
{
    float3 rel = p - _ShadowOrigin;
    float2 uv = float2(dot(rel, _ShadowRight), dot(rel, _ShadowUp)) / _ShadowSize + 0.5;
    float2 inside = saturate((0.5 - abs(uv - 0.5)) * 40.0);
    float lit = tex2Dlod(_CloudShadowTex, float4(uv, 0, 0)).r;
    return saturate((lit - (1.0 - _ShadowDarkness)) / max(_ShadowDarkness, 0.01)) * inside.x * inside.y;
}

// The rainbow's colours at an angle from the point opposite the sun (a brighter sky inside
// the bow, violet to red at 40.6-42.5 degrees, the dark band, the reversed secondary at
// 50-53.5), for a direction at cosTheta to the sun, times the light. Nothing beyond the table.
float3 BowColour(float cosTheta)
{
    float3 colour = 0;
    float u = acos(clamp(-cosTheta, -1.0, 1.0)) * _BowParams.x;
    if (u < 1.0)
    {
        colour = float3(tex2Dlod(_BowTex, float4(u, 0.125, 0, 0)).a,
                        tex2Dlod(_BowTex, float4(u, 0.375, 0, 0)).a,
                        tex2Dlod(_BowTex, float4(u, 0.625, 0, 0)).a) * (_BowParams.y * _BowSun);
    }

    return colour;
}

// THE RAINBOW ARCH (Sky/Rainbow.cs, Sky/RainbowArch.cs, 1.3.0): the bow a spot on the ground
// sees, drawn on a thin shell round that spot, so it stands fixed in the world and stays
// sharp from every camera. (A bow per camera followed the camera -- "on the camera lens";
// one pinned inside the rain smeared from anywhere but the spot.) Where this ray crosses
// the shell: two distances, -1 for none.
float2 ArchCrossings(float3 origin, float3 dir)
{
    float3 l = origin - _BowArch.xyz;
    float b = dot(l, dir);
    float c = dot(l, l) - _BowArch.w * _BowArch.w;
    float disc = b * b - c;
    float2 t = -1.0;
    if (disc > 0.0)
    {
        float root = sqrt(disc);
        t = float2(-b - root, -b + root);
    }

    return t;
}

// The arch's light at a crossing t (before tEnd, where the scene or the rain ends): its
// colour at that point's angle from the spot's antisolar axis, times what the spot sees
// along its line of sight through it -- rain (the curtains' own unevenness and distance
// fade) the sun reaches, read at four depths round the shell (RainbowArch.Depths) between
// the arch's ground (_BowParams.w) and the cloud base -- fading out as the camera goes
// round behind it. Read at the shell alone, it was cut off sharp along the edge of every
// cloud shadow crossing it ("the rainbow is rendering 'behind' some clouds").
float3 ArchLight(float3 origin, float3 dir, float t, float tEnd)
{
    float3 light = 0;
    if (t > 0.0 && t < tEnd)
    {
        float3 p = origin + dir * t;
        float3 v = (p - _BowArch.xyz) / _BowArch.w;
        float3 colour = BowColour(dot(v, _SunDir));
        if (max(colour.r, max(colour.g, colour.b)) > 1e-6)
        {
            float lit = 0.0;
            float count = 0.0;
            [unroll]
            for (int k = 0; k < 4; k++)
            {
                float3 q = _BowArch.xyz + v * (_BowArch.w * (0.6 + (float)k * (0.8 / 3.0)));
                if (q.y > _BowParams.w && q.y < _CloudBottom)
                {
                    count += 1.0;
                    float rain = RainSigma(q, t) / max(_RainShaftDensity * _RainAmount, 1e-9);
                    lit += BowShaft(q) * min(rain, 1.5);
                }
            }

            float see = smoothstep(0.0, 0.5, dot(dir, v));
            light = colour * (see * lit / max(count, 1.0));
        }
    }

    return light;
}

// What the light of a cloud depends on along one view ray: its phases.
struct RayLight
{
    float phase;
    float3 octaves;
    float2 lobes;
    float mid;      // Light through clouds: the middle lobe, what it adds towards the sun
};

RayLight LightAlong(float cosTheta)
{
    RayLight r;

    // Mostly isotropic with a forward lobe: gives the bright rim towards the
    // sun without leaving clouds black everywhere else.
    r.phase = 0.65 + 0.35 * min(HenyeyGreenstein(cosTheta, 0.55), 5.0);

    // Cloud detail: three octaves of multiple scattering, each dimmed by a, reaching
    // deeper (extinction x b) and scattering more evenly (phase flattened by c) --
    // bright surfaces, soft insides, real shade. Their phases depend on the ray only.
    r.octaves = 0;
    if (_DetailAmount > 0.0)
    {
        float a = _DetailLight.x;
        float c = _DetailLight.z;
        r.octaves = float3(DetailPhase(cosTheta, 1.0), a * DetailPhase(cosTheta, c),
                           a * a * DetailPhase(cosTheta, c * c)) * _DetailLight.w;
    }

    // The Cumulus style: its lobes depend on the ray only (CloudStyle.Single/Multiple).
    r.lobes = 0;
    if (_CloudStyle > 0.5)
    {
        float single = _CumulusLobes.x * HenyeyGreenstein(cosTheta, _CumulusLobeG.x)
                     + _CumulusLobes.y * HenyeyGreenstein(cosTheta, _CumulusLobeG.y);
        float multiple = _CumulusLobes.z * HenyeyGreenstein(cosTheta, _CumulusLobeG.z)
                       + _CumulusLobes.w * HenyeyGreenstein(cosTheta, _CumulusLobeG.w);
        r.lobes = float2(min(single, _CumulusLight.z), multiple) * _CumulusLight.y;
    }

    // Light through clouds: the middle lobe, less its value side-on, through the lobes' gain.
    r.mid = 0;
#ifndef VC_LITE
    if (_DeepLight2.x > 0.0)
        r.mid = max(HenyeyGreenstein(cosTheta, _DeepLight2.y) - _DeepLight2.w, 0.0) * _CumulusLight.y;
#endif

    return r;
}

// The light a cloud at p sends along the ray (before its density). `far`: p is past FAR_LIGHT. With VC_DEEP,
// `bodyLit`: how deep in its cloud p is (SampleDensityLod's bodyOut there; the overload below without it, for
// the funnels' base, takes 1).
#ifdef VC_DEEP
float3 CloudRadiance(float3 p, float lod, RayLight r, bool far, float bodyLit)
#else
float3 CloudRadiance(float3 p, float lod, RayLight r, bool far)
#endif
{
#ifdef VC_PLUS
    // Softer cumulus: the looks below read the heaps without their fray (CloudCommon heapLightLook).
    heapLightLook = true;
#endif
    bool detail = _DetailAmount > 0.0;
    bool cumulus = _CloudStyle > 0.5;

    // Sunlight through the clouds (Soak), on both lights below.
    bool soak = _LightThrough.x > 0.0;

    // Its height over the curved Earth with Curved clouds (p.y without).
    float y = CurveHeight(p);
    float h = saturate((y - _CloudBottom) / (_CloudTop - _CloudBottom));

    // Undersides get less sky light than tops. (A Cumulus cloud's height is
    // measured over the whole span its curve runs over, not over the part
    // the march covers.)
    float hSky = cumulus ? saturate((y - _CloudBottom) * _CumulusLight.w) : h;
    float3 ambient = _AmbientColor * (0.45 + 0.55 * hSky);
    float3 sunColor = _SunColor;
    // Sunset light's Earth shadow, on every light's sun.
    if (_SunsetEdge.w > 0.0)
        sunColor *= EarthShadow(y);
    float3 radiance;
    if (cumulus)
    {
        float tau = SunDepth(p, lod, far);
        float multipleT = exp(-tau * _CumulusLight.x);
        if (soak)
            multipleT = Soak(multipleT, tau);
        float sunLit = r.lobes.x * exp(-tau) + r.lobes.y * multipleT;
#ifdef VC_DEEP
        // Light through clouds (see _DeepLight).
        [branch]
        if (_DeepLight.x > 0.0)
        {
            float slow = _DeepLight.x * (1.0 - exp(-tau * _DeepLight.z)) / (1.0 + _DeepLight.y * tau);
            float scattered = max(multipleT, exp(-tau * _CumulusLight.x) + slow);
            sunLit = r.lobes.x * exp(-tau)
                   + r.lobes.y * scattered * lerp(_DeepLight.w, 1.0, bodyLit)
                   + _DeepLight2.x * r.mid * (1.0 - exp(-tau)) * exp(-_DeepLight2.z * tau);
        }
#endif

        // The sky light is blocked by the cloud above: two looks straight up (one, for both, when far).
        // 2026-11-17: everywhere but the light shader one look, at 60 m, for both (as far did): the picture moved under
        // 0.25/255 on average, worst 8 px block 1.8/255 (Classic, Cumulus, Soft, Auto; day, a low sun, night).
#ifdef VC_PLUS
        // Softer cumulus: a thin step takes the cloud above of the last thick lit step of its ray (heapThinLight).
        float above = heapAbove;
        [branch]
        if (!(heapThinLight && heapAboveKept))
            above = SampleDensityLod(p + float3(0.0, 60.0, 0.0), false, lod) * 90.0;
        if (!heapThinLight)
        {
            heapAbove = above;
            heapAboveKept = true;
        }
#elif !defined(VC_LITE)
        float above = SampleDensityLod(p + float3(0.0, 60.0, 0.0), false, lod) * 90.0;
#else
        float above = SampleDensityLod(p + float3(0.0, 60.0, 0.0), false, lod) * 60.0;
        [branch]
        if (far)
            above *= 1.5;
        else
            above += SampleDensityLod(p + float3(0.0, 15.0, 0.0), false, lod) * 30.0;
#endif
        radiance = sunColor * sunLit + ShadeSky(hSky) * exp(-above * _Absorption * _DetailLight2.x);
        if (_ShadeLight.y > 0.0)
            radiance += sunColor * (_ShadeLight.y * (1.0 - hSky) * (1.0 - hSky));
#ifndef VC_LITE
        // Mixed and Auto: puffs and heaps side by side, each at its own light level.
        radiance *= MixLight(p);
#endif
    }
    else if (detail)
    {
        float tau = SunDepth(p, lod, far);
        float b = _DetailLight.y;
        float octave1T = exp(-tau * b);
        float octave2T = exp(-tau * b * b);
        if (soak)
        {
            octave1T = Soak(octave1T, tau);
            octave2T = Soak(octave2T, tau);
        }
        float sunLit = r.octaves.x * exp(-tau) + r.octaves.y * octave1T + r.octaves.z * octave2T;

        // The sky light is blocked by the cloud above: two looks straight up (2026-11-17: one, at 60 m, but in the
        // light shader; as the heaps' above).
#ifdef VC_LITE
        float above = SampleDensityLod(p + float3(0.0, 15.0, 0.0), false, lod) * 30.0
                    + SampleDensityLod(p + float3(0.0, 60.0, 0.0), false, lod) * 60.0;
#else
        float above = SampleDensityLod(p + float3(0.0, 60.0, 0.0), false, lod) * 90.0;
#endif
        radiance = sunColor * sunLit + ShadeSky(hSky) * exp(-above * _Absorption * _DetailLight2.x);
        if (_ShadeLight.y > 0.0)
            radiance += sunColor * (_ShadeLight.y * (1.0 - hSky) * (1.0 - hSky));

        // A low amount: the old light (detail off's, below) handed over to this
        // one, as the old break-up is in CloudCommon -- no step at 0%.
        if (_DetailLight2.w < 1.0)
            radiance = lerp(sunColor * SunTransmittance(p) * r.phase + ambient, radiance, _DetailLight2.w);
    }
    else
    {
        radiance = sunColor * SunTransmittance(p) * r.phase + ambient;
    }

    if (_FlashCount > 0.5)
        radiance += Lightning(p);

    // It comes from below: strongest on the base, gone by the top.
    radiance += _NightGlow * ((1.0 - h) * (1.0 - h));

#ifdef VC_PLUS
    heapLightLook = false;
#endif
    return radiance;
}

#ifdef VC_DEEP
float3 CloudRadiance(float3 p, float lod, RayLight r, bool far)
{
    return CloudRadiance(p, lod, r, far, 1.0);
}
#endif

// The waterspouts' funnels (1.5.0): marched in the air with the rain and the fog,
// and lit where they meet the base by the clouds' own light there (CloudRadiance, above).
#ifdef VC_FUNNELS
#include "FunnelShape.cginc"
#endif

#ifndef VC_LITE
// CURVED CLOUDS (trial, 2026-10-23, Sky/CurvedClouds.cs; its Slab is this one's C# twin). The roots
// of a t^2 + b t + c = 0, the smaller first, in the stable form (a is tiny: b +- the root of the
// discriminant would cancel); (1e10, 1e10) when there are none.
float2 CurveRoots(float a, float b, float c)
{
    float disc = b * b - 4.0 * a * c;
    if (disc < 0.0)
        return float2(1e10, 1e10);

    float q = -0.5 * (b + (b >= 0.0 ? 1.0 : -1.0) * sqrt(disc));
    q = b >= 0.0 ? min(q, -1e-12) : max(q, 1e-12);
    float r1 = c / q;
    float r2 = q / a;
    return float2(min(r1, r2), max(r1, r2));
}

// Where the ray is in the layer over the curved Earth. Its height over it is a t^2 + b t + h0
// (centred on the map's centre, as CurveHeight), so the base, the top and the ground are three
// pairs of roots. It enters where it is first in the layer and leaves where it first leaves it
// -- out of the top, or under the base (a ray that comes back up beyond the deck's horizon is not
// marched again) -- and never past the ground: beyond the map there is no scene to stop it. Out to
// the reach (_MaxDistance: CurvedClouds.Reach). tExit <= tEnter: not at all.
// While Light and Shade carries the sky on below the horizon, what lies past the map's edge is sky, so
// the ground stops only rays that come down on the map (_CurveFade.w, CurvedClouds.MapEdge; 0: every
// ray). The others run on and meet the base further out: the clouds carry on past the curved
// ground's horizon, with no line there, down to the map's edge. Rays that end on the map stay
// unmarched: Smoother clouds' march would pay for every pixel of the city otherwise.
void CurvedSlab(float3 origin, float3 dir, inout float tEnter, inout float tExit)
{
    float k = _Curve.x;
    float a = max(k * dot(dir.xz, dir.xz), 1e-14);
    float b = dir.y + 2.0 * k * dot(origin.xz, dir.xz);
    float h0 = CurveHeight(origin);
    float2 top = CurveRoots(a, b, h0 - _CloudTop);
    float2 base = CurveRoots(a, b, h0 - _CloudBottom);
    float2 ground = CurveRoots(a, b, h0);

    // Under the base: where the ray comes up through it. In the layer: here. Over it: where the
    // ray comes down into it.
    float from = h0 < _CloudBottom ? base.y : (h0 < _CloudTop ? 0.0 : top.x);
    float to = top.y;
    if (base.x > from)
        to = min(to, base.x);
    bool stopped = ground.x > 0.0 && ground.x < from;
    if (stopped && _CurveFade.w > 0.0)
    {
        // Where it comes down to the world's level: on the map, the terrain has it before that.
        float2 met = abs(origin.xz + dir.xz * (origin.y / max(-dir.y, 1e-6)));
        stopped = max(met.x, met.y) < _CurveFade.w;
    }
    if (top.y <= 0.0 || stopped)
        to = from;

    tEnter = max(from, 0.0);
    tExit = min(to, _MaxDistance);
}

// How far along the ray it leaves the ring the far sky's patches begin at (FarLookAt): 0 when
// it starts outside it.
float CurveRing(float3 origin, float3 dir)
{
    float a = dot(dir.xz, dir.xz);
    float b = dot(origin.xz, dir.xz);
    float c = dot(origin.xz, origin.xz) - _Curve.y * _Curve.y;
    if (c >= 0.0)
        return 0.0;
    if (a < 1e-8)
        return 1e10;
    return (-b + sqrt(b * b - a * c)) / a;
}
#endif

#ifndef VC_LITE
// FROM THE CLOUDS' HEIGHT AND OVER THEM (1.7.0). From the city nothing of this runs (Aloft 0: the picture as it was). The
// view comes in over the last 280 m under the base, as the horizon haze from below (frag) goes. C# twin: Sky/HorizonHaze.cs.
//   - A level ray inside the layer has up to 30 km of it: its even steps were ~470 m long, and the first one inside a cloud
//     fell anywhere in its first 470 m, mostly deep in its shade: dark, and another depth on every ray: grain. There
//     the steps are up to UP_STEPS times as many (where they are over UP_STRIDE metres) and grow with the distance: ~10 m
//     near by, ~100 m at 5 km. (Going back to walk into each cloud in short steps was a little cleaner still, but its
//     bookkeeping in the loop took the shader over Unity's compile limit: the sums only, never more branches in there.)
//   - The layer is thin, and ground shows through what the bright sky hides from below: UP_THICK times the extinction in
//     a cloud's body, its wisps as they are (thicker, a soft edge turns to speckle).
//   - Clouds past the map's edge (the pattern repeats out there) and far away go into the air.
#define UP_STRIDE 60.0
#define UP_STEPS 3.0
#define UP_THICK 9.0
#define UP_FAR 24000.0
float Aloft(float y)
{
    return 1.0 - smoothstep(0.0, 280.0, _CloudBottom - y);
}

// Which share of the steps lies before the share `at` of the way, the later ones longer by `grow` (MarchCloudsRaw).
float AloftShare(float at, float grow)
{
    return 2.0 * at / ((1.0 - grow) + sqrt((1.0 - grow) * (1.0 - grow) + 4.0 * grow * at));
}

float3 HorizonAir()
{
    // The skylight alone is already dimmed by the cover: some scattered direct light with it.
    return (_AmbientColor * 2.15 + _SunColor * 0.64) * _HorizonHaze.w;
}

// How much of the air stands in front of a cloud at p, t metres away, for a camera `over` metres over the base, 0..1.
float AirAloft(float3 p, float t, float over)
{
    float edge = smoothstep(9000.0, 21000.0, max(abs(p.x), abs(p.z)));
    float away = smoothstep(4000.0, UP_FAR, t - 2.5 * over);
    return 1.0 - (1.0 - edge) * (1.0 - away);
}
#endif

// The cloud slab between tEnter and tExit, before the distance fade (FinishClouds): light in
// rgb, transmittance in a. `tStop`: a lightning bolt's BoltStop (1e9 without one): the march
// ends there but keeps the steps of the whole ray, so the cloud in front of a bolt is marched
// exactly as on the pixels beside it. Smoother clouds blend this, then finish it per pixel.
float4 MarchCloudsRaw(float3 origin, float3 dir, float tEnter, float tExit, float tStop, float jitter, float cosTheta)
{
    if (tExit <= tEnter)
        return float4(0, 0, 0, 1);

    float steps = max(_Steps, 8.0);
#ifndef VC_LITE
    // No step shorter than MIN_STEP metres (2026-11-17): a short stretch of slab (looking down through a thin layer)
    // takes fewer, longer steps instead of the full count.
    float aloft = Aloft(origin.y);
    float over = max(origin.y - _CloudBottom, 0.0);
    float airShare = aloft * _HorizonHaze.x;
    float3 air = HorizonAir();
    float thicker = (UP_THICK - 1.0) * aloft;
    // Past where the air has taken every cloud there is nothing to march.
    tExit = lerp(tExit, min(tExit, max(UP_FAR + 2.5 * over, tEnter)), airShare);
    if (tExit <= tEnter)
        return float4(0, 0, 0, 1);
    float wanted = clamp((tExit - tEnter) / UP_STRIDE, steps, max(steps, min(steps * UP_STEPS, 192.0)));
    // How much longer the last steps are than the first: 0 = all even, exactly as before.
    float grow = aloft * 0.93 * saturate((tExit - tEnter) / (steps * UP_STRIDE) - 1.0);
    steps = clamp(ceil((tExit - tEnter) / MIN_STEP), 8.0, ceil(lerp(steps, wanted, aloft)));
#endif
    float stepLen = (tExit - tEnter) / steps;

    // Per-pixel jitter trades banding for fine noise, which reads as softness.
    float t = tEnter + stepLen * jitter;

    RayLight rayLight = LightAlong(cosTheta);

    float transmittance = 1.0;
    float3 light = 0;
    float3 radiance = 0;

#ifndef VC_LITE
    // Skip the empty sky (1.5.0, CloudMedia EmptyAhead): the ray in the map's fine cells per
    // metre, and where it asks the map next -- not again inside a cell that may hold cloud.
    bool skipEmpty = _EmptySky.x > 0.5;
    float2 dc = dir.xz * (_EmptySky.y / _WeatherTile);
    float askAt = -1.0;

    // Curved clouds: the skip walks the map as it is, which the patches and fronts change past
    // their ring (FarLookAt): it never skips past where the ray leaves the ring (1e10: none).
    float tRing = _Curve.w > 0.0 ? CurveRing(origin, dir) : 1e10;
#endif
#ifdef VC_PLUS
    // Softer cumulus's light savings (below): only with the row on and the heaps drawn.
    bool heapSoftOn = _HeapSoft.x > 0.0 && _CloudStyle > 0.5 && _CloudStyle < 2.5;
    float thinUnder = heapSoftOn ? HEAP_THIN_LIGHT * _CumulusNoise.w : -1.0;
    float deepLight = heapSoftOn ? HEAP_DEEP_LIGHT : DEEP_LIGHT;
    heapAboveKept = false;
    // The last thin step that worked out its own light (_HeapThinHold): -9, none yet.
    int thinLitAt = -9;
    bool thinHolds = stepLen <= _HeapThinHold;
#endif

    // 192: the Quality setting's 96 at most, twice that under Cumulus (CloudStyle.StepFactor).
    [loop]
    for (int s = 0; s < 192; s++)
    {
#ifndef VC_LITE
        // Each step's place from its number (2026-11-17), not added up step by step: the empty-sky skip below jumps
        // whole steps, and with t added up the jump's rounding put the later steps a hair elsewhere than the plain
        // march (up to 0.019 on pixels where a threshold flipped). Now skipping or not, the same steps.
        // (Aloft: with `grow`, the later ones longer; `along` is 0..1 of the march.)
        float along = ((float)s + jitter) / steps;
        float stepHere = stepLen * (1.0 + grow * (2.0 * along - 1.0));
        t = tEnter + stepLen * ((float)s + jitter) * (1.0 + grow * (along - 1.0));
#endif
        if ((float)s >= steps || transmittance < MARCH_STOP || t > tStop)
            break;

        float3 p = origin + dir * t;

#ifndef VC_LITE
        if (skipEmpty && t >= askAt && t < tRing)
        {
            float askAgain;
            float empty = EmptyAhead(p, dc, askAgain);
            if (empty > 0.0)
            {
                // This sample and every whole step still inside the empty cell would find
                // nothing: go past them. The 0.999 keeps the last one off the cell's wall.
                float n = min(floor(empty * 0.999 / stepLen), steps);
                if (grow > 0.0)
                {
                    float at = (t + empty * 0.999 - tEnter) / (tExit - tEnter);
                    n = clamp(floor(AloftShare(at, grow) * steps - jitter) - (float)s, 0.0, steps);
                }
                if (tRing < 1e9)
                    n = min(n, max(floor((tRing - t) / stepLen) - 1.0, 0.0));
                s += (int)n;
                t += (n + 1.0) * stepLen;
                continue;
            }

            askAt = t + askAgain;
        }

        // The noise's mip level from this pixel's footprint here (CloudMedia). Curved clouds
        // hold it from _CurveFade.z out (CurvedClouds.LodHold): further, the far heaps and
        // puffs averaged away.
        float lod = CloudLod(_Curve.x > 0.0 ? min(t, _CurveFade.z) : t);
#else
        float lod = CloudLod(t);
#endif
#ifdef VC_DEEP
        // How deep in its cloud p is, for Light through clouds (CloudRadiance).
        float bodyHere;
        float d = SampleDensityLod(p, true, lod, bodyHere);
#else
        float d = SampleDensityLod(p, true, lod);
#endif

#ifndef VC_LITE
        float inAir = 0.0;
        if (airShare > 0.0)
        {
            inAir = airShare * AirAloft(p, t, over);
            d *= 1.0 - inAir * inAir;
        }
#endif

        if (d > 0.001)
        {
#ifndef VC_LITE
#ifdef VC_PLUS
            // Softer cumulus (2026-11-17): a thin step -- under HEAP_THIN_LIGHT of the heaps' full density, the soft
            // skin and the fringe -- takes the far light (the sun's looks from 24 m) and the cloud above of the ray's
            // last thick lit step; and the step before's light will do from HEAP_DEEP_LIGHT of the ray's light left.
            // With the row on the thin steps were three quarters of the lit ones and most of its cost; the light moved
            // under 0.21/255 on average (worst 8 px block 2.8/255), the cloud drawn not at all. Only with the row on
            // and the heaps drawn: at 0 the extras' program lights every step as the lean one does.
            heapThinLight = d < thinUnder;
            bool farLight = t > FAR_LIGHT || heapThinLight;
            // (2026-11-18) Every other thin step of a run: the thin step right before this one worked out its light.
            bool thinHeld = heapThinLight && thinHolds && thinLitAt == s - 1;
            if (heapThinLight && !thinHeld && transmittance >= deepLight)
                thinLitAt = s;
#endif
            // Deep in a cloud the step before's light will do (a ray is only under DEEP_LIGHT after a lit step).
            [branch]
#ifdef VC_PLUS
            if (transmittance >= deepLight && !thinHeld)
#else
            if (transmittance >= DEEP_LIGHT)
#endif
#ifdef VC_DEEP
                radiance = CloudRadiance(p, lod, rayLight, farLight, bodyHere);
#else
                radiance = CloudRadiance(p, lod, rayLight, t > FAR_LIGHT);
#endif
#else
            radiance = CloudRadiance(p, lod, rayLight, false);
#endif

#ifndef VC_LITE
            float stepT = exp(-d * stepHere * _Absorption * (1.0 + thicker * smoothstep(0.02, 0.4, d)));
            // Energy-conserving integration across the step.
            light += transmittance * lerp(radiance, air, inAir) * (1.0 - stepT);
#else
            float stepT = exp(-d * stepLen * _Absorption);
            // Energy-conserving integration across the step.
            light += transmittance * radiance * (1.0 - stepT);
#endif
            transmittance *= stepT;
        }

        t += stepLen;
    }
#ifdef VC_PLUS
    heapThinLight = false;
#endif

    // The march stops at MARCH_STOP, and 5% of an HDR star is still a star.
    // Stretch what is left so that "stopped early" means opaque.
    transmittance = saturate((transmittance - MARCH_STOP) / (1.0 - MARCH_STOP));

    return float4(light, transmittance);
}

// MarchCloudsRaw's light and transmittance, dissolved into the distance. Returns premultiplied
// light in rgb and what is left of the background in a. `skyBehind`: the ray ends in the sky,
// not on the ground or a building.
float4 FinishClouds(float4 raw, float tEnter, float3 dir, bool skyBehind)
{
    float3 light = raw.rgb;
    float transmittance = raw.a;

    // Dissolve into the distance rather than ending on a hard line; at night only where
    // the clouds run out (CloudMedia).
    float presence = CloudPresence(tEnter);
#ifndef VC_LITE
    // From their height and over them the march has put them into the air already.
    presence = lerp(presence, 1.0, Aloft(_WorldSpaceCameraPos.y) * _HorizonHaze.x);
#endif

    // What dissolves in front of the sky is filled with the game's sky without the sun's
    // glow (CloudMedia SkyPaint, 1.5.0): a cubemap behind no longer shows through. Without
    // the game's sky inputs it lets the sky behind through -- all of it but the sun's glow
    // and disc where that sky is the game's (CloudMedia SkyGlowPass, 1.4.0).
    float faded = (1.0 - transmittance) * (1.0 - presence);
    float3 painted = float3(0.0, 0.0, 0.0);
    float sky = 1.0;
    if (skyBehind && faded > 0.0)
    {
        // _SkyGlowMode.x is how much is painted, 0..1 (eased out under Light and Shade's sky). Never in
        // the light shader: there the sky behind shows through, less the sun's glow (1.4.0's way).
#ifdef VC_LITE
        float paint = 0.0;
#else
        float paint = _SkyGlowMode.x;
        if (paint > 0.0)
            painted = (faded * paint) * SkyPaint(dir);
#endif
        float glowless = (paint < 1.0 && _SkyGlowMode.y > 0.0) ? lerp(1.0, SkyGlowPass(dir), _SkyGlowMode.y) : 1.0;
        sky = (1.0 - paint) * glowless;
    }

    return float4(light * presence + painted, transmittance + faded * sky);
}

// The cloud slab between tEnter and tExit, marched and finished (see the two above).
float4 MarchClouds(float3 origin, float3 dir, float tEnter, float tExit, float tStop, float jitter, float cosTheta, bool skyBehind)
{
    if (tExit <= tEnter)
        return float4(0, 0, 0, 1);

    return FinishClouds(MarchCloudsRaw(origin, dir, tEnter, tExit, tStop, jitter, cosTheta), tEnter, dir, skyBehind);
}

#ifndef VC_LITE
// SMOOTHER CLOUDS, the camera's draw: the blended clouds on this pixel's ray, looked up through
// the matrix they were marched with this frame (Sky/CloudTemporal.cs), before the distance fade.
// a < 0: none here (off the target), march as usual.
float4 TemporalClouds(float3 dir)
{
    float4 clip = mul(_TemporalVP, float4(dir, 0.0));
    if (clip.w <= 1e-4)
        return float4(0, 0, 0, -1);

    float2 uv = clip.xy / clip.w * 0.5 + 0.5;
    if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0)
        return float4(0, 0, 0, -1);

    float4 blended = tex2Dlod(_TemporalTex, float4(uv, 0, 0));
    return float4(blended.rgb, 1.0 - blended.a);
}

// How far along a ray from `eye` its clouds were seen, for moving them to last frame's view:
// from under the base, the base (it is flat); from over the top, the top; from inside, close
// by. Exact for the bases, which is what a camera under them sees most of; elsewhere the
// neighbourhood clamp in TemporalResolve keeps what is off from smearing.
float TemporalDistance(float3 eye, float3 dir)
{
    float dy = abs(dir.y) < 1e-4 ? (dir.y < 0 ? -1e-4 : 1e-4) : dir.y;
    float tA = (_CloudBottom - eye.y) / dy;
    float tB = (_CloudTop - eye.y) / dy;
    float tEnter = max(min(tA, tB), 0.0);
    float tExit = min(max(tA, tB), _MaxDistance);
    if (tExit <= tEnter)
        return 100000.0;

    return tEnter > 0.0 ? tEnter : min(tExit, 1000.0);
}

// SMOOTHER CLOUDS, mode 2: this frame's march blended with the last frames', those moved to where
// the same clouds were seen then (the camera's move and the wind's), and held inside what this
// frame's march has round the texel (the neighbourhood clamp), so a cloud that moved or changed
// never leaves a ghost. A texel with no history (new on screen, or a reset) takes the march.
// (This frame's march comes in through _TemporalTex, the blend until last frame through _BowTex:
// see their declarations.)
// (2026-11-15, the smearing fix; _TemporalParams.w 1 = on, 0 = the 1.5.3 resolve below, bit for bit.)
// The colour space the history is compared and clipped in: each channel over (1 + luminance), so a
// bright sunlit edge does not widen the box for the dim cloud beside it; alpha (the sky let through)
// as it is.
float4 TemporalToned(float4 c)
{
    return float4(c.rgb / (1.0 + dot(c.rgb, float3(0.2126, 0.7152, 0.0722))), c.a);
}

float4 TemporalUntoned(float4 c)
{
    return float4(c.rgb / max(1.0 - dot(c.rgb, float3(0.2126, 0.7152, 0.0722)), 1e-3), c.a);
}

// Where along the ray the history is read, for each of three guesses: the slab's near face (the
// base from under it: right for flat bases, as before), its middle, and its far face (a heap's
// side, a tall cloud's top, the far part seen through a gap). From inside: near by, 1 km, 3 km.
float3 TemporalGuesses(float3 eye, float3 dir)
{
    float dy = abs(dir.y) < 1e-4 ? (dir.y < 0 ? -1e-4 : 1e-4) : dir.y;
    float tA = (_CloudBottom - eye.y) / dy;
    float tB = (_CloudTop - eye.y) / dy;
    float tEnter = max(min(tA, tB), 0.0);
    float tExit = min(max(tA, tB), _MaxDistance);
    if (tExit <= tEnter)
        return float3(100000.0, 100000.0, 100000.0);
    if (tEnter <= 0.0)
        return float3(min(tExit, 300.0), min(tExit, 1000.0), min(tExit, 3000.0));
    float far = min(tExit, tEnter * 3.0 + 2000.0);
    return float3(tEnter, 0.5 * (tEnter + far), far);
}

float2 TemporalWas(float3 eye, float3 dir, float t)
{
    float3 then = eye + dir * t - float3(_TemporalParams.y, 0.0, _TemporalParams.z);
    float4 clip = mul(_TemporalPrevVP, float4(then, 1.0));
    return clip.w > 1e-3 ? clip.xy / clip.w * 0.5 + 0.5 : float2(-1.0, -1.0);
}

// (The history is read bilinearly. A Catmull-Rom read, tried first on 2026-11-15, kept each frame's
// march noise alive: at every sub-texel resample its sharpening handed the grain back, and the far
// clouds turned to pixel grain while the camera turned -- 2.7x the old blend's in the cloud bench.)

// (2026-12-14, _TemporalSoft) As the past is given up (a move sideways or forward spreads the three depths), what
// replaces it is a smooth read of this frame's march, never the raw ray, and with the smaller march every pixel
// takes the same share of it; the clip box follows the pixel instead of the nearest march texel. Before it, with the
// smaller march: the pixel a ray landed on took all of this frame from that one ray (speckle), and the clipped
// history was flat across each march texel, whose 3x3 made the box (blocks 6-8 pixels wide); at a low frame rate
// both lasted as long as the camera moved. At rest nothing is given up and the blend is as it was; all zeros
// = the blend as it was everywhere.

float4 TemporalResolve(float2 uvPixel, float3 worldPos)
{
    float2 texel = _TemporalSize.zw;

    // The smaller march (_TemporalUp): the march's texel whose ray landed nearest this pixel, how far from it (in
    // the blend's pixels), and what the march gives at the pixel itself, between its rays (`soft`).
    bool smaller = _TemporalUp.z > 1.5;
    float2 uv = uvPixel;
    float2 off = float2(0.0, 0.0);
    // (2026-12-14) Where the pixel sits among the march's texels, in march texels from the nearest one's centre
    // (-0.5..0.5 each way; 0 when the march is the blend's size).
    float2 within = float2(0.0, 0.0);
    float4 soft = float4(0.0, 0.0, 0.0, 0.0);
    UNITY_BRANCH
    if (smaller)
    {
        float2 marchPos = uvPixel * _TemporalSize.xy - _TemporalUp.xy;
        float2 nearest = floor(marchPos) + 0.5;
        within = marchPos - nearest;
        off = (nearest - marchPos) * _TemporalUp.z;
        uv = nearest * texel;
        soft = tex2Dlod(_TemporalTex, float4(marchPos * texel, 0, 0));
    }

    float4 now = tex2Dlod(_TemporalTex, float4(uv, 0, 0));
    float4 low = now;
    float4 high = now;
    float4 nowT = TemporalToned(now);
    float4 sum = nowT;
    float4 sumSq = nowT * nowT;
    float4 tent = nowT * 4.0;
    // (2026-12-14) The march read smoothly at the pixel itself: the quadratic B-spline over the nearest texel's 3x3,
    // its weights taken at `within` (each way they sum to 1: .x the texel at -1, .y the centre, .z the texel at +1).
    // At the edge of a march texel the far texel's weight reaches 0, so unlike the bilinear `soft` it shows no seam
    // and no single ray at full strength. Toned, like the tent.
    float3 wx = float3(0.5 * (0.5 - within.x) * (0.5 - within.x), 0.75 - within.x * within.x, 0.5 * (0.5 + within.x) * (0.5 + within.x));
    float3 wy = float3(0.5 * (0.5 - within.y) * (0.5 - within.y), 0.75 - within.y * within.y, 0.5 * (0.5 + within.y) * (0.5 + within.y));
    float4 smoothT = nowT * (wx.y * wy.y);
    // (2026-12-14) And the same weights' mean of the squares, for the spread round that smooth value (the own box below).
    float4 smoothSq = nowT * nowT * (wx.y * wy.y);

    [unroll]
    for (int y = -1; y <= 1; y++)
    {
        [unroll]
        for (int x = -1; x <= 1; x++)
        {
            if (x != 0 || y != 0)
            {
                float4 s = tex2Dlod(_TemporalTex, float4(uv + float2(x, y) * texel, 0, 0));
                low = min(low, s);
                high = max(high, s);
                float4 st = TemporalToned(s);
                sum += st;
                sumSq += st * st;
                tent += st * (x == 0 || y == 0 ? 2.0 : 1.0);
                float splineW = (x < 0 ? wx.x : (x > 0 ? wx.z : wx.y)) * (y < 0 ? wy.x : (y > 0 ? wy.z : wy.y));
                smoothT += st * splineW;
                smoothSq += st * st * splineW;
            }
        }
    }

    float3 eye = _TemporalEye.xyz;
    float3 dir = normalize(worldPos - eye);

    // One exit (an early return here made D3D11 warn "potentially uninitialized", which fails the build).
    float4 result = now;

    // 1.5.3's resolve, kept whole for the comparison switch (and for anyone who wants it back).
    UNITY_BRANCH
    if (_TemporalParams.w < 0.5)
    {
        float3 then = eye + dir * TemporalDistance(eye, dir) - float3(_TemporalParams.y, 0.0, _TemporalParams.z);

        float keep = 0.0;
        float4 history = now;
        float4 clip = mul(_TemporalPrevVP, float4(then, 1.0));
        if (clip.w > 1e-3)
        {
            float2 was = clip.xy / clip.w * 0.5 + 0.5;
            if (was.x >= 0.0 && was.x <= 1.0 && was.y >= 0.0 && was.y <= 1.0)
            {
                history = clamp(tex2Dlod(_BowTex, float4(was, 0, 0)), low, high);
                keep = _TemporalParams.x;
            }
        }

        // Nothing invalid ever goes into the history: there it would stay, and spread. On D3D11
        // min/max return the operand that is a number, so a NaN becomes 0 (not isnan, which the
        // compiler may fold away).
        result = lerp(now, history, keep);
    }
    else
    {
    // The neighbourhood's mean and spread (toned).
    float4 mean = sum / 9.0;
    float4 sigma = sqrt(max(sumSq / 9.0 - mean * mean, 0.0));

    // Three guesses of how far the clouds on this ray were; the history read at each, and the one
    // that best matches this frame's neighbourhood taken (a cloud's side or top no longer drags
    // behind a moving camera as if it were the flat base).
    float3 guesses = TemporalGuesses(eye, dir);
    float2 best = float2(-1.0, -1.0);
    float4 bestTap = float4(0.0, 0.0, 0.0, 0.0);   // (2026-12-14) its history read, kept: not read a second time
    float bestError = 1e9;
    float2 wasLow = float2(1e9, 1e9);
    float2 wasHigh = float2(-1e9, -1e9);
    [unroll]
    for (int g = 0; g < 3; g++)
    {
        float t = g == 0 ? guesses.x : (g == 1 ? guesses.y : guesses.z);
        float2 was = TemporalWas(eye, dir, t);
        if (was.x >= 0.0 && was.x <= 1.0 && was.y >= 0.0 && was.y <= 1.0)
        {
            wasLow = min(wasLow, was);
            wasHigh = max(wasHigh, was);
            float4 tap = tex2Dlod(_BowTex, float4(was, 0, 0));
            float4 h = TemporalToned(tap);
            float4 d = (h - mean) / (sigma + 0.02);
            float error = dot(d, d) + g * 0.05;   // ties go to the nearer guess
            if (error < bestError)
            {
                bestError = error;
                best = was;
                bestTap = tap;
            }
        }
    }

    // This frame's march, softened by a 3x3 tent: what a texel shows in the share of it the history
    // no longer carries (one march alone is grain at half size).
    tent /= 16.0;

    // (2026-12-14) The smaller march's smooth read of this frame: the bilinear `soft`, or as much of the B-spline as
    // _TemporalSoft.z asks -- only while _TemporalSoft.y is on, so all zeros leaves `soft` as it was.
    float smoothShare = _TemporalSoft.y > 0.0 ? saturate(_TemporalSoft.z) : 0.0;
    float4 softT = TemporalToned(soft);
    float4 calmT = lerp(softT, smoothT, smoothShare);

    // No guess lands on last frame's view: this frame's march alone, softened (the smaller march: its smooth read;
    // `soft` itself when no B-spline is asked for).
    result = smaller ? (smoothShare > 0.0 ? TemporalUntoned(calmT) : soft) : TemporalUntoned(tent);
    if (best.x >= 0.0)
    {
    // How sure the reprojection is: how far apart the three guesses land, in texels. A turn of the
    // camera moves every distance alike (0, however fast it turns); a move sideways or forward
    // spreads them, and the more it does, the less the history is trusted. (Screen motion itself is
    // no measure: cutting the history on it left the turning camera's far clouds grainy.)
    float spread = length((wasHigh - wasLow) * _TemporalSize.xy);
    // (The smaller march: in the blend's pixels, as it always was.)
    if (smaller)
        spread *= _TemporalUp.z;

    // The history read (bilinear), then clipped toward the mean into what this frame's neighbourhood
    // allows (variance clip, Salvi 2016), inside its min/max: tighter when the guesses disagree.
    float gamma = lerp(1.25, 0.75, saturate((spread - 2.0) / 6.0));
    if (smaller)
        gamma *= _TemporalUp2.z;
    float4 history = TemporalToned(max(bestTap, 0.0));
    // (2026-12-14) The smaller march: the box's centre moves from the nearest march texel's mean (the same for every
    // pixel of that texel, so clipped history came out flat per texel, a mosaic of blocks while the camera moved) to
    // the pixel's own smooth value, as far as the depths disagree times _TemporalSoft.w (0: the mean, as before).
    float4 centre = mean;
    if (smaller)
        centre = lerp(mean, smoothT, saturate(saturate(spread / 6.0) * _TemporalSoft.w));
    float4 boxLow = max(centre - gamma * sigma, TemporalToned(low));
    float4 boxHigh = min(centre + gamma * sigma, TemporalToned(high));
    // (2026-12-14) The smaller march: the box's WIDTH the pixel's own too. With only the centre moved, the half-width
    // (sigma, and the min/max) was still the nearest march texel's, the same for every pixel of it, so where the
    // history was cut it was cut texel by texel: stairs one march texel wide along hard cloud/sky edges. The own box
    // has no min/max: it is the weighted spread of the same nine texels round the pixel's own smooth value, both
    // continuous across march texels (the B-spline's far weight reaches 0 at a texel's edge). It replaces the old box
    // as far as the depths disagree times _TemporalSoft2.z (0: the old box); .w only widens it (0 = gamma as it is).
    if (smaller)
    {
        float ownBox = saturate(saturate(spread / 6.0) * _TemporalSoft2.z);
        float4 sigmaOwn = sqrt(max(smoothSq - smoothT * smoothT, 0.0));
        float wide = gamma * (1.0 + _TemporalSoft2.w);
        boxLow = lerp(boxLow, smoothT - wide * sigmaOwn, ownBox);
        boxHigh = lerp(boxHigh, smoothT + wide * sigmaOwn, ownBox);
    }
    boxHigh = max(boxHigh, boxLow);
    float4 clipped = clamp(history, boxLow, boxHigh);
    float moved = length(clipped - history);

    // Keep less of the past where the guesses disagree and where the history had to be pulled far;
    // what is given up comes from the softened march, not the raw one.
    // (2026-12-14) The least of the past kept while the depths disagree: a bench number (_TemporalSoft2; 0 added = 0.55 as before).
    float keepLeast = 0.55 + (smaller ? _TemporalSoft2.x : _TemporalSoft2.y);
    float keep = _TemporalParams.x * lerp(1.0, keepLeast, saturate(spread / 6.0)) * (1.0 - 0.2 * saturate(moved * 6.0));
    // A lightning flash (1.6.1, _TemporalUp2.w = the keep in a flash, 0 = none): the past is given up only where this
    // frame's march left what the history allows -- the clouds the flash lights or stops lighting -- not over the whole
    // screen, which let the far clouds' grain through for as long as any flash was alight anywhere.
    UNITY_BRANCH
    if (_TemporalUp2.w > 0.0)
        keep = lerp(keep, min(keep, _TemporalUp2.w), saturate(moved * 8.0));
    float givenUp = 1.0 - keep / max(_TemporalParams.x, 1e-3);
    // (2026-12-14) The march at the blend's size: of this frame's share, the tent's part grows 1 + _TemporalSoft.x times
    // as fast as the past is given up (0 = as before). On the Low preset's few steps, the share taken while moving was
    // mostly the raw ray, which showed as mottling.
    float4 blendedT = lerp(lerp(nowT, tent, saturate(givenUp * (1.0 + _TemporalSoft.x))), clipped, keep);
    UNITY_BRANCH
    if (smaller)
    {
        // The smaller march. How much this frame's ray is this pixel's own: all when it landed on it, little when it
        // landed a pixel off. The pixel takes that much of the usual share (times _TemporalUp.w: a ray lands on a pixel
        // only every few frames), from the ray itself as far as it is its own and the history is trusted, and from the
        // march read between its rays for the rest.
        // (2026-12-14) That holds while the past is kept. As it is given up (a move sideways or forward, which at a low
        // frame rate lasts as long as the camera moves) the pixel a ray landed on took ALL of this frame from that one
        // raw ray -- one noisy sample at full strength, speckle. Now, as far as `lost` (givenUp x _TemporalSoft.y), every
        // pixel takes the same share, the frame's own, and from the smooth read (`calmT`), never the raw ray. 0 = as before.
        float own = exp(-dot(off, off) * _TemporalUp2.x);
        float lost = saturate(givenUp * _TemporalSoft.y);
        // (= saturate((1 - keep) x lerp(_TemporalUp.w x max(own, least), 1, lost)), written so that at lost 0 it is the
        // old expression, multiplied in the old order.)
        float usual = (1.0 - keep) * _TemporalUp.w * max(own, _TemporalUp2.y);
        float take = saturate(lerp(usual, 1.0 - keep, lost));
        float4 mine = lerp(softT, nowT, own * (1.0 - givenUp));
        blendedT = lerp(clipped, lerp(mine, calmT, lost), take);
    }
    result = TemporalUntoned(blendedT);
    }
    }

    // Nothing invalid ever goes into the history: there it would stay, and spread. On D3D11 min/max
    // return the operand that is a number, so a NaN becomes 0 (not isnan, which the compiler may fold away).
    return min(max(result, 0.0), float4(60000.0, 60000.0, 60000.0, 1.0));
}
#endif // !VC_LITE: Smoother clouds

// Rain hanging under the clouds: the grey curtains seen from a distance, and the
// loss of visibility from inside a shower. Same return convention as MarchClouds.
// `archT` (1.3.0): where the ray crosses the rainbow's arch (-1: not); `toArch` comes back
// with what the rain leaves of the view up to each crossing -- the rain in front of the
// arch dims it.
// `tSplit` (1.5.0): where the first funnel along the ray begins; `front` comes back with the
// rain in front of it alone (light, transmittance), so the funnel goes in between (frag).
// With fog on the same ray frag marches the rain with MarchRainThroughFog instead (1.6.2).
float4 MarchRain(float3 origin, float3 dir, float tStart, float tEnd, float jitter, float cosTheta, float2 archT,
                 float tSplit, out float2 toArch, out float4 front)
{
    toArch = 1.0;
    front = float4(0, 0, 0, 1);
    if (tEnd <= tStart)
        return float4(0, 0, 0, 1);

    float steps = clamp(_RainSteps, 4.0, 32.0);
    float len = tEnd - tStart;

    // Rain scatters forwards far more than cloud does: bright towards the sun -- the sun
    // that reaches it (1.5.2): under the cloud it falls from, the cloud takes the sun's
    // beam (SunShaft, the map that shadows the ground: exact below the clouds), so a
    // curtain is lit by the sky's light there and glows only where the sun gets in under
    // the edge of the shower. Without the map, every drop in the sun as before.
    float phase = 0.5 + 0.5 * min(HenyeyGreenstein(cosTheta, 0.7), 6.0);
    float3 sunlit = _RainSun * phase;

    float transmittance = 1.0;
    float3 light = 0;
    float tPrev = tStart;

    [loop]
    for (int s = 0; s < 32; s++)
    {
        if ((float)s >= steps || transmittance < 0.02)
            break;

        // Segments lengthen with distance: the edge of a shower 500 m away needs
        // precision, the far end of a 10 km ray does not.
        float f = ((float)s + 1.0) / steps;
        float tNext = tStart + len * f * f;
        float segment = tNext - tPrev;
        float t = tPrev + segment * jitter;

        float3 p = origin + dir * t;

        // Uneven curtains, stretched tall, sliding down as the rain falls (CloudMedia).
        float sigma = RainSigma(p, t);

        if (sigma > 0.0)
        {
            // A strike lights the rain around it as well as the cloud above it.
            float3 lit = _RainAmbient + sunlit * SunShaft(p);
            if (_FlashCount > 0.5)
                lit += Lightning(p) * 0.6;

            float stepT = exp(-sigma * segment);

            // The rain before the arch: up to each crossing, or all of this step.
            toArch = archT > tPrev ? transmittance * exp(-sigma * min(archT - tPrev, segment)) : toArch;

            // The rain before the funnels: up to where they begin, or all of this step.
            #ifdef VC_FUNNELS
            if (tSplit > tPrev)
            {
                float partT = exp(-sigma * min(tSplit - tPrev, segment));
                front = float4(light + transmittance * lit * (1.0 - partT), transmittance * partT);
            }
            #endif

            light += transmittance * lit * (1.0 - stepT);
            transmittance *= stepT;
        }
        #ifdef VC_FUNNELS
        else if (tSplit > tPrev)
        {
            front = float4(light, transmittance);
        }
        #endif

        tPrev = tNext;
    }

    // The march stopped, or the rain ended, before a crossing: all of it is in front.
    toArch = archT >= tPrev ? transmittance : toArch;
    #ifdef VC_FUNNELS
    if (tSplit >= tPrev)
        front = float4(light, transmittance);
    #endif
    return float4(light, transmittance);
}

// (GroundAt, FogGround, InFogLayer and FogAt -- where the fog is and how dense -- are
// in CloudMedia.cginc.)

// The light the city's lamps shed into the fog at p. The map is flat; the height it
// loses comes back here, because its footprints are Gaussian and so separable: the
// altitude of what lights this spot is a / luminance, and the light falls off above
// and below it exactly as it does sideways. Fades out over the map's outer 5%.
float3 LampLightAt(float3 p)
{
    float2 uv = (p.xz - _VCLampMapRect.xy) * _VCLampMapRect.z;
    float2 inside = saturate(min(uv, 1.0 - uv) * 20.0);
    float edge = inside.x * inside.y;

    float4 m = tex2Dlod(_VCLampMap, float4(uv, 0, 0));
    float lum = dot(m.rgb, float3(0.2126, 0.7152, 0.0722));
    float dz = p.y - m.a / max(lum, 1e-6);
    return m.rgb * (exp(-dz * dz * _VCLampParams.y) * edge);
}

// Lamp light over one step of the march, from `tStart` for `segment` metres: four
// looks spread along it rather than one, because a street lamp's glow is a few
// metres across and a step 200 m out is tens of metres long -- one sample would hit
// or miss it by chance and the glow would sparkle.
float3 LampLight(float3 origin, float3 dir, float tStart, float segment, float jitter)
{
    float3 sum = 0;

    [unroll]
    for (int k = 0; k < 4; k++)
        sum += LampLightAt(origin + dir * (tStart + segment * (((float)k + jitter) * 0.25)));

    return sum * (0.25 * _VCLampParams.x);
}

// Fog lying on the ground, along the ray up to tEnd. Same return convention as the
// other two.
//
// A LEVEL fog is a slab, and the part of the ray inside it is an intersection.
//
// One that follows the terrain is not. There the ray is walked coarsely -- one
// height lookup a step -- until it first comes within the layer's top of the ground,
// and the real march starts from the step before. From above that puts every sample
// in the last stretch before the ground; from inside the fog it starts at the camera.
// Either way only the stretch under _FogCeiling is looked at: above it there is none.
//
// `camAbove` is the camera's height over FogGround(origin), which frag already has.
//
// `toArch` (1.3.0): what the fog leaves of the view up to each of the rainbow arch's
// crossings `archT` -- which frag dims the arch by, so a fog bank in front of a shower
// hides its rainbow (the author: "make sure the rainbow isn't 'over' the fog").
//
// `tSplit` and `front` (1.5.0): as MarchRain's, the fog in front of the funnels alone.
// `extent` (1.6.1): the stretch of the ray its fog was found in (the first step with fog .. the end of the last),
// and `profile` (1.6.2): where along it the fog's transmittance first fell under each of FOG_BREAK_T (x = there,
// y = the transmittance, z = the light's luminance, per break; the end of the stretch for a break never reached) --
// what MarchRainThroughFog lays the fog by when rain shares the ray. Bookkeeping only (the fog itself is as before),
// and only while it rains (`withRain`, the same for every pixel): fog alone costs what it did.
float4 MarchFog(float3 origin, float3 dir, float tEnd, float camAbove, float jitter, float cosTheta, float2 archT,
                float tSplit, bool withRain, out float2 toArch, out float4 front, out float2 extent,
                out float3x3 profile)
{
    toArch = 1.0;
    front = float4(0, 0, 0, 1);
    extent = float2(0, 0);
    profile = float3x3(0, 0, 0, 1, 1, 1, 0, 0, 0);
    if (tEnd <= 0.0)
        return float4(0, 0, 0, 1);

    float top = _FogBase + _FogHeight;
    bool fromInside = InFogLayerAt(origin, camAbove);
    float tStart = -1.0;

    // Valley fog stands up to this much taller (1.5.0, "Fog fills valleys"; 0 without):
    // the walks below look for it that much higher. Its ceiling is _FogCeiling's still.
    float reach = top + _FogValleyDepth;

    if (_FogFollowGround < 0.5)
    {
        float dy = abs(dir.y) < 1e-4 ? (dir.y < 0 ? -1e-4 : 1e-4) : dir.y;
        float tA = (_FogLevel + _FogBase - origin.y) / dy;
        float tB = (_FogLevel + top - origin.y) / dy;
        tStart = max(min(tA, tB), 0.0);
        tEnd = min(tEnd, max(tA, tB));
    }
    else
    {
        // Nothing of a fog that follows the ground is above _FogCeiling, the highest
        // ground on the map plus the layer's top, so a ray has only its stretch under
        // that to look at: one coming down from above starts where it enters it, one
        // climbing stops where it leaves it at the latest. (Until 1.3.1 a ray from above
        // the layer was not marched at all going up, and one from inside stopped as if
        // the ground were level: the fog on higher hills was cut off at one height.)
        float tLow = 0.0;
        if (dir.y > 1e-4)
            tEnd = min(tEnd, (_FogCeiling - origin.y) / dir.y);
        else if (dir.y < -1e-4)
            tLow = max((_FogCeiling - origin.y) / dir.y, 0.0);

        if (tEnd <= tLow)
            return float4(0, 0, 0, 1);

        if (camAbove < reach)
        {
            tStart = 0.0;

            // Under a raised layer, looking up: there is nothing before the ray reaches
            // the underside. Where that is assumes level ground from here, so the start
            // is pulled well in for ground that falls away ahead. (Over the layer's top
            // but under a valley's, the march starts here.)
            if (!fromInside && camAbove < _FogBase && dir.y > 0.02)
                tStart = 0.6 * (_FogBase - camAbove) / dir.y;

            // A climbing ray leaves the layer over level ground for good soon after: what
            // is left of it above where the ray starts, and half as much again plus 60 m
            // for ground that rises under it. Past that only a HILL brings it back within
            // the layer, so the rest of its stretch is looked at coarsely -- one height
            // lookup a look -- and the march reaches past the last place it is. With level
            // ground all round it stops where it always did, its steps as fine.
            if (dir.y > 0.02)
            {
                float startAbove = max(camAbove, 0.0) + tStart * dir.y;
                float tLevel = tStart + (reach - startAbove + top * 0.5 + 60.0) / dir.y;
                if (tLevel < tEnd)
                {
                    float stride = (tEnd - tLevel) / 14.0;
                    float tFar = tLevel;

                    [loop]
                    for (int c = 1; c <= 14; c++)
                    {
                        float t = tLevel + stride * (float)c;
                        float3 p = origin + dir * t;

                        // Within the top here, or within what the ray climbs between two
                        // looks of it: a hill between them.
                        if (p.y - GroundAt(p) < reach + dir.y * stride)
                            tFar = min(t + stride, tEnd);
                    }

                    tEnd = tFar;
                }
            }
        }
        else
        {
            float tBefore = tLow;
            float span = tEnd - tLow;

            [loop]
            for (int c = 1; c <= 14; c++)
            {
                // Finer near where it starts, where a missed patch would be seen.
                float f = (float)c / 14.0;
                float t = tLow + span * f * f;
                float3 p = origin + dir * t;

                // Within the top here -- or, climbing, within what the ray climbed since
                // the last look: a hill between two looks.
                if (p.y - GroundAt(p) < reach + max(dir.y, 0.0) * (t - tBefore))
                {
                    tStart = tBefore;
                    break;
                }

                tBefore = t;
            }
        }
    }

    if (tStart < 0.0 || tStart >= tEnd)
        return float4(0, 0, 0, 1);

    // Whole steps (CloudVolume.ApplyFog: Quality^2 / 160) for a stretch of up to 9 km,
    // and more for a longer one -- a Fog distance beyond 9 km (1.3.1) -- so its steps
    // are as long as at 9 km: the quadratic spacing's step at a distance grows with the
    // square root of the stretch. Up to 9 km, the steps it always had.
    float len = tEnd - tStart;
    float steps = clamp(round(_FogSteps * max(1.0, sqrt(len / FOG_STEP_STRETCH))), 6.0, 96.0);

    // Fog glows around the sun: a strong forward lobe over a flat base.
    float phase = 0.35 + 0.65 * min(HenyeyGreenstein(cosTheta, 0.65), 6.0);
    float strength = FogStrength();

    float transmittance = 1.0;
    float3 light = 0;
    float tPrev = tStart;
    float tFirst = -1.0, tLast = -1.0;

    // 96: the Quality setting's 96^2 / 160 = 58 at most, times up to 1.49 for a 20 km
    // stretch (1.3.1; 64 in 1.3.0, 40 before).
    [loop]
    for (int s = 0; s < 96; s++)
    {
        if ((float)s >= steps || transmittance < 0.02)
            break;

        // Segments lengthen with distance from where the ray meets the fog: it is the
        // first few hundred metres of fog that are seen, the rest lies behind them.
        // (Until 1.2.1 a ray from OUTSIDE took even steps, "the stretch is short" --
        // but at a shallow angle it runs for kilometres, and dense fog stopped the
        // march after a few steps hundreds of metres long, each landing on a random
        // point of 85 m wisps: the grain.)
        float f = ((float)s + 1.0) / steps;
        float tNext = tStart + len * f * f;
        float segment = tNext - tPrev;
        float t = tPrev + segment * jitter;

        float3 p = origin + dir * t;
        float above = p.y - FogGround(p);
        float layerHeight;
        float d = FogAt(p, above, true, layerHeight);

        if (d > 0.001)
        {
            tFirst = tFirst < 0.0 ? tPrev : tFirst;
            // The end of the last step that had any: a bank in the first 2 km of a 9 km march is 2 km of fog.
            tLast = tNext;
            float fade = FogFade(t);
            float sigma = strength * d * fade;

            // Self-shadowing: how much fog lies between here and the sun, from one
            // look a short way towards it. This is what gives the billows form --
            // lit tops and flanks, dim hollows -- instead of an even glow.
            float3 sunward = p + _SunDir * (_FogHeight * 0.4);
            float sunwardHeight;
            float shade = FogAt(sunward, sunward.y - FogGround(sunward), false, sunwardHeight);
            float sun = exp(-shade * strength * _FogHeight * 0.9);

            // Lit by how high in the layer it is -- the valley's taller layer where there
            // is one (1.5.0).
            float h = saturate((above - _FogBase) / layerHeight);
            float3 lit = _FogAmbient * (0.55 + 0.45 * h)
                       + _FogSun * (SunShaft(p) * sun * phase);

            if (_FlashCount > 0.5)
                lit += Lightning(p) * 0.5;

            // The city's lights, in the fog round them. Night only, and only
            // within the map round the camera (FogLampMap).
            if (_VCLampParams.z > 0.5 && t < _VCLampParams.w)
                lit += LampLight(origin, dir, tPrev, segment, jitter);

            // The fog before the arch: up to each crossing, or all of this step.
            toArch = archT > tPrev ? transmittance * exp(-sigma * min(archT - tPrev, segment)) : toArch;

            // The fog before the funnels: up to where they begin, or all of this step.
            #ifdef VC_FUNNELS
            if (tSplit > tPrev)
            {
                float partT = exp(-sigma * min(tSplit - tPrev, segment));
                front = float4(light + transmittance * lit * (1.0 - partT), transmittance * partT);
            }
            #endif

            float stepT = exp(-sigma * segment);
            light += transmittance * lit * (1.0 - stepT);
            transmittance *= stepT;

            // The profile: the breaks this step took the transmittance under for the first time.
            [branch]
            if (withRain)
            {
                float3 now = (transmittance < FOG_BREAK_T ? 1.0 : 0.0) * (profile[1] >= FOG_BREAK_T ? 1.0 : 0.0);
                profile[0] = now > 0.5 ? tNext : profile[0];
                profile[1] = now > 0.5 ? transmittance : profile[1];
                profile[2] = now > 0.5 ? dot(light, LUMINANCE) : profile[2];
            }
        }
        #ifdef VC_FUNNELS
        else if (tSplit > tPrev)
        {
            front = float4(light, transmittance);
        }
        #endif

        tPrev = tNext;
    }

    // The march stopped, or the fog ended, before a crossing: all of it is in front.
    toArch = archT >= tPrev ? transmittance : toArch;
    #ifdef VC_FUNNELS
    if (tSplit >= tPrev)
        front = float4(light, transmittance);
    #endif

    extent = float2(tFirst < 0.0 ? tStart : tFirst, tLast < 0.0 ? tPrev : tLast);
    // A break never reached: the end of the stretch.
    float3 never = profile[1] >= FOG_BREAK_T ? 1.0 : 0.0;
    profile[0] = never > 0.5 ? extent.y : profile[0];
    profile[1] = never > 0.5 ? transmittance : profile[1];
    profile[2] = never > 0.5 ? dot(light, LUMINANCE) : profile[2];
    return float4(light, transmittance);
}

// "a in front of b", both as premultiplied light + remaining transmittance.
float4 Over(float4 a, float4 b)
{
    return float4(a.rgb + a.a * b.rgb, a.a * b.a);
}

// RAIN AND FOG TOGETHER. They share the air under the clouds but are marched apart (each needs its samples in a
// different place). Until 1.6.0 they were laid one WHOLE over the other by which the camera was in: from inside a
// fog layer all of it -- out to 9 km -- came in front of all the rain (a bright band of far fog over the dark rain
// haze), flipping as the camera crossed the fog's top. 1.6.1 took each as even over its own stretch of the ray; but
// a shower round the camera with more rain far off is one stretch from 0 to 11 km, so the near rain's depth was
// spread kilometres out: the sky beside a building lost it, the building (its ray ends inside the shower) kept it,
// and the building stood out lighter than the reference (probe 2026-11-21). 1.6.2: the fog is marched first and
// the RAIN is marched through a model of it, both together on every rain step: each rain step dims the fog behind
// it and is dimmed by the fog in front of it, wherever along the ray the showers are. The model is the fog's march
// in four pieces, cut where its transmittance fell under each of FOG_BREAK_T (MarchFog's `profile`): each piece
// its own optical depth, spread over it as FogFade thins it, and its own glow -- so a shower under a dark deck is
// laid into the dim fog round it, not into the mean of the fog out to the sunlit gaps kilometres on. The model is
// also run without the rain on the same steps, and what it misses of the march (fog light, transmittance) is put
// back at the end: as the rain goes to nothing the result goes to the fog's march exactly, with no seam where a
// ray first meets rain. Nothing is read or marched again; only called with both.

// The fog model's weight along the ray from 0 to t: the integral of FogFade, held to the fog's stretch `e`.
float FogModelAt(float t, float2 e)
{
    float c = clamp(t, e.x, e.y);
    float x = clamp(c - _FogFadeStart, 0.0, _FogFadeLength);
    return min(c, _FogFadeStart) + x - x * x / (2.0 * _FogFadeLength);
}

// The fog model from its start to weight `w`: x = its optical depth, y = the same weighted by the pieces' glow
// (luminance). The pieces run from `lo` in weight, `perWeight` = 1 / their widths; a piece of no width (two breaks in
// one step) comes in whole at once.
float2 FogAlong(float w, float4 lo, float4 perWeight, float4 tau, float4 glowTau)
{
    float4 part = saturate((w - lo) * perWeight);
    return float2(dot(tau, part), dot(glowTau, part));
}

// MarchRain's steps, jitter and light, with the fog (`fog`, from MarchFog over `fogExtent`, `profile`) laid in
// between: comes back with the two together. `toArch`: the RAIN alone in front of the arch (frag dims it by the
// fog's too). `front`: the two together in front of the funnels (`tSplit`), a part of what comes back as frag needs
// it. A ray whose march finds no rain comes back with the fog exactly as MarchFog gave it (and `fogFront`).
float4 MarchRainThroughFog(float3 origin, float3 dir, float tStart, float tEnd, float jitter, float cosTheta,
                           float2 archT, float tSplit, float4 fog, float2 fogExtent, float3x3 profile, float4 fogFront,
                           out float2 toArch, out float4 front)
{
    toArch = 1.0;
    float2 e = float2(fogExtent.x, max(fogExtent.y, fogExtent.x + 1e-3));

    // The four pieces: the start of the stretch, the three breaks, its end (weight, transmittance, light).
    float4 hi = float4(FogModelAt(profile[0].x, e), FogModelAt(profile[0].y, e), FogModelAt(profile[0].z, e),
                       FogModelAt(e.y, e));
    float4 lo = float4(FogModelAt(e.x, e), hi.xyz);
    float4 perWeight = 1.0 / max(hi - lo, 1e-6);
    float4 trHi = clamp(float4(profile[1], fog.a), 1e-6, 1.0);
    float4 trLo = float4(1.0, trHi.xyz);
    float4 lightHi = float4(profile[2], dot(fog.rgb, LUMINANCE));
    float4 lightLo = float4(0.0, lightHi.xyz);
    float4 tau = max(log(trLo) - log(trHi), 0.0);
    // A piece's glow is the light it added over what it took away: (light after - before) / (T before - after).
    float4 glowTau = tau * max(lightHi - lightLo, 0.0) / max(trLo - trHi, 1e-6);
    float3 colour = fog.rgb / max(lightHi.w, 1e-6);   // the fog's colour, per unit of luminance

    // The fog in front of the rain's stretch (from above the cloud base the rain starts there).
    float2 at = FogAlong(FogModelAt(tStart, e), lo, perWeight, tau, glowTau);
    float transmittance = exp(-at.x);
    float3 light = colour * (at.y / max(at.x, 1e-9)) * (1.0 - transmittance);
    // The same model without the rain, on the same steps.
    float3 fogLight = light;
    float fogTr = transmittance;
    #ifdef VC_FUNNELS
    float2 atSplit = FogAlong(FogModelAt(min(tSplit, tStart), e), lo, perWeight, tau, glowTau);
    float leadT = exp(-atSplit.x);
    front = float4(colour * (atSplit.y / max(atSplit.x, 1e-9)) * (1.0 - leadT), leadT);
    float4 fogFrontModel = front;
    #else
    front = float4(0, 0, 0, 1);
    #endif
    float rainT = 1.0;

    float steps = clamp(_RainSteps, 4.0, 32.0);
    float len = tEnd - tStart;
    float phase = 0.5 + 0.5 * min(HenyeyGreenstein(cosTheta, 0.7), 6.0);
    float3 sunlit = _RainSun * phase;
    float tPrev = tStart;

    // MarchRain's own end (its rain's transmittance under 0.02), so the rain behind a dense fog -- which its march
    // stopped in -- is still laid behind what the fog's march found; or once nothing at all would show.
    [loop]
    for (int s = 0; s < 32; s++)
    {
        if ((float)s >= steps || rainT < 0.02 || transmittance < 1e-4 || len <= 0.0)
            break;

        // MarchRain's steps and samples.
        float f = ((float)s + 1.0) / steps;
        float tNext = tStart + len * f * f;
        float segment = tNext - tPrev;
        float t = tPrev + segment * jitter;
        float3 p = origin + dir * t;
        float sigma = RainSigma(p, t);

        float2 next = FogAlong(FogModelAt(tNext, e), lo, perWeight, tau, glowTau);
        float fogTau = next.x - at.x;
        float3 fogGlow = colour * ((next.y - at.y) / max(fogTau, 1e-9));
        float rainTau = 0.0;
        float rainStepT = 1.0;
        float3 lit = 0;
        float3 glow = fogGlow;
        if (sigma > 0.0)
        {
            lit = _RainAmbient + sunlit * SunShaft(p);
            if (_FlashCount > 0.5)
                lit += Lightning(p) * 0.6;
            rainTau = sigma * segment;
            // (2026-12-14) Never 0 / 0: a step of no length in float, or no fog on it and a rain share that underflows,
            // gave NaN, which reached the picture. The glow is then times 1 - exp(-0) = 0, so nothing else changes
            // (as the funnels' part below guards its own sum).
            glow = (rainTau * lit + fogTau * fogGlow) / max(rainTau + fogTau, 1e-9);

            toArch = archT > tPrev ? rainT * exp(-sigma * min(archT - tPrev, segment)) : toArch;
            rainStepT = exp(-rainTau);
            rainT *= rainStepT;
        }

        #ifdef VC_FUNNELS
        if (tSplit > tPrev)
        {
            float cut = min(tSplit, tNext);
            float2 c = FogAlong(FogModelAt(cut, e), lo, perWeight, tau, glowTau);
            float fogPart = c.x - at.x;
            float rainPart = sigma * (cut - tPrev);
            float3 fogGlowPart = colour * ((c.y - at.y) / max(fogPart, 1e-9));
            float3 glowPart = (rainPart * lit + fogPart * fogGlowPart) / max(rainPart + fogPart, 1e-9);
            float partT = exp(-(rainPart + fogPart));
            front = float4(light + transmittance * glowPart * (1.0 - partT), transmittance * partT);
            float fogPartT = exp(-fogPart);
            fogFrontModel = float4(fogLight + fogTr * fogGlowPart * (1.0 - fogPartT), fogTr * fogPartT);
        }
        #endif

        // One exp for each medium: the two together = their product (with no rain, the fog's to the bit).
        float fogStepT = exp(-fogTau);
        float stepT = fogStepT * rainStepT;
        light += transmittance * glow * (1.0 - stepT);
        transmittance *= stepT;
        fogLight += fogTr * fogGlow * (1.0 - fogStepT);
        fogTr *= fogStepT;
        at = next;
        tPrev = tNext;
    }
    toArch = archT >= tPrev ? rainT : toArch;

    // The fog past where the rain's march ended.
    #ifdef VC_FUNNELS
    if (tSplit >= tPrev)
    {
        float2 c = FogAlong(FogModelAt(tSplit, e), lo, perWeight, tau, glowTau);
        float3 fogGlowPart = colour * ((c.y - at.y) / max(c.x - at.x, 1e-9));
        float partT = exp(-(c.x - at.x));
        front = float4(light + transmittance * fogGlowPart * (1.0 - partT), transmittance * partT);
        fogFrontModel = float4(fogLight + fogTr * fogGlowPart * (1.0 - partT), fogTr * partT);
    }
    // What the model misses of the march, put back (see above).
    front.rgb += fogFront.rgb - fogFrontModel.rgb;
    front.a = saturate(front.a * (fogFrontModel.a > 1e-6 ? fogFront.a / fogFrontModel.a : 1.0));
    #endif
    float2 end = FogAlong(hi.w, lo, perWeight, tau, glowTau);
    float3 restGlow = colour * ((end.y - at.y) / max(end.x - at.x, 1e-9));
    float restT = exp(-(end.x - at.x));
    light += transmittance * restGlow * (1.0 - restT);
    transmittance *= restT;
    fogLight += fogTr * restGlow * (1.0 - restT);
    fogTr *= restT;
    light += fog.rgb - fogLight;
    transmittance = saturate(transmittance * (fogTr > 1e-6 ? fog.a / fogTr : 1.0));
    #ifdef VC_FUNNELS
    // The two put-backs differ a little: the front held a part of the whole (frag's funnel layering needs it).
    front = float4(min(front.rgb, light), max(front.a, transmittance));
    #endif

    // No rain on this ray after all: the fog alone, as without rain.
    bool dry = rainT >= 1.0;
    front = dry ? fogFront : front;
    return dry ? fog : float4(light, transmittance);
}

float4 frag(v2f i) : SV_Target
{
    // The driver check (Sky/CloudShaders.cs): one known colour. A uniform, so the whole program is
    // still built and run -- what the check is for.
    if (_VCProbe > 0.5)
        return PROBE_COLOUR;

#if defined(VC_LITE) || defined(VC_AIR_ONLY)
    float3 origin = _WorldSpaceCameraPos;
#else
    // Smoother clouds' blend (mode 2): no march at all.
    if (_TemporalMode > 1.5)
        return TemporalResolve(i.screenPos.xy, i.worldPos);

    bool marchOnly = _TemporalMode > 0.5;
    float3 origin = marchOnly ? _TemporalEye.xyz : _WorldSpaceCameraPos;
#endif
    float3 dir = normalize(i.worldPos - origin);

    // Slab intersection. tA is where the ray crosses the cloud base.
    float dy = abs(dir.y) < 1e-4 ? (dir.y < 0 ? -1e-4 : 1e-4) : dir.y;
    float tA = (_CloudBottom - origin.y) / dy;
    float tB = (_CloudTop - origin.y) / dy;
    float tEnter = max(min(tA, tB), 0.0);
    float tExit = min(max(tA, tB), _MaxDistance);
#ifndef VC_LITE
    // Curved clouds (trial): the layer over the curved Earth, out to the horizon.
    [branch]
    if (_Curve.x > 0.0)
        CurvedSlab(origin, dir, tEnter, tExit);

    // Smoother clouds' march (mode 1): the clouds alone, before the distance fade, through
    // the whole slab -- no scene (the camera's draw marches every pixel where the scene stands
    // in the slab itself), no bolt -- with the jitter moved on every frame so the blend
    // averages it away.
#ifndef VC_AIR_ONLY
    if (marchOnly)
    {
        float2 texelPos = i.screenPos.xy * _TemporalSize.xy;
        float shifted = frac(MarchJitter(texelPos) + _TemporalJitter);
        float4 raw = MarchCloudsRaw(origin, dir, tEnter, tExit, 1e9, shifted, dot(dir, _SunDir));
        return float4(raw.rgb, 1.0 - raw.a);
    }
#endif

    // The slab's own end, before the scene cuts it: what smoother clouds marched to.
    float tExitClear = tExit;
#endif

    // Stop at scene geometry, so buildings and hills hide what is behind them.
    float sceneDist = 1e9;
    if (_UseDepth > 0.5)
    {
        float raw = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos));
        float eye = LinearEyeDepth(raw);
        float3 forward = -UNITY_MATRIX_V[2].xyz;
        // Leave the sky alone: at the far plane there is nothing to hide behind.
        if (eye < _ProjectionParams.z * 0.98)
            sceneDist = eye / max(dot(dir, forward), 1e-4);
    }
    tExit = min(tExit, sceneDist);

    // On a lightning bolt's own pixels the clouds, rain and fog end a little behind it
    // (LightningBoltMap.cginc, 1.5.0): the cloud it comes out of still covers its top, a
    // cloud far behind it no longer cuts it. 1e9 everywhere else and with no bolt showing.
#ifdef VC_LITE
    float boltStop = 1e9;
#else
    float boltStop = BoltStop(origin, dir);
#endif

    float2 screenUV = i.screenPos.xy / i.screenPos.w;
    float2 pixel = screenUV * _ScreenParams.xy;
    float jitter = MarchJitter(pixel);
    float cosTheta = dot(dir, _SunDir);

    // A part left out of this draw is empty (no light, all passed through), which
    // leaves the other one exactly as it is in the Over below.
#ifdef VC_AIR_ONLY
    const bool drawClouds = false;
#else
    bool drawClouds = _DrawPart < 1.5;
#endif
    bool drawAir = _DrawPart < 0.5 || _DrawPart > 1.5;

    // The waterspouts' funnels (1.5.0, FunnelShape.cginc): where the first one
    // begins along this ray, so the rain and the fog say what of them stands in front of it
    // (1e9 with none, and nothing of them runs), and the light of the cloud base they come up
    // into -- here, first, while little else is held (FunnelBaseLight).
    #ifdef VC_FUNNELS
    float funnelEnd = min(min(sceneDist, boltStop), _FunnelParams.y);
    int funnelFirst = 0;
    float tFunnel = 1e9;
    float3 funnelBase = float3(0, 0, 0);
    [branch]
    if (drawAir && _FunnelCount > 0.5)
        tFunnel = FunnelsEntry(origin, dir, funnelEnd, funnelFirst);
    [branch]
    if (tFunnel < 1e9)
        funnelBase = FunnelBaseLight(funnelFirst, tFunnel, cosTheta);
    #else
    float tFunnel = 1e9;
    #endif

    float4 clouds = float4(0, 0, 0, 1);
#ifdef VC_LITE
    if (drawClouds)
        clouds = MarchClouds(origin, dir, tEnter, tExit, boltStop, jitter, cosTheta, sceneDist >= 1e9);
#elif !defined(VC_AIR_ONLY)
    if (drawClouds)
    {
        // Smoother clouds (Sky/CloudTemporal.cs): the blend, where it is the same as a march
        // here would be -- the scene ends the ray past the slab (or never), and no bolt stops
        // it. Where a building or a hill stands inside the slab, or a bolt shows, a march.
        // Only the camera it was made for reads it: the one standing where it was marched from.
        // (A flag set per camera before its draw was not enough: another camera culled between
        // the main camera's preparation and its draw would turn it off.)
        float3 fromEye = origin - _TemporalEye.xyz;
        bool temporalCamera = _TemporalOn > 0.5 && dot(fromEye, fromEye) < 1.0;

        float4 raw = float4(0, 0, 0, -1);
        if (temporalCamera && tExit > tEnter && sceneDist >= tExitClear && boltStop >= 1e9)
            raw = TemporalClouds(dir);

        // A real branch: HLSL's ?: runs both sides, and until 2026-11-07 every pixel marched here at full
        // size and threw it away (horizon, 4K: 71 ms a frame, 18 with this).
        [branch]
        if (raw.a >= 0.0)
            clouds = FinishClouds(raw, tEnter, dir, sceneDist >= 1e9);
        else
            clouds = MarchClouds(origin, dir, tEnter, tExit, boltStop, jitter, cosTheta, sceneDist >= 1e9);
    }

#endif

#if !defined(VC_LITE) && !defined(VC_AIR_ONLY)
    // The clouds dissolve into the air near the horizon, in every style (C# twin: Sky/HorizonHaze.cs At). The camera's
    // composite only, rays that miss the slab included: near banks, terrain, bolts and the blend's history are left alone.
    [branch]
    if (_HorizonHaze.x > 0.0 && drawClouds && sceneDist >= 1e9 && boltStop >= 1e9 && _UseDepth > 0.5)
    {
        float gap = _CloudBottom - origin.y;
        float angle = 1.0 - smoothstep(0.035, _HorizonHaze.z, dir.y);
        // The distance to the base, without dividing by a nearly level ray.
        float farSky = smoothstep(0.0, 280.0, gap - 1800.0 * max(dir.y, 0.0));
        float haze = _HorizonHaze.x * angle * farSky;
        float veil = haze * (0.35 + 0.65 * _HorizonHaze.y);
        float3 air = HorizonAir();
        // One veil of air in front of the clouds and the sky between them: the clouds keep their light and shade
        // under it (taking more of theirs than of the sky's left flat white shapes in an open sky).
        clouds.rgb = lerp(clouds.rgb, air, veil);
        clouds.a *= 1.0 - veil;
    }

    // From the clouds' height and over them (Aloft): the air behind the clouds -- a band over the horizon, all of the
    // nothing past the map's end, and the ground where the map ends far away -- so neither the end of the map nor a
    // line under the clouds shows. The clouds themselves went into it in the march.
    float aloft = Aloft(origin.y);
    [branch]
    if (aloft * _HorizonHaze.x > 0.0 && drawClouds && boltStop >= 1e9 && _UseDepth > 0.5)
    {
        // Over the horizon: the haze from below (above), and close to the horizon all of it.
        float band = (1.0 - smoothstep(0.035, _HorizonHaze.z, dir.y)) * (0.35 + 0.65 * _HorizonHaze.y);
        float veil = 1.0 - (1.0 - band) * (1.0 - exp(-max(dir.y, 0.0) / 0.03));
        if (sceneDist < 1e9)
        {
            // Only once the clouds are drawn after the water (HorizonHaze.DrawnLate: change both), and never on ground close by.
            float over = origin.y - _CloudBottom;
            float late = clamp(0.2 * _CloudBottom, 20.0, 260.0);
            float3 ground = origin + dir * sceneDist;
            float edge = smoothstep(5500.0, 8600.0, max(abs(ground.x), abs(ground.z))) * smoothstep(2500.0, 8000.0, sceneDist);
            veil = smoothstep(-late, -0.2 * late, over) * (1.0 - (1.0 - edge) * (1.0 - AirAloft(ground, sceneDist, max(over, 0.0))));
        }
        veil *= aloft * _HorizonHaze.x;
        clouds.rgb += clouds.a * veil * HorizonAir();
        clouds.a *= 1.0 - veil;
    }
#endif

    // The part of the ray under the cloud base: from the camera when it is below
    // the base, otherwise from where the ray comes down through it.
    float4 rain = float4(0, 0, 0, 1);
    bool cameraBelowBase = origin.y < _CloudBottom;
    float rStart = cameraBelowBase ? 0.0 : (dir.y < 0.0 ? tA : 1e9);
    float rEnd = (cameraBelowBase && dir.y > 0.0) ? tA : 1e9;

    // With depth occlusion off there is no ground to stop at; use sea level.
    if (dir.y < 0.0)
        rEnd = min(rEnd, (_RainFloor - origin.y) / dy);

    rEnd = min(rEnd, min(min(sceneDist, boltStop), _RainMaxDistance));

    // The rainbow's arch: where this ray crosses it, before the marches, which say how
    // much rain and fog stands in front of each crossing.
    bool arch = drawAir && _BowParams.z > 0.5;
    float2 archT = arch ? ArchCrossings(origin, dir) : float2(-1.0, -1.0);
    float2 rainToArch = 1.0;

    // MarchFog finds its own stretch of the ray, level fog or draped; all it needs is
    // where the ray ends (and where the arch is, to say how much fog is in front of it).
    // Marched before the rain (1.6.2): the rain is marched through what it found.
    float4 fog = float4(0, 0, 0, 1);
    float2 fogToArch = 1.0;
    float4 fogFront = float4(0, 0, 0, 1);
    float2 fogExtent = float2(0, 0);
    float3x3 fogProfile = float3x3(0, 0, 0, 1, 1, 1, 0, 0, 0);
    bool rainOn = drawAir && _RainAmount > 0.001 && _RainShaftDensity > 0.0;
    if (drawAir && _FogAmount > 0.001 && _FogDensity > 0.0)
    {
        float camAbove = origin.y - FogGround(origin);

        // A ray that starts above a LEVEL fog and never descends will not meet it. One
        // that follows the ground can drape a hill higher than the camera, so there only
        // a camera above _FogCeiling skips those rays (1.3.1: until then all were
        // skipped, and a hill's fog ended at eye level). One from UNDER a raised layer
        // can meet either.
        if (camAbove < _FogBase + _FogHeight || dir.y < 0.0 || (_FogFollowGround > 0.5 && origin.y < _FogCeiling))
        {
            float fEnd = min(min(sceneDist, boltStop), _FogMaxDistance);

            // With depth occlusion off there is no ground to stop at; use the
            // lowest ground on the map.
            if (dir.y < 0.0)
                fEnd = min(fEnd, (_FogFloor - origin.y) / dy);

            fog = MarchFog(origin, dir, fEnd, camAbove, jitter, cosTheta, archT, tFunnel, rainOn, fogToArch, fogFront,
                           fogExtent, fogProfile);
        }
    }

    // Clouds never overlap the other two along a ray, so they composite exactly:
    // "nearer over farther". Fog and rain DO share the air under the clouds; they
    // are marched apart (each needs its samples in a different place). With one of
    // them alone it is laid as it is (Over with nothing: the same to the bit as 1.6.0);
    // with both, the rain is marched through the fog (MarchRainThroughFog, 1.6.2; 1.6.1
    // took each as even over its stretch, until then they were laid whole by whichever
    // the camera was in). `airFront`: the two in front of the funnels.
    float4 lower = fog;
    float4 airFront = fogFront;
    if (rainOn)
    {
        [branch]
        if (fog.a < 1.0)
        {
            lower = MarchRainThroughFog(origin, dir, rStart, rEnd, jitter, cosTheta, archT, tFunnel, fog, fogExtent,
                                        fogProfile, fogFront, rainToArch, airFront);
        }
        else
        {
            float4 rainFront;
            rain = MarchRain(origin, dir, rStart, rEnd, jitter, cosTheta, archT, tFunnel, rainToArch, rainFront);
            lower = Over(rain, fog);
            airFront = Over(rainFront, fogFront);
        }
    }

    // The arch stands in the rain but is layered apart from it: dimmed by exactly the rain
    // and fog in front of it (1.3.0; the author: "make sure the rainbow isn't 'over' the
    // fog but rather behind it"). With the rain it would go over a fog bank standing
    // between the camera and the shower whenever the camera is out of the fog.
    if (arch)
    {
        float2 inFront = rainToArch * fogToArch;
        lower.rgb += ArchLight(origin, dir, archT.x, rEnd) * inFront.x
                   + ArchLight(origin, dir, archT.y, rEnd) * inFront.y;
    }

    // The funnels between the rain and fog in front of them and what is behind: with `front`
    // that part of `lower`, lower = front + T_front x behind, and the funnel goes in between --
    // front + T_front x funnel + T_funnel x (lower - front). Exact where the rain and fog are.
    #ifdef VC_FUNNELS
    if (tFunnel < 1e9)
    {
        // The air in front of the funnels: a part of `lower` taken from the same march (or marches).
        float4 front = airFront;
        float4 funnels = MarchFunnels(origin, dir, funnelEnd, jitter, cosTheta, funnelBase);
        lower = float4(front.rgb + front.a * funnels.rgb + funnels.a * (lower.rgb - front.rgb), lower.a * funnels.a);
    }
    #endif

    float4 result = cameraBelowBase ? Over(lower, clouds) : Over(clouds, lower);

    return float4(result.rgb, 1.0 - result.a);
}
