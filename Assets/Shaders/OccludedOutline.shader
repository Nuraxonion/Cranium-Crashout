// Used by PlayerOutline: a copy of the player mesh drawn only where something else is between it
// and the camera (ZTest Greater) and the player isn't visible at that pixel (stencil bit 64,
// set by Hidden/Cranium/OutlineMask). Unlit: a colored rim at the silhouette (fresnel) plus an
// optional faint fill. Each pixel is drawn once (the pass sets bit 64 too), so overlapping
// parts don't add up.
Shader "Hidden/Cranium/OccludedOutline"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.92, 0.016, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.9
        _Thickness ("Rim thickness", Range(0, 1)) = 0.35
        _Softness ("Rim softness", Range(0.01, 1)) = 0.15
        _Fill ("Fill (share of opacity)", Range(0, 1)) = 0.15
        _DepthOffset ("Depth offset toward the camera (m)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "OccludedOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Greater
            Cull Back

            Stencil
            {
                Ref 64
                ReadMask 64
                WriteMask 64
                Comp NotEqual
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Opacity;
                half _Thickness;
                half _Softness;
                half _Fill;
                float _DepthOffset;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 positionVS = TransformWorldToView(positionWS);
                // View space looks down -z: adding moves the point toward the camera, so occluders
                // closer than _DepthOffset to the body no longer count as "in front".
                positionVS.z += _DepthOffset;
                output.positionCS = TransformWViewToHClip(positionVS);
                output.positionWS = positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half rim = 1.0h - saturate(abs(dot(normalWS, viewWS)));

                half start = 1.0h - _Thickness;
                half edge = smoothstep(start - _Softness, start + _Softness, rim);
                half alpha = _Color.a * _Opacity * max(edge, _Fill);
                return half4(_Color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
