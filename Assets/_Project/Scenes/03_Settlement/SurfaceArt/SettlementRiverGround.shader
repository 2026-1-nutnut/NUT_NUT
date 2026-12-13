Shader "NutNut/Settlement/River Ground"
{
    Properties
    {
        [MainTexture] _BaseMap("Ground albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Ground tint", Color) = (1,1,1,1)
        [NoScaleOffset] _RiverbankMask("River footprint", 2D) = "black" {}
        [NoScaleOffset] _GroundTransition("Earth colour and painted floor weight", 2D) = "white" {}
        _BumpMap("Ground normal", 2D) = "bump" {}
        _BumpScale("Normal strength", Float) = 1
        _DetailMask("Detail mask", 2D) = "white" {}
        _DetailAlbedoMap("Detail albedo", 2D) = "linearGrey" {}
        _DetailAlbedoMapScale("Detail albedo strength", Float) = 1
        _DetailNormalMap("Detail normal", 2D) = "bump" {}
        _DetailNormalMapScale("Detail normal strength", Float) = 1
        _Smoothness("Smoothness", Range(0,1)) = 0
        _Metallic("Metallic", Range(0,1)) = 0
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _Surface("Surface", Float) = 0
        [HideInInspector] _SpecularHighlights("Specular highlights", Float) = 0
        [HideInInspector] _EnvironmentReflections("Environment reflections", Float) = 0
        [HideInInspector] _EmissionColor("Emission", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "RiverGround"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _ _DETAIL_MULX2 _DETAIL_SCALED
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_ON
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            TEXTURE2D(_RiverbankMask);
            SAMPLER(sampler_RiverbankMask);
            TEXTURE2D(_GroundTransition);

            #include "../Lighting/VillageLight.hlsl"

            void InitializeRiverGround(float2 uv, float3 world, out SurfaceData surface)
            {
                InitializeStandardLitSurfaceData(uv, surface);
                half4 ground = SAMPLE_TEXTURE2D(_GroundTransition, sampler_RiverbankMask, uv);
                surface.albedo = lerp(ground.rgb, surface.albedo, ground.a);
                // Keep detail where the worn trail rolls into the grass. Broad patches
                // of earth stay quiet in the grazing light at sunrise.
                half edge = 4 * ground.a * (1 - ground.a);
                surface.normalTS = normalize(lerp(half3(0, 0, 1), surface.normalTS, edge));
                // 0..127 is dry, 128..254 is the contact edge, and 255 is submerged.
                half mask = SAMPLE_TEXTURE2D(_RiverbankMask, sampler_RiverbankMask, uv).r;
                half wet = smoothstep(0.50h, 0.92h, mask);
                half3 stone = half3(.34h, .30h, .24h);
                #ifndef UNITY_COLORSPACE_GAMMA
                    stone = SRGBToLinear(stone);
                #endif
                surface.albedo = lerp(surface.albedo, stone, wet) * VillageDistantShade(world);
                surface.emission = surface.albedo * VillageBounce(world) * .64h;
            }
            // Keep the project's URP Lit shading and substitute only the surface albedo.
            #define InitializeStandardLitSurfaceData(uv, surface) InitializeRiverGround(uv, input.positionWS, surface)
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/Meta"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
}
