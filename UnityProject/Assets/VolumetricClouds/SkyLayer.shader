// THE SKY LAYER (Sky/SkyLayer.cs, 1.5.0): photographed skies behind everything else in the sky --
// cirrus, sheep clouds, far cumulus, a sky of several layers at once -- drawn the way Cities: Skylines II
// draws its distant clouds (Unity HDRP's Cloud Layer): a picture of the whole sky per kind, how much
// cloud there is in each direction, lit here by the clouds' own sun and sky light. The pictures are cut
// out of CC0 photographs (Poly Haven) by tools/make-skylayer.ps1.
//
// Drawn on the cloud box (a child of it, so every camera that draws the clouds draws this), on sky
// pixels only, after the game's sky and stars and before the lightning bolt, the clouds, the rain and
// the fog, which all lay themselves over it. Its own draw, not part of CloudRaymarch: that pass has
// no sampler left (15 of 16).
Shader "VolumetricClouds/SkyLayer"
{
    Properties
    {
        _SkyPicturesA ("Pictures (four, one per channel)", 2D) = "black" {}
        _SkyPicturesB ("Pictures (four, one per channel)", 2D) = "black" {}
        _SkyShadeA ("Their light and shade", 2D) = "gray" {}
        _SkyShadeB ("Their light and shade", 2D) = "gray" {}
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcAlpha   // premultiplied, as the clouds

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5   // not 4.0: no Metal code at 4.0 in Unity 5.6 (see CloudRaymarch.shader)
            #include "UnityCG.cginc"
            #include "CloudMedia.cginc"   // CloudPresence, _SunDir; only what is used is compiled in

            #define SKY_PI 3.14159265

            sampler2D_float _CameraDepthTexture;

            // Eight pictures, four to a texture, one per channel; linear. u goes round the horizon, v from
            // the horizon (0) to straight up (1). Mipmapped, read with the view's own derivatives.
            sampler2D _SkyPicturesA;
            sampler2D _SkyPicturesB;
            float4 _SkyPicturesA_TexelSize;   // (Unity's: 1/w, 1/h, w, h; both textures are one size)

            // The light and shade each photo had (1.7.0, SkyLayerMaker.Shade), in the same channels: how much
            // brighter or darker the cloud is there than the cloud round it, 0.5 = the same, 0 and 1 =
            // SKY_SHADE_STOPS doublings less and more. Grey bellies, bright tops, folds: without it a picture is one
            // flat white, for its amount of cloud alone says nothing about its shape.
            sampler2D _SkyShadeA;
            sampler2D _SkyShadeB;
            #define SKY_SHADE_STOPS 2.0   // SkyLayerMaker.ShadeStops: change both

            // Which picture each kind shows, per copy (Sky/SkyLayerMix, 2026-11-25: ONE picture a kind per life of
            // a copy, never two laid over each other): kind k reads [2k] against A's four and [2k + 1] against
            // B's, a 1 on its picture's channel. _SkyWeights = copy 0 (its 1.5.0 name: a Mac/Linux bundle built
            // before this reads it alone), _SkyWeights1 = copy 1. Kinds: 0 cirrus, 1 sheep clouds, 2 far
            // clouds, 3 cloud layers.
            float4 _SkyWeights[8];
            float4 _SkyWeights1[8];

            // The amount, per copy and kind: a COVER CUT of the picture (SkyLayerMix.SolveCut): the cloud
            // drawn is the picture times saturate((the picture read SKY_CUT_BLUR coarser - cut) / SKY_CUT_SOFT),
            // so the thin parts go first and the cores last, the same clouds at every amount. -SKY_CUT_SOFT =
            // the whole picture, 1 = nothing. A swap raises one copy's cut while the next's falls.
            float4 _SkyCut0;
            float4 _SkyCut1;
            #define SKY_CUT_SOFT 0.15   // SkyLayerMix.CutSoft: change both
            #define SKY_CUT_BLUR 4.0    // SkyLayerMix.CutBlur: change both (texels of the picture: mip 2 or coarser)

            // Per kind: x = how high it stands (m: the Earth's shadow at sunset leaves the highest lit
            // longest), y = how much its own cloud shades it from the sun, z = its forward scattering (the
            // glow round the sun), w = its greatest opacity (a photographed overcast hid the whole sky).
            float4 _SkyKinds[4];

            // The motion (2026-10-13: "make the distant clouds move too, maybe at half the movement speed
            // of the volumetric clouds"). The pictures lie on a flat layer _SkyFlow.z metres up and are
            // carried along it by the wind. Two copies take turns (Sky/SkyLayer.cs): each is carried for
            // a life, then the other comes in, turned another way and with its own picture, so a picture
            // never runs out. Per copy: xy = how far it has been carried (m, x and z), zw = cos, sin of its
            // turn round the vertical. _SkyFlow.xy = 1 for a copy with something to show (its fade is in
            // its cut, _SkyCut0/1), w = how much the volumetric clouds' distance fade holds the pictures
            // back (BehindClouds).
            float4 _SkyCopy0;
            float4 _SkyCopy1;
            float4 _SkyFlow;

            // The clouds' own light, copied from the cloud material every frame (CloudVolume.ApplyLighting):
            // their sun (or moon) with its brightness and tints, their sky light (with the night's floor
            // under Cloud brightness: CloudVolume works it out for these pictures), Sunset light's edge
            // (_SunDir, towards the light, is CloudMedia's). Also their distance fade's values
            // (_CloudBottom, _MaxDistance, _CloudExtent, _EdgeStart, _NightOpacity), for BehindClouds.
            float3 _SunColor;
            float3 _AmbientColor;
            float4 _SunsetEdge;

            // The glow under the clouds at night, the volumetric clouds' (0 by day): what shows a cloud at
            // night, when the moon and the sky light leave it as dark as the sky behind (2026-10-18: "I
            // don't see them at all at night"). Full on a kind up to GLOW_HEIGHT, less the higher it
            // stands: the far clouds all of it, the cloud layers 2/3, the sheep clouds 4/9, cirrus 2/9.
            float3 _NightGlow;
            #define GLOW_HEIGHT 2000.0

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.screenPos = ComputeScreenPos(o.pos);
                return o;
            }

            float HenyeyGreenstein(float cosTheta, float g)
            {
                float g2 = g * g;
                return (1.0 - g2) / pow(1.0 + g2 - 2.0 * g * cosTheta, 1.5);
            }

            // Sunset light's Earth shadow at height y (CloudRaymarch.shader's, the same edge).
            float EarthShadow(float y)
            {
                float e = saturate(_SunsetEdge.x + _SunsetEdge.y * sqrt(max(y - _SunsetEdge.z, 0.0)));
                return 1.0 - _SunsetEdge.w * (1.0 - e * e * (3.0 - 2.0 * e));
            }

            // Where a direction is in one copy of the pictures: the point it sees on the layer, carried back
            // by how far the wind took that copy, seen again from here, turned by the copy's turn. v stops
            // half a texel short of straight up: the textures repeat (for u), and v = 1 would read the
            // horizon's row.
            float2 PictureUV(float3 d, float4 copy)
            {
                float h = _SkyFlow.z;
                float2 p = d.xz * (h / max(d.y, 0.02)) - copy.xy;
                float3 s = normalize(float3(p.x, h, p.y));
                float x = s.x * copy.z - s.z * copy.w;
                float z = s.x * copy.w + s.z * copy.z;
                float u = atan2(z, x) * (0.5 / SKY_PI);
                float v = min(asin(saturate(s.y)) * (2.0 / SKY_PI), 1.0 - 1.0 / 2048.0);
                return float2(u, v);
            }

            // Each kind's picture in one copy (c = 0 or 1), out of the eight channels.
            float4 Kinds(float4 a, float4 b, int c)
            {
                return c == 0
                    ? float4(dot(a, _SkyWeights[0]) + dot(b, _SkyWeights[1]),
                             dot(a, _SkyWeights[2]) + dot(b, _SkyWeights[3]),
                             dot(a, _SkyWeights[4]) + dot(b, _SkyWeights[5]),
                             dot(a, _SkyWeights[6]) + dot(b, _SkyWeights[7]))
                    : float4(dot(a, _SkyWeights1[0]) + dot(b, _SkyWeights1[1]),
                             dot(a, _SkyWeights1[2]) + dot(b, _SkyWeights1[3]),
                             dot(a, _SkyWeights1[4]) + dot(b, _SkyWeights1[5]),
                             dot(a, _SkyWeights1[6]) + dot(b, _SkyWeights1[7]));
            }

            // The cut (see _SkyCut0): the sharp picture, kept where the coarser one is above the cut.
            float4 Cut(float4 sharp, float4 coarse, int c)
            {
                float4 cut = c == 0 ? _SkyCut0 : _SkyCut1;
                return sharp * saturate((coarse - cut) / SKY_CUT_SOFT);
            }

            // Each kind's cloud in direction d in copy c, read with the view's derivatives (sharp to the horizon,
            // mips and anisotropic filtering where the pictures are squeezed), cut by its amount.
            float4 KindsGrad(float2 uv, float2 gx, float2 gy, int c)
            {
                float4 sharp = Kinds(tex2Dgrad(_SkyPicturesA, uv, gx, gy), tex2Dgrad(_SkyPicturesB, uv, gx, gy), c);
                // The coarse read's footprint: at least SKY_CUT_BLUR texels OF THE PICTURE, whatever the render's size
                // (the histogram's 4x4 boxes; a blur scaled by the screen's pixels moved the cut with Dynamic
                // Resolution's factor: Phase 1 probe, 0.47 at a half-size render), more where the view squeezes it.
                float texels = max(length(gx * _SkyPicturesA_TexelSize.zw), length(gy * _SkyPicturesA_TexelSize.zw));
                float widen = max(SKY_CUT_BLUR / max(texels, 1e-4), 1.0);
                float2 bx = gx * widen, by = gy * widen;
                float4 coarse = Kinds(tex2Dgrad(_SkyPicturesA, uv, bx, by), tex2Dgrad(_SkyPicturesB, uv, bx, by), c);
                return Cut(sharp, coarse, c);
            }

            // Each kind's light and shade there (0..1, 0.5 = none). Its weights carry the row's fade: taken out again.
            float4 KindsShade(float2 uv, float2 gx, float2 gy, int c)
            {
                float4 shade = Kinds(tex2Dgrad(_SkyShadeA, uv, gx, gy), tex2Dgrad(_SkyShadeB, uv, gx, gy), c);
                float4 weight = Kinds(1.0, 1.0, c);
                return (shade + 0.5e-3) / (weight + 1e-3);
            }

            // At a fixed mip (the looks towards the sun: already coarse, so cut on themselves).
            float4 KindsLod(float3 d, float4 copy, float lod, int c)
            {
                float4 uv = float4(PictureUV(d, copy), 0.0, lod);
                float4 k = Kinds(tex2Dlod(_SkyPicturesA, uv), tex2Dlod(_SkyPicturesB, uv), c);
                return Cut(k, k, c);
            }

            // How much of each kind's cloud lies between d and the sun, across the picture: four looks
            // along the sky towards it, 0.7 to 7 degrees out, blurred, AVERAGED (0..1) (HDRP's Cloud Layer:
            // "2D raymarching on the Cloud Map to approximate self-shadowing from the sun light"). Summed,
            // as first built, a thick patch had up to 12 of depth: lit at 2% of the sun, dark grey.
            float4 TowardsSun(float3 d, float4 copy, int c)
            {
                float3 along = _SunDir - d * dot(_SunDir, d);
                float len = length(along);
                float4 depth = 0;
                if (len > 1e-4)
                {
                    along /= len;
                    [unroll]
                    for (int k = 1; k <= 4; k++)
                    {
                        float s = 0.012 * (float)k * (0.5 + 0.5 * (float)k);
                        depth += KindsLod(normalize(d + along * s), copy, 4.0, c);   // 4: the pictures are 4096 wide
                    }
                }
                return depth * 0.25;
            }

            // A kind's light: the sun through its own cloud (Beer, with a floor for the light scattered
            // round inside), in the clouds' phase, the sky light, a little less on its thick parts, and
            // at night the glow from below. The photo's own light and shade (gain, 1 = none) on the sun,
            // and half of it (in stops) on the sky light, which reaches into the folds more evenly.
            float3 KindLight(float4 kind, float opacity, float tau, float cosTheta, float gain)
            {
                float3 sun = _SunColor;
                if (_SunsetEdge.w > 0.0)
                    sun *= EarthShadow(kind.x);
                float phase = 0.65 + 0.35 * min(HenyeyGreenstein(cosTheta, kind.z), 5.0);
                float depth = tau * kind.y;
                float through = max(exp(-depth), 0.5 * exp(-depth * 0.3));
                return sun * (through * phase * gain) + _AmbientColor * ((1.0 - 0.2 * opacity) * sqrt(gain)) +
                       _NightGlow * min(GLOW_HEIGHT / kind.x, 1.0);
            }

            // How much of the pictures may show in direction d, 0..1: the volumetric clouds' presence where
            // the ray meets their base (CloudMedia CloudPresence). The clouds dissolve into the distance by
            // going see-through, which was meant to let the sky through -- and since this draw comes
            // first, it let the pictures through a solid cloud too: far off, the distant clouds showed in
            // front of the volumetric ones (2026-10-14, the author: "the distant clouds appear to be
            // rendering over the volumetric clouds"), most with "Clouds hide the sky" low, which keeps them
            // solid. So the pictures fade as the clouds do. This draw cannot see where the clouds are, so
            // it fades them in the gaps too: by the cover (_SkyFlow.w), so a clear sky keeps its distant
            // clouds down to the horizon. From in or over the clouds: 1.
            float BehindClouds(float3 d)
            {
                float t = max(_CloudBottom - _WorldSpaceCameraPos.y, 0.0) / max(d.y, 1e-3);
                return lerp(1.0, CloudPresence(t), _SkyFlow.w);
            }

            // "a in front of b", premultiplied light + what is left of what is behind.
            float4 Over(float4 a, float4 b)
            {
                return float4(a.rgb + a.a * b.rgb, a.a * b.a);
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.worldPos - _WorldSpaceCameraPos);

                // The derivatives first, before any branch, per copy; the jump where u wraps round taken out.
                float2 uv0 = PictureUV(dir, _SkyCopy0);
                float2 uv1 = PictureUV(dir, _SkyCopy1);
                float4 g0 = float4(ddx(uv0), ddy(uv0));
                float4 g1 = float4(ddx(uv1), ddy(uv1));
                g0.xz = frac(g0.xz + 0.5) - 0.5;
                g1.xz = frac(g1.xz + 0.5) - 0.5;

                if (dir.y <= 0.0)
                    return 0;

                // Sky pixels only: at the far plane there is nothing in front.
                float raw = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos));
                if (LinearEyeDepth(raw) < _ProjectionParams.z * 0.98)
                    return 0;

                // The two copies take turns (Sky/SkyLayerMix.Presence): one alone, both only in a swap, where each
                // is cut by its own share (the going one's thin parts gone first) and they lie one over the other
                // -- never averaged (until 2026-11-25 they were, every frame: a flat, ghosted haze). _SkyFlow.xy
                // = 1 for a copy to read, 0 for one with nothing to show (the same for every pixel).
                float4 cover0 = 0, cover1 = 0, tau0 = 0, tau1 = 0, shade0 = 0.5, shade1 = 0.5;
                if (_SkyFlow.x > 0.5)
                {
                    cover0 = KindsGrad(uv0, g0.xy, g0.zw, 0);
                    tau0 = TowardsSun(dir, _SkyCopy0, 0);
                    shade0 = KindsShade(uv0, g0.xy, g0.zw, 0);
                }
                if (_SkyFlow.y > 0.5)
                {
                    cover1 = KindsGrad(uv1, g1.xy, g1.zw, 1);
                    tau1 = TowardsSun(dir, _SkyCopy1, 1);
                    shade1 = KindsShade(uv1, g1.xy, g1.zw, 1);
                }
                float4 cover = 1.0 - (1.0 - saturate(cover0)) * (1.0 - saturate(cover1));
                float4 tau = 1.0 - (1.0 - saturate(tau0)) * (1.0 - saturate(tau1));

                // In a swap each copy's shade counts by its cloud there.
                float4 shade = (shade0 * cover0 + shade1 * cover1 + 0.5e-4) / (cover0 + cover1 + 1e-4);
                float4 gain = exp2((shade - 0.5) * (2.0 * SKY_SHADE_STOPS));

                float4 opacity = cover *
                                 float4(_SkyKinds[0].w, _SkyKinds[1].w, _SkyKinds[2].w, _SkyKinds[3].w);

                // Into the haze at the horizon: gone at it, 60% there 3 degrees up, all of it from 10.
                opacity *= smoothstep(0.0, 0.05, dir.y) * lerp(0.6, 1.0, smoothstep(0.0, 0.17, dir.y));
                // Behind the volumetric clouds' fade, not through it.
                opacity *= BehindClouds(dir);
                if (max(max(opacity.x, opacity.y), max(opacity.z, opacity.w)) < 0.002)
                    return 0;
                float cosTheta = dot(dir, _SunDir);

                // Back to front: the cirrus highest, then the sheep clouds, the layered sky, and the far
                // clouds lowest.
                float4 cirrus = float4(KindLight(_SkyKinds[0], opacity.x, tau.x, cosTheta, gain.x) * opacity.x, 1.0 - opacity.x);
                float4 sheep = float4(KindLight(_SkyKinds[1], opacity.y, tau.y, cosTheta, gain.y) * opacity.y, 1.0 - opacity.y);
                float4 far = float4(KindLight(_SkyKinds[2], opacity.z, tau.z, cosTheta, gain.z) * opacity.z, 1.0 - opacity.z);
                float4 layers = float4(KindLight(_SkyKinds[3], opacity.w, tau.w, cosTheta, gain.w) * opacity.w, 1.0 - opacity.w);
                float4 result = Over(far, Over(layers, Over(sheep, cirrus)));

                return float4(result.rgb, 1.0 - result.a);
            }
            ENDCG
        }
    }

    Fallback Off
}
