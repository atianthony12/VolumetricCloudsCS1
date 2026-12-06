// FALLEN LEAVES IN A STORM (2026-12-04, Sky/FallenLeaves.cs): photo-scanned leaves the shader lays
// itself on the ground under the trees round the view while a strong wind blows (and for a while
// after), on roads, pavements and terrain alike. No game objects: worked out per pixel, drawn as a
// projected box over the square the leaf map covers (the scene's depth gives the point behind each
// pixel; on the ground's height and facing as it does, so cars, walls and roofs are spared).
//
// THE MAP (_VLMap, Sky/LeafMap.cs, 2 m texels round the point the camera looks at): r how much a
// tree's crown drops here (shifted downwind), g the ground's height as the GPU draws the terrain,
// over _VLMapRect.w.
//
// WHERE: five stacked grids of cells (a cell 0.8 leaf sizes across, each grid offset); a cell of grid
// k holds a leaf where the DENSITY at its middle is over k x 0.25 (a hash of the cell decides, so the
// leaves stay where they are at every distance). Each pixel looks at its cell and the eight round it
// in every grid (a leaf reaches at most 0.63 leaf sizes from its middle).
//
// WHAT: each leaf one of a set's 16 scans (Resources/Leaves: colour with its opacity in alpha, and an
// OpenGL-convention normal map), at a random turn, 75..125% of the set's size; its colour the scan's
// or the palette's (the palette's hue and brightness with the scan's light and dark kept), varied
// leaf to leaf, some dried brown. A soft contact shadow under each. The relief pass writes their
// normals into the prepass buffer, so the game's lights light their curls.
//
// FAR OFF a leaf is under a pixel: there the cells give way to their mean -- the sets' mean colour
// over the share of the ground they would hide -- before they can shimmer. Past _VLFade.y from the
// camera nothing is drawn at all (the pass returns after one depth and one map read).
#ifndef VL_FALLEN_LEAVES_INCLUDED
#define VL_FALLEN_LEAVES_INCLUDED

#include "UnityCG.cginc"

sampler2D_float _CameraDepthTexture;
sampler2D _VLMap;
sampler2D _VLAtlas0, _VLNormal0, _VLAtlas1, _VLNormal1;

float4 _VLMapRect;  // xy: the map's corner (world x, z); z: 1 / its size (m); w: the height its g is over (m)
float4 _VLMapStep;  // x: one texel in uv; y: one texel in metres
float4 _VLBox;      // the square drawn: xy min x, z; zw max x, z
float4 _VLFade;     // x: distance from the camera (m) where they begin to fade; y: where they are gone; z: the square's edge fade (m)
float4 _VLReach;    // x: how far below the ground (m); y: above; z: the fade beyond both (m); w: metres added per km away
float4 _VLReachLoose; // the same, for the colour pass held to the terrain and roads by the game's decal stencil

float4 _VLLeafSize; // x: the set's leaf size (m); y: density (0 .. ~2.6, the storm's amount in it); z: recolour 0..1; w: variety 0..1
float4 _VLLeafLook; // x: dried share; y: unused; z: 2 = two sets, else one; w: the grids' offset (m)
float4 _VLPal0, _VLPal1, _VLPal2, _VLPal3; // the palette, linear
float _VLPalN;      // colours used, 1..4
float4 _VLMean;     // rgb: the leaves' colour far off (linear); a: one grid's share of the ground where full
float4 _VLUnits;    // xy: the first set's leaf unit in uv; zw: the second's
float4 _VLLum;      // x: the first set's mean luminance; y: the second's
float4 _VLRect[32]; // each leaf's box in its atlas: xy centre (uv), zw half size

#define VLLeafCell 0.8
#define VLLeafLayers 5
#define VLLeafStep 0.25

struct VLv2f
{
    float4 pos : SV_POSITION;
    float3 worldPos : TEXCOORD0;
    float4 screenPos : TEXCOORD1;
};

VLv2f VLVert(appdata_base v)
{
    VLv2f o;
    o.pos = UnityObjectToClipPos(v.vertex);
    o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
    o.screenPos = ComputeScreenPos(o.pos);
    return o;
}

// Pcg3d (Jarzynski & Olano, "Hash Functions for GPU Rendering", JCGT 2020): the same bits on every GPU.
uint3 VLPcg(uint3 v)
{
    v = v * 1664525u + 1013904223u;
    v.x += v.y * v.z;
    v.y += v.z * v.x;
    v.z += v.x * v.y;
    v ^= v >> 16u;
    v.x += v.y * v.z;
    v.y += v.z * v.x;
    v.z += v.x * v.y;
    return v;
}

float4 VLRnd(int2 c, int layer)
{
    uint3 a = VLPcg(uint3(int3(c.x, c.y, layer * 131 + 7) + 1048576));
    uint3 b = VLPcg(a.zxy ^ 2654435769u);
    return float4(a, b.x) * (1.0 / 4294967295.0);
}

float2 VLMapUv(float2 xz)
{
    return (xz - _VLMapRect.xy) * _VLMapRect.z;
}

float VLGround(float2 uv)
{
    return tex2Dlod(_VLMap, float4(uv, 0.0, 0.0)).g + _VLMapRect.w;
}

// How thick the leaves lie at a world point (0 .. ~2.6): the crowns' share, faded at the square's edge.
float VLDensity(float2 xz)
{
    float crown = tex2Dlod(_VLMap, float4(VLMapUv(xz), 0.0, 0.0)).r;
    float2 edge = min(xz - _VLBox.xy, _VLBox.zw - xz);
    float inside = saturate(min(edge.x, edge.y) / _VLFade.z);
    return crown * inside * _VLLeafSize.y;
}

float3 VLHsv(float3 c)
{
    float4 K = float4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
    float4 p = lerp(float4(c.bg, K.wz), float4(c.gb, K.xy), step(c.b, c.g));
    float4 q = lerp(float4(p.xyw, c.r), float4(c.r, p.yzx), step(p.x, c.r));
    float d = q.x - min(q.w, q.y);
    return float3(abs(q.z + (q.w - q.y) / (6.0 * d + 1e-10)), d / (q.x + 1e-10), q.x);
}

float3 VLRgb(float3 c)
{
    float3 p = abs(frac(c.xxx + float3(1.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0);
    return c.z * lerp(float3(1.0, 1.0, 1.0), saturate(p - 1.0), c.y);
}

// An OpenGL-convention normal map texel (as the scans come, not Unity's packed form).
float3 VLNormalOf(float4 t)
{
    float2 xy = t.rg * 2.0 - 1.0;
    return float3(xy, sqrt(saturate(1.0 - dot(xy, xy))));
}

struct VLLeaves
{
    float4 colour;  // premultiplied: the leaves' albedo over a black shadow, alpha what they hide
    float4 normal;  // premultiplied: the leaves' normals (encoded 0..1), alpha their opacity
};

// One leaf's colour: the scan's, or the palette's with the scan's detail; varied, dried. (Wet is the
// wet ground pass's: it darkens them after the final pass as any other porous ground.)
float3 VLLeafColour(float3 scan, float4 r2, bool second)
{
    float lum = dot(scan, float3(0.2126, 0.7152, 0.0722));
    float pick = frac(r2.y * 7.7) * _VLPalN;
    float3 pal = _VLPal0.rgb;
    if (pick >= 1.0) pal = _VLPal1.rgb;
    if (pick >= 2.0) pal = _VLPal2.rgb;
    if (pick >= 3.0) pal = _VLPal3.rgb;
    float mean = max(second ? _VLLum.y : _VLLum.x, 1e-3);
    float3 c = lerp(scan, pal * (lum / mean), _VLLeafSize.z);

    float v = _VLLeafSize.w;
    if (v > 0.001)
    {
        float3 hsv = VLHsv(c);
        hsv.x = frac(hsv.x + (r2.y - 0.5) * 0.06 * v);
        hsv.y = saturate(hsv.y * (1.0 + (r2.z - 0.5) * 0.5 * v));
        hsv.z = hsv.z * (1.0 + (frac(r2.w * 3.7) - 0.5) * 0.7 * v);
        c = VLRgb(hsv);
    }

    if (frac(r2.x * 53.7) < _VLLeafLook.x)
    {
        float l = dot(c, float3(0.2126, 0.7152, 0.0722));
        c = lerp(c, l * float3(1.15, 0.78, 0.5) * 0.8, 0.7);
    }

    return max(c, 0.0);
}

// The leaves at the scene's point p (gn: the ground's normal there; dpdx, dpdy: one pixel's step on
// the surface; here: the density at p). Both passes call it.
VLLeaves VLLeavesAt(float3 p, float3 gn, float3 dpdx, float3 dpdy, float here, bool wantNormal)
{
    VLLeaves o;
    o.colour = float4(0.0, 0.0, 0.0, 0.0);
    o.normal = float4(0.0, 0.0, 0.0, 0.0);

    float size = _VLLeafSize.x;
    float cs = size * VLLeafCell;
    // A pixel's size on the ground by its AREA (at a slant it is long one way only: the leaves stay
    // leaves there, their textures filtered along the long side by the gradients).
    float px = max(sqrt(length(dpdx) * length(dpdy)), 1e-4);
    // The relief hands over sooner (2026-12-04): a leaf's curls and veins don't show under ~3-6 px, and its loop
    // costs as much as the colour's. The colour keeps every leaf down to 1.5-4 px.
    float far = wantNormal ? 1.0 - smoothstep(3.0, 6.0, cs / px) : 1.0 - smoothstep(1.5, 4.0, cs / px);

    [branch] if (far < 0.999)
    {
        float2 gxw = dpdx.xz, gyw = dpdy.xz;
        float sharp = saturate(size / px / 100.0);
        [loop] for (int l = 0; l < VLLeafLayers; l++)
        {
            // Grids this pixel's density cannot reach (a neighbour's may be a little higher).
            if (here + 0.4 - l * VLLeafStep <= 0.0)
                break;

            float2 off = float2(0.37, 0.61) * (l * cs) + _VLLeafLook.w;
            int2 b = (int2)floor((p.xz - off) / cs);
            [loop] for (int j = -1; j <= 1; j++)
            {
                [loop] for (int i = -1; i <= 1; i++)
                {
                    int2 c = b + int2(i, j);
                    float2 cc = ((float2)c + 0.5) * cs + off;
                    float4 r = VLRnd(c, l);
                    float pr = saturate(VLDensity(cc) - l * VLLeafStep);
                    if (r.x >= pr)
                        continue;

                    float4 r2 = VLRnd(c, l + 50);
                    int li = _VLLeafLook.z > 1.5 ? (int)(r2.x * 32.0) : (int)(r2.x * 16.0);
                    li = min(li, 31);
                    bool second = li >= 16;
                    float4 R = _VLRect[li];
                    float2 K = second ? _VLUnits.zw : _VLUnits.xy;

                    float2 ctr = cc + (r.yz - 0.5) * (0.6 * cs);
                    float s = size * (0.75 + 0.5 * frac(r2.w * 7.13));
                    float an = r.w * 6.2831853;
                    float ca = cos(an), sa = sin(an);
                    float2 d = p.xz - ctr;
                    float2 q = float2(ca * d.x + sa * d.y, -sa * d.x + ca * d.y) / s;
                    float2 uv = R.xy + q * K;
                    float2 ds = d - float2(0.45, -0.55) * (0.05 * s);
                    float2 qs = float2(ca * ds.x + sa * ds.y, -sa * ds.x + ca * ds.y) / s;
                    float2 uvs = R.xy + qs * K;
                    bool inA = all(abs(uv - R.xy) < R.zw);
                    bool inS = all(abs(uvs - R.xy) < R.zw);
                    if (!inA && !inS)
                        continue;

                    float2 gx = float2(ca * gxw.x + sa * gxw.y, -sa * gxw.x + ca * gxw.y) / s * K;
                    float2 gy = float2(ca * gyw.x + sa * gyw.y, -sa * gyw.x + ca * gyw.y) / s * K;
                    float4 tc = float4(0.0, 0.0, 0.0, 0.0);
                    float4 tn = float4(0.5, 0.5, 1.0, 1.0);
                    float sh = 0.0;
                    if (second)
                    {
                        if (inA)
                        {
                            tc = tex2Dgrad(_VLAtlas1, uv, gx, gy);
                            if (wantNormal)
                                tn = tex2Dgrad(_VLNormal1, uv, gx, gy);
                        }
                        if (inS)
                            sh = tex2Dgrad(_VLAtlas1, uvs, gx * 3.0, gy * 3.0).a;
                    }
                    else
                    {
                        if (inA)
                        {
                            tc = tex2Dgrad(_VLAtlas0, uv, gx, gy);
                            if (wantNormal)
                                tn = tex2Dgrad(_VLNormal0, uv, gx, gy);
                        }
                        if (inS)
                            sh = tex2Dgrad(_VLAtlas0, uvs, gx * 3.0, gy * 3.0).a;
                    }

                    float a = lerp(tc.a, smoothstep(0.35, 0.65, tc.a), sharp);

                    // The shadow darkens what lies below this leaf (the ground, the leaves under it).
                    float dark = 0.4 * sh * (1.0 - a);
                    o.colour = float4(o.colour.rgb * (1.0 - dark), dark + o.colour.a * (1.0 - dark));
                    if (a > 0.002)
                    {
                        float3 lc = VLLeafColour(tc.rgb, r2, second);
                        o.colour = float4(lc * a + o.colour.rgb * (1.0 - a), a + o.colour.a * (1.0 - a));
                        if (wantNormal)
                        {
                            float3 tnl = VLNormalOf(tn);
                            // The leaf's frame on the ground: its image x along (ca, sa), y along (-sa, ca).
                            float3 nw = float3(ca * tnl.x - sa * tnl.y, tnl.z, sa * tnl.x + ca * tnl.y);
                            nw = normalize(nw + (gn - float3(0.0, 1.0, 0.0)));
                            o.normal = float4((nw * 0.5 + 0.5) * a + o.normal.rgb * (1.0 - a), a + o.normal.a * (1.0 - a));
                        }
                    }
                }
            }
        }
    }

    [branch] if (far > 0.001)
    {
        float bare = 1.0;
        [unroll] for (int k = 0; k < VLLeafLayers; k++)
            bare *= 1.0 - saturate(here - k * VLLeafStep) * _VLMean.a;
        float cover = 1.0 - bare;
        float4 farColour = float4(_VLMean.rgb * cover, cover);
        o.colour = lerp(o.colour, farColour, far);
        o.normal = lerp(o.normal, float4((gn * 0.5 + 0.5) * cover, cover), far);
    }

    return o;
}

// The point of the scene at screen position uv, on the ray through onBox (a point of the box there).
float3 VLScenePoint(float2 uv, float3 onBox, float3 origin, float3 forward)
{
    float3 dir = normalize(onBox - origin);
    float eye = LinearEyeDepth(tex2Dlod(_CameraDepthTexture, float4(uv, 0.0, 0.0)).r);
    return origin + dir * (eye / max(dot(dir, forward), 1e-4));
}

// The whole evaluation for a pixel of the box: the scene's point, where it lies (the square, the
// distance, the density there: most pixels end here, after one depth and one map read), the
// ground's tests (on the ground's height, facing as it does; looser under the stencil), then the
// leaves there, faded by the tests.
VLLeaves VLLeavesEvaluate(VLv2f i, bool wantNormal, bool loose)
{
    VLLeaves none;
    none.colour = float4(0.0, 0.0, 0.0, 0.0);
    none.normal = float4(0.0, 0.0, 0.0, 0.0);

    // Everything needing a derivative first, before any branch.
    float2 suv = i.screenPos.xy / i.screenPos.w;
    float2 sdx = ddx(suv);
    float2 sdy = ddy(suv);
    float3 wdx = ddx(i.worldPos);
    float3 wdy = ddy(i.worldPos);

    float3 origin = _WorldSpaceCameraPos;
    float3 forward = -UNITY_MATRIX_V[2].xyz;
    float3 p = VLScenePoint(suv, i.worldPos, origin, forward);

    if (p.x < _VLBox.x || p.z < _VLBox.y || p.x >= _VLBox.z || p.z >= _VLBox.w)
        return none;
    float dist = length(p - origin);
    float reachFade = 1.0 - smoothstep(_VLFade.x, _VLFade.y, dist);
    if (reachFade <= 0.0)
        return none;
    float here = VLDensity(p.xz);
    if (here <= 0.001)
        return none;

    float eye = dot(p - origin, forward);
    float3 pr = VLScenePoint(suv + sdx, i.worldPos + wdx, origin, forward);
    float3 pl = VLScenePoint(suv - sdx, i.worldPos - wdx, origin, forward);
    float3 pu = VLScenePoint(suv + sdy, i.worldPos + wdy, origin, forward);
    float3 pd = VLScenePoint(suv - sdy, i.worldPos - wdy, origin, forward);
    float er = abs(dot(pr - p, forward)) + (any(abs(suv + sdx - 0.5) > 0.5) ? 1e6 : 0.0);
    float el = abs(dot(p - pl, forward)) + (any(abs(suv - sdx - 0.5) > 0.5) ? 1e6 : 0.0);
    float eu = abs(dot(pu - p, forward)) + (any(abs(suv + sdy - 0.5) > 0.5) ? 1e6 : 0.0);
    float ed = abs(dot(p - pd, forward)) + (any(abs(suv - sdy - 0.5) > 0.5) ? 1e6 : 0.0);
    float3 dpdx = er < el ? pr - p : p - pl;
    float3 dpdy = eu < ed ? pu - p : p - pd;
    float3 sn = normalize(cross(dpdy, dpdx));
    sn = dot(sn, origin - p) < 0.0 ? -sn : sn;

    float2 muv = VLMapUv(p.xz);
    float ground = VLGround(muv);
    float hx = VLGround(muv + float2(_VLMapStep.x, 0.0));
    float hz = VLGround(muv + float2(0.0, _VLMapStep.x));
    float3 gn = normalize(float3(-(hx - ground), _VLMapStep.y, -(hz - ground)));

    float farKm = eye * 0.001;
    float dh = p.y - ground;
    float facingDot = dot(sn, gn);
    float4 reachV = loose ? _VLReachLoose : _VLReach;
    float extra = farKm * reachV.w;
    float below = reachV.x + extra, above = reachV.y + extra * 0.6;
    float reach = smoothstep(-below - reachV.z, -below, dh) * (1.0 - smoothstep(above, above + reachV.z, dh));
    float facingMin = loose ? lerp(0.2, 0.08, saturate(farKm * 0.5)) : lerp(0.6, 0.35, saturate(farKm * 0.5));
    float facing = smoothstep(facingMin, facingMin + (loose ? 0.15 : 0.2), facingDot);
    float keep = reach * facing * reachFade;
    if (keep < 0.002)
        return none;

    VLLeaves o = VLLeavesAt(p, gn, dpdx, dpdy, here, wantNormal);
    o.colour *= keep;
    o.normal *= keep;
    return o;
}

#endif
