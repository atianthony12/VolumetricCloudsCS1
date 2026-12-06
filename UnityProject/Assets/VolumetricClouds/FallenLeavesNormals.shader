// Fallen leaves in a storm, their RELIEF (Sky/FallenLeaves.cs): the scans' normals blended into the
// legacy deferred normals buffer, so the game's lights light each leaf's curls and veins. Drawn only
// from the mod's CommandBuffer at CameraEvent.BeforeLighting (the depth is valid there, the light
// still to come). Premultiplied by the leaves' opacity; ColorMask RGB keeps the specular power in
// alpha. The strict ground tests here (no stencil at this point): a car roof under a crown keeps its
// own normals.
Shader "VolumetricClouds/FallenLeavesNormals"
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
        Tags { "RenderType" = "Opaque" "IgnoreProjector" = "True" }

        Pass
        {
            Name "NORMALS"
            Cull Front
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcAlpha
            ColorMask RGB

            CGPROGRAM
            #pragma vertex VLVert
            #pragma fragment frag
            #pragma target 3.5   // not 4.0: no Metal code at 4.0 in Unity 5.6 (see CloudRaymarch.shader)
            #include "FallenLeaves.cginc"

            float4 frag(VLv2f i) : SV_Target
            {
                VLLeaves l = VLLeavesEvaluate(i, true, false);
                if (l.normal.a < 0.002)
                    discard;
                return l.normal;
            }
            ENDCG
        }
    }

    Fallback Off
}
