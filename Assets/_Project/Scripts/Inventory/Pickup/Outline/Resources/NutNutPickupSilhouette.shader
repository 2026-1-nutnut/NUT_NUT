Shader "NutNut/Pickup Silhouette"
{
    Properties
    {
        _OutlineWidth("Outline width (pixels)", Float) = 2.5
        [HideInInspector] _ColorMask("Color mask", Int) = 15
        [HideInInspector] _StencilComp("Stencil comparison", Int) = 6
        [HideInInspector] _StencilPass("Stencil operation", Int) = 0
        [HideInInspector] _StencilWriteMask("Stencil write mask", Int) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+50" }
        Pass
        {
            Name "PickupSilhouette"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            ColorMask [_ColorMask]
            Stencil
            {
                // URP reserves the lower four bits for users. Touch only bit 0.
                Ref 1
                ReadMask 1
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail Keep
                ZFail Keep
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _OutlineWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float4 positionCS = TransformObjectToHClip(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 normalCS = mul(UNITY_MATRIX_VP, float4(normalWS, 0.0));
                // Project the normal as a direction at this vertex. Normalize in
                // pixel space so perspective, aspect ratio and distance preserve
                // the requested thickness, with no camera lookup from scripts.
                float2 direction = (normalCS.xy * positionCS.w - positionCS.xy * normalCS.w) * _ScaledScreenParams.xy;
                direction *= rsqrt(max(dot(direction, direction), 0.00000001));
                positionCS.xy += direction * (2.0 * _OutlineWidth / _ScaledScreenParams.xy) * positionCS.w;
                output.positionCS = positionCS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                // Scene tonemapping compresses unit white into grey. Supply
                // neutral HDR white so the visible rim stays white afterwards.
                return half4(4.0, 4.0, 4.0, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
