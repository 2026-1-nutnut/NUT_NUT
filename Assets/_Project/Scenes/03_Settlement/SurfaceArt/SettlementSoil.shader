Shader "NutNut/Settlement/Painted Soil"
{
    Properties
    {
        _BaseMap("Ground colour in world metres", 2D) = "white" {}
        _BaseColor("Soil tint", Color) = (1,1,1,1)
        _MeadowField("Meadow pigment and growth", 2D) = "black" {}
        [NoScaleOffset] _RiverbankMask("Dry bank / submerged soil", 2D) = "black" {}
        [NoScaleOffset] _SoilGrain("Fine soil grain", 2D) = "gray" {}
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Painted soil"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SoilVertex
            #pragma fragment SoilFragment
            #pragma shader_feature_local_fragment _ _MEADOW_FIELD _RIVERBANK_ONLY
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ LIGHTMAP_ON
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitForwardPass.hlsl"
            TEXTURE2D(_SoilGrain);
            SAMPLER(sampler_SoilGrain);
            TEXTURE2D(_MeadowField);
            SAMPLER(sampler_MeadowField);
            TEXTURE2D(_RiverbankMask);
            SAMPLER(sampler_RiverbankMask);
            #include "../Meadow/MeadowWind.hlsl"
            #include "../Lighting/VillageLight.hlsl"

            Varyings SoilVertex(Attributes vertex)
            {
                vertex.texcoord = TransformObjectToWorld(vertex.positionOS.xyz).xz;
                return LitPassVertexSimple(vertex);
            }

            half4 SoilFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half grain = SAMPLE_TEXTURE2D(_SoilGrain, sampler_SoilGrain, input.positionWS.xz * 0.62).r;
                SurfaceData soil = (SurfaceData)0;
                soil.albedo = paint * _BaseColor.rgb * (0.5h + grain);
                #if defined(_MEADOW_FIELD) || defined(_RIVERBANK_ONLY)
                    // The field atlas uses the same UV rectangle as the painted soil.
                    half4 field = SAMPLE_TEXTURE2D(_MeadowField, sampler_MeadowField, input.uv);
                    half growth = smoothstep(.08h, .66h, field.a);
                    #ifdef _RIVERBANK_ONLY
                        growth = 0; // Retain the original cut-bank material on slopes away from water.
                    #endif
                    half crest = MeadowGust(input.positionWS.xz, _Time.y);
                    half3 turf = field.rgb * (.70h + .23h * grain + .085h * crest);
                    // The lower half encodes the dry bank's blend into the meadow.
                    // Only texels covered by water above the visible ground reach one.
                    half bank = SAMPLE_TEXTURE2D(_RiverbankMask, sampler_RiverbankMask, input.uv).r;
                    half submerged = smoothstep(.52h, .97h, bank);
                    soil.albedo = lerp(soil.albedo, turf, max(growth, saturate(bank * 2.0h)) * .86h);
                    half3 bed = half3(.0946h, .0732h, .0470h) * (.50h + grain);
                    soil.albedo = lerp(soil.albedo, bed, submerged);
                #endif
                soil.albedo *= VillageDistantShade(input.positionWS);
                soil.normalTS = half3(0, 0, 1);
                soil.occlusion = 1;
                soil.alpha = 1;
                InputData lighting;
                InitializeInputData(input, soil.normalTS, lighting);
                InitializeBakedGIData(input, lighting);
                half3 colour = UniversalFragmentBlinnPhong(lighting, soil).rgb;
                return half4(MixFog(colour, lighting.fogCoord), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Simple Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Simple Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Simple Lit/DepthNormals"
    }
}
