Shader "NutNut/Settlement/Hearth Chimney Smoke"
{
    Properties
    {
        [MainTexture] _BaseMap("Cottage atlas", 2D) = "white" {}
        [MainColor] _BaseColor("Smoke tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "DisableBatching" = "True"
        }
        Pass
        {
            Name "Chimney smoke"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SmokeVertex
            #pragma fragment SmokeFragment
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #include "../Meadow/MeadowWind.hlsl"
            #include "../Lighting/VillageLight.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 plume : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 light : TEXCOORD1;
                half density : TEXCOORD2;
                half fog : TEXCOORD3;
                float3 positionWS : TEXCOORD4;
                half3 normalWS : TEXCOORD5;
            };

            float2 RotateXZ(float2 offset, float2 sinCos)
            {
                return float2(sinCos.y * offset.x - sinCos.x * offset.y,
                              sinCos.x * offset.x + sinCos.y * offset.y);
            }

            Varyings SmokeVertex(Attributes input)
            {
                Varyings output;
                float3 position = input.positionOS;
                float height = saturate(position.y / 1.011);
                float t = _Time.y;
                float seed = input.plume.y * 6.283185;
                float curl = sin(6.8 * height - 2.4 * t + seed);
                float2 drift = float2(0, 0);
                float angle;
                float density;
                float travelHeight;
                if (input.plume.x < 0)
                {
                    // The inlet ring has zero travel. Changes in width and lean move upward from it.
                    float freeHeight = smoothstep(0.0, 0.45, height);
                    position.xz *= lerp(1.0, 0.65 + 0.09 * curl, freeHeight);
                    drift = freeHeight * float2(-0.045 + 0.047 * curl,
                                                  0.042 * sin(5.4 * height - 1.75 * t));
                    position.y *= 0.84 + freeHeight * 0.038 * curl;
                    angle = freeHeight * (0.55 + 0.21 * curl);
                    travelHeight = 0.80 * position.y;
                    density = lerp(0.72, 0.05, smoothstep(0.37, 1.0, height));
                }
                else
                {
                    // Each copy advects for one lifetime. It has zero density at both ends of the wrap.
                    float age = frac(t / 4.8 + input.plume.x);
                    float turn = sin(age * 4.7 + seed + height * 2.3);
                    angle = seed + 0.68 * age * turn;
                    float expansion = lerp(0.39, 1.32, age) * (1.0 + 0.10 * curl);
                    // Roll each sculpted billow around its own centre instead of shearing its shell along the wind.
                    position.xz += float2(0.34, 0.07) * height;
                    position.xz *= expansion * lerp(0.16, 1.0, smoothstep(0.0, 0.25, height));
                    float lift = 0.11 + 1.60 * age;
                    float thickness = lerp(0.65, 1.08, age);
                    position.y = lift + position.y * (thickness + 0.055 * curl);
                    travelHeight = lift + thickness * lerp(0.49, height, 0.22);
                    drift += age * float2(0.115 * turn, 0.10 * sin(4.0 * age + seed));
                    density = 0.67 * smoothstep(0.0, 0.15, age) *
                              (1.0 - smoothstep(0.49, 1.0, age)) *
                              lerp(0.15, 1.0, smoothstep(0.0, 0.27, height));
                }

                // A low oak bough overhangs this flue. The rising column bends
                // through the open gap on its southeast side.
                float rise = max(travelHeight, 0.0);
                float alongBough = rise - 0.15 * (1.0 - exp(-rise / 0.15));
                drift += float2(0.625, -1.083) * alongBough;
                float2 rot;
                sincos(angle, rot.x, rot.y);
                position.xz = RotateXZ(position.xz, rot) + drift;
                half3 normalOS = input.normalOS;
                normalOS.xz = RotateXZ(normalOS.xz, rot);
                half3 normalWS = TransformObjectToWorldNormal(normalOS);
                Light sun = GetMainLight();
                half wrap = saturate(0.52h + 0.36h * dot(normalWS, sun.direction));
                half3 ambient = lerp(SampleSH(normalWS), SampleSH(half3(0, 1, 0)), 0.64h);
                output.light = 1.25h * ambient + sun.color * (0.65h * wrap);
                output.normalWS = normalWS;
                output.positionWS = TransformObjectToWorld(position);
                float crest = MeadowGust(output.positionWS.xz, t - 1.25);
                float puff = saturate(1 - abs(_TownMovement.x - 5.8 - rise * 1.8) * 1.3);
                output.positionWS.xz += float2(.23, .11) * crest * rise;
                output.positionWS.y += puff * rise * .18;
                density = lerp(density, 1, puff * .42 * saturate(rise * 3));
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                float eddy = sin(7.8 * height - 2.0 * t + seed + dot(input.positionOS.xz, float2(4.1, 3.2)));
                output.density = density * (0.83 + 0.17 * eddy);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 SmokeFragment(Varyings input) : SV_Target
            {
                half4 atlas = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                half3 light = input.light;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    half3 normalWS = normalize(input.normalWS);
                    half3 scattered = 0;
                    #if defined(_LIGHT_LAYERS)
                        uint layers = GetMeshRenderingLayer();
                    #endif
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light lamp = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                        #if defined(_LIGHT_LAYERS)
                            if (!IsMatchingLightLayer(lamp.layerMask, layers)) continue;
                        #endif
                        // Light enters a thin billow from both sides; the near side catches more.
                        half response = 0.57h + 0.19h * dot(normalWS, lamp.direction);
                        scattered += lamp.color * (response * lamp.distanceAttenuation * lamp.shadowAttenuation);
                    LIGHT_LOOP_END
                    half peak = max(scattered.r, max(scattered.g, scattered.b));
                    light += scattered / max(1.0h, peak / 0.76h);
                #endif
                half edge = saturate(dot(normalize(input.normalWS), GetWorldSpaceNormalizeViewDir(input.positionWS)));
                half thickness = lerp(0.07h, 1.0h, smoothstep(0.015h, 0.82h, edge));
                // The opaque cottage atlas packs its surface finish into alpha.
                return half4(MixFog(atlas.rgb * light, input.fog), input.density * thickness * _BaseColor.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
