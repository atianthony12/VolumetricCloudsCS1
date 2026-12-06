// Fallen leaves in a storm, their COLOUR (Sky/FallenLeaves.cs): drawn with Graphics.DrawMesh, one box
// over the leaf map's square, in a queue after the game's terrain, roads and decals (the C# side sets
// it). What it lays and why: FallenLeaves.cginc. Premultiplied: the leaves over a soft black contact
// shadow, times the light the scene got there (their relief already in it, from
// FallenLeavesNormals.shader at BeforeLighting). Held by the game's decal stencil to what the terrain
// and the roads draw, so a car or a building under a crown never takes them.
Shader "VolumetricClouds/FallenLeaves"
{
    Properties
    {
        _VLMap ("Leaf map (r crowns, g ground height)", 2D) = "black" {}
        _VLAtlas0 ("Leaves 1 (colour + opacity)", 2D) = "black" {}
        _VLNormal0 ("Leaves 1 normals", 2D) = "gray" {}
        _VLAtlas1 ("Leaves 2 (colour + opacity)", 2D) = "black" {}
        _VLNormal1 ("Leaves 2 normals", 2D) = "gray" {}
    }

    SubShader
    {
        Tags { "Queue" = "AlphaTest+20" "RenderType" = "Opaque" "IgnoreProjector" = "True" }

        Pass
        {
            Name "PREPASS"
            Tags { "LightMode" = "PrepassBase" }
            Cull Front
            ZWrite Off
            ZTest Always
            ColorMask 0

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5   // not 4.0: no Metal code at 4.0 in Unity 5.6 (see CloudRaymarch.shader)
            #include "UnityCG.cginc"

            // Only there so the deferred path draws the FINAL pass (a shader without PrepassBase is not
            // drawn in it): every vertex on one point, so it covers no pixel and costs nothing.
            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                return float4(0.0, 0.0, 0.0, 1.0);
            }

            fixed4 frag() : SV_Target
            {
                return 0;
            }
            ENDCG
        }

        Pass
        {
            Name "FINAL"
            Tags { "LightMode" = "PrepassFinal" }
            Cull Front
            ZWrite Off
            // The box's far faces: a pixel whose scene lies BEYOND them (the sky, the ground past the box)
            // can hold no leaves, and the depth test drops it before the shader runs. (ShaderLab's test
            // reads the same with the reversed depth of D3D11 and Metal.)
            ZTest GEqual
            Blend One OneMinusSrcAlpha
            Stencil
            {
                Ref 1
                ReadMask 1
                WriteMask 0
                Comp Equal
            }

            CGPROGRAM
            #pragma vertex VLVert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile ___ UNITY_HDR_ON
            #include "FallenLeaves.cginc"

            sampler2D _LightBuffer;

            float4 frag(VLv2f i) : SV_Target
            {
                VLLeaves l = VLLeavesEvaluate(i, false, true);
                if (l.colour.a < 0.002)
                    discard;

                half4 light = tex2Dproj(_LightBuffer, UNITY_PROJ_COORD(i.screenPos));
                #ifndef UNITY_HDR_ON
                light = -log2(max(light, half4(0.0001, 0.0001, 0.0001, 0.0001)));
                #endif
                light.rgb += ShadeSH9(float4(0.0, 1.0, 0.0, 1.0));
                return float4(l.colour.rgb * light.rgb, l.colour.a);
            }
            ENDCG
        }
    }

    Fallback Off
}
