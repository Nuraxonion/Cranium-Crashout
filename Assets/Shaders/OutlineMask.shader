// Used by PlayerOutline: an invisible copy of the player mesh that marks (stencil bit 64) every
// pixel where the player itself is the closest surface. The outline pass skips those pixels,
// so it never shows where the body is visible, also not where the body or the head hides
// another part of the body (arm in front of the ribs, head over the neck).
Shader "Hidden/Cranium/OutlineMask"
{
    SubShader
    {
        // Drawn with the transparents (after all opaque depth is in), before the outline (+10).
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "OutlineMask"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            ColorMask 0
            ZWrite Off
            ZTest LEqual
            Cull Back
            // Same mesh at the same spot as the real body: pull it a hair forward so LEqual passes reliably.
            Offset -1, -1

            Stencil
            {
                Ref 64
                ReadMask 64
                WriteMask 64
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
