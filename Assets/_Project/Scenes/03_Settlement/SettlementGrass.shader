Shader "NutNut/Settlement/Grass"
{
    Properties
    {
        _RootColor ("Root Color", Color) = (0.22, 0.28, 0.13, 1)
        _TipColor ("Tip Color", Color) = (0.64, 0.69, 0.37, 1)
        [NoScaleOffset] _BladeRibs ("Blade Veins and Fold", 2D) = "gray" {}
        _BladeBase ("Blade Base (Object Y)", Float) = -0.045
        _BladeHeight ("Blade Height (Object Units)", Float) = 0.30
        _WindStrength ("Wind Bend / Height", Range(0, 0.35)) = 0.13
        _WindSpeed ("Wind Speed", Range(0, 5)) = 1.65
        _FadeEnd ("Meadow fade distance (0 disables)", Float) = 0
        _MeadowField ("Meadow pigment and growth", 2D) = "black" {}
        [NoScaleOffset] _GroundTransition ("Earth colour and painted floor weight", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" "DisableBatching"="True" }
        Cull Off
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Meadow/MeadowWind.hlsl"
        float4 _SettlementGrassActor;
        TEXTURE2D(_GroundTransition);
        SAMPLER(sampler_GroundTransition);

        CBUFFER_START(UnityPerMaterial)
            half4 _RootColor;
            half4 _TipColor;
            float _BladeBase;
            float _BladeHeight;
            float _WindStrength;
            float _WindSpeed;
            float _FadeEnd;
            float4 _MeadowField_ST;
        CBUFFER_END

        struct BladeVertex
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 bladeUV : TEXCOORD0;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 BendGrass(float3 positionOS, out float height, out float gust, out half4 ground)
        {
            float3 positionWS = TransformObjectToWorld(positionOS);
            float bladeHeight = max(_BladeHeight, 0.001);
            height = saturate((positionOS.y - _BladeBase) / bladeHeight);
            float worldHeight = length(mul((float3x3)GetObjectToWorldMatrix(), float3(0, bladeHeight, 0)));
            float time = _Time.y * _WindSpeed;
            gust = MeadowGust(positionWS.xz, _Time.y);
            float ripple = sin(dot(positionWS.xz, float2(1.58,-.83)) - time * 2.12);
            float wave = .10 + 1.12 * gust + .17 * ripple;
            // Keep the stem fixed at the soil line, including clumps with a buried pivot.
            float bend = saturate((positionOS.y - max(0.0, _BladeBase)) / bladeHeight);
            ground = 1;
            #ifdef _MEADOW_FIELD
                float2 uv = positionWS.xz * _MeadowField_ST.xy + _MeadowField_ST.zw;
                ground = SAMPLE_TEXTURE2D_LOD(_GroundTransition, sampler_GroundTransition, uv, 0);
                float growth = lerp(.60, 1.0, ground.a);
                positionWS.y -= (1.0 - growth) * worldHeight * bend;
                worldHeight *= growth;
            #endif
            positionWS.xz += float2(0.86, 0.51) * (worldHeight * _WindStrength * wave * bend * bend);
            positionWS.y -= .055 * worldHeight * wave * wave * bend * bend;
            if (_FadeEnd > 0)
            {
                float3 delta = positionWS - _SettlementGrassActor.xyz;
                float contact = saturate(1.0 - dot(delta.xz, delta.xz) * 2.35) *
                    saturate(1.3 - abs(delta.y)) * _SettlementGrassActor.w * bend;
                positionWS.xz += delta.xz * contact * 1.20;
                positionWS.y -= contact * worldHeight * .32;
                // Lower the blades into the matching ground colour before their cell is culled.
                float3 pivot = TransformObjectToWorld(float3(0, 0, 0));
                float dist = distance(pivot, GetCameraPositionWS());
                float fade = smoothstep(_FadeEnd - 9.0, _FadeEnd, dist);
                positionWS.y -= fade * max(0.0, positionWS.y - pivot.y + .09 * worldHeight);
            }
            return positionWS;
        }

        // Thin blades receive light from both sides and from the sky above the clump.
        half3 GrassNormal(half3 normalWS, half faceSign)
        {
            half3 n = NormalizeNormalPerPixel(normalWS) * faceSign;
            if (_FadeEnd > 0) return normalize(half3(n.x * .22h, 1.0h, n.z * .22h));
            return normalize(half3(n.x * 0.62h, 0.70h + abs(n.y) * 0.30h, n.z * 0.62h));
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_vertex _MEADOW_FIELD
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BladeRibs);
            SAMPLER(sampler_BladeRibs);
            TEXTURE2D(_MeadowField);
            SAMPLER(sampler_MeadowField);

            #include "Lighting/VillageLight.hlsl"
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half3 albedo : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                float3 leafSurface : TEXCOORD5;
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    half3 vertexLight : TEXCOORD4;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(BladeVertex input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float height, crest;
                half4 ground;
                output.positionWS = BendGrass(input.positionOS, height, crest, ground);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                float2 origin = TransformObjectToWorld(float3(0, 0, 0)).xz;
                float hue = frac(dot(origin, float2(0.75488, 0.56984))) * 2.0 - 1.0;
                output.albedo = lerp(_RootColor.rgb, _TipColor.rgb, smoothstep(0.0, 1.0, height));
                output.albedo *= 1.0h + half3(0.065h, 0.018h, -0.052h) * hue;
                #ifdef _MEADOW_FIELD
                    float2 fieldUV = output.positionWS.xz * _MeadowField_ST.xy + _MeadowField_ST.zw;
                    half3 field = SAMPLE_TEXTURE2D_LOD(_MeadowField, sampler_MeadowField, fieldUV, 0).rgb;
                    half lightTip = smoothstep(.06h, .83h, height);
                    output.albedo = field * lerp(.76h, 1.19h, lightTip) *
                        lerp(half3(1,1,1), half3(1.29h,1.12h,.90h), lightTip * crest);
                    output.albedo = lerp(output.albedo, ground.rgb, .55h * (1.0h-ground.a) * (1.0h-lightTip));
                #endif
                // The folded blades have a longitudinal UV and a green vertex-color mask.
                output.leafSurface = float3(input.bladeUV, saturate(input.color.g - input.color.r));
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    output.vertexLight = VertexLighting(output.positionWS, GrassNormal(output.normalWS, 1.0h));
                #endif
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                InputData lighting = (InputData)0;
                lighting.positionWS = input.positionWS;
                lighting.positionCS = input.positionCS;
                lighting.normalWS = GrassNormal(input.normalWS, IS_FRONT_VFACE(face, 1.0h, -1.0h));
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                lighting.shadowMask = half4(1, 1, 1, 1);
                lighting.bakedGI = SampleSH(lighting.normalWS);
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    lighting.vertexLighting = input.vertexLight;
                #endif
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = input.albedo * VillageDistantShade(input.positionWS);
                if (input.leafSurface.z > 0.5)
                {
                    half3 rib = SAMPLE_TEXTURE2D(_BladeRibs, sampler_BladeRibs, input.leafSurface.xy).rgb;
                    surface.albedo *= 0.30h + 1.1h * rib;
                }
                surface.occlusion = 1.0h;
                surface.alpha = 1.0h;
                half3 color = UniversalFragmentBlinnPhong(lighting, surface).rgb;
                half fog = InitializeInputDataFog(float4(input.positionWS, 1), input.fogFactor);
                return half4(MixFog(color, fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma shader_feature_local_vertex _MEADOW_FIELD
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;

            float4 ShadowVert(BladeVertex input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float height, gust;
                half4 ground;
                float3 p = BendGrass(input.positionOS, height, gust, ground);
                half3 n = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 light = normalize(_LightPosition - p);
                #else
                    float3 light = _LightDirection;
                #endif
                n *= dot(n, light) < 0 ? -1 : 1;
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, light)));
            }
            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma shader_feature_local_vertex _MEADOW_FIELD
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            DepthVaryings DepthVert(BladeVertex input)
            {
                DepthVaryings output = (DepthVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float height, gust;
                half4 ground;
                output.positionCS = TransformWorldToHClip(BendGrass(input.positionOS, height, gust, ground));
                return output;
            }
            half DepthFrag(DepthVaryings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex NormalsVert
            #pragma shader_feature_local_vertex _MEADOW_FIELD
            #pragma fragment NormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"
            struct NormalVaryings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            NormalVaryings NormalsVert(BladeVertex input)
            {
                NormalVaryings output = (NormalVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float height, gust;
                half4 ground;
                output.positionCS = TransformWorldToHClip(BendGrass(input.positionOS, height, gust, ground));
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }
            void NormalsFrag(NormalVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC,
                out half4 outNormal : SV_Target0
                #ifdef _WRITE_RENDERING_LAYERS
                    , out uint outLayer : SV_Target1
                #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 n = GrassNormal(input.normalWS, IS_FRONT_VFACE(face, 1.0h, -1.0h));
                #if defined(_GBUFFER_NORMALS_OCT)
                    outNormal = half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n) * 0.5 + 0.5)), 0);
                #else
                    outNormal = half4(n, 0);
                #endif
                #ifdef _WRITE_RENDERING_LAYERS
                    outLayer = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }
}
