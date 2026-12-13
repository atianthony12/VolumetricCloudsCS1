// CLOUDS FORM AND FADE, WORKED OUT ONCE (2026-12-12, Sky/LifeBake.cs). The lifecycle's near read of the weather map
// (CloudCommon's LifeLookAt, its two reads and LifeBlend) depends on nothing but the map's uv and the clock, so this
// pass works it out once per texel of the map, into a map of the same size: r = the blended weather, a = the blended
// normal score. The cloud, air and shadow materials then read that map in place of the weather and score textures,
// with the lifecycle's switch off (_LifeClock.z = 0: the plain reads), where until now every density read along every
// ray worked it out. The same functions as the materials that work it out themselves: nothing here is a second copy.
Shader "VolumetricClouds/LifeBake"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" }

        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always

            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            // The lifecycle's code is the extras' (VC_PLUS): this pass is only ever drawn while they are.
            #define VC_PLUS
            #include "UnityCG.cginc"
            #include "CloudCommon.cginc"

            float _VCProbe;   // 1: write the check's colour and nothing else (Sky/CloudShaders.cs, as the other cloud passes)

            // A texel's centre (Graphics.Blit into a target the size of the weather map): the lifecycle's look there, as
            // FarLookAt takes it for a density read at that uv, and the two reads at its offsets (whole texels apart, so
            // each read lands on a texel's centre too).
            float4 frag(v2f_img i) : SV_Target
            {
                if (_VCProbe > 0.5)
                    return float4(0.25, 0.5, 0.75, 1.0);

                float2 uv = i.uv;
                LifeLook L = LifeLookAt(uv);
                float weather = LifeBlend(tex2Dlod(_WeatherTex, float4(uv + L.off.xy, 0, 0)).r,
                                          tex2Dlod(_WeatherTex, float4(uv + L.off.zw, 0, 0)).r, _CurveStats.x, L.w);
                float score = LifeBlend(VC_TEX2D_LOD0(_WeatherScoreTex, _WeatherScoreTex, uv + L.off.xy).a,
                                        VC_TEX2D_LOD0(_WeatherScoreTex, _WeatherScoreTex, uv + L.off.zw).a, _CurveStats.z, L.w);
                return float4(weather, 0.0, 0.0, score);
            }
            ENDCG
        }
    }

    Fallback Off
}
