Shader "NutNut/Settlement/Faceted Oak Crown"
{
    Properties
    {
        [NoScaleOffset] _MaplePigment("Maple pigment", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Back
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        #include "../Meadow/MeadowWind.hlsl"
        #include "../Lighting/VillageLight.hlsl"
        TEXTURE2D(_MaplePigment);
        SAMPLER(sampler_MaplePigment);

        // Each flat panel samples the atlas along its most face-on direction.
        // Object-local coordinates keep the maple markings attached during wind.
        float2 PigmentUV(float3 p, half3 n)
        {
            half3 a = abs(n);
            float2 uv;
            if (a.y >= a.x && a.y >= a.z)
                uv = p.xz + float2(8.9, -5.3);
            else if (a.x >= a.z)
                uv = p.zy + float2(1.7, 13.2);
            else
                uv = p.xy + float2(-11.6, 6.1);
            return uv * 0.03125;
        }

        struct Attributes
        {
            float3 positionOS : POSITION;
            half3 normalOS : NORMAL;
            half4 pigmentAndFlex : COLOR;
        };

        float3 CrownPositionWS(Attributes input)
        {
            float3 position = TransformObjectToWorld(input.positionOS);
            float phase = dot(position.xz, float2(0.18, 0.12)) + _Time.y * 1.1;
            float sway = sin(phase) + 0.21 * sin(1.83 * phase + position.y * 0.2);
            float crest = MeadowGust(position.xz, _Time.y - .68);
            position.xz += float2(.074, .036) * (sway + 1.24 * crest) * input.pigmentAndFlex.a;
            return position;
        }

        struct Surface
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half3 pigment : TEXCOORD2;
            half fog : TEXCOORD3;
            half3 lampBounce : TEXCOORD5;
            float4 pigmentUVAndWeight : TEXCOORD4;
        };

        Surface SurfaceVertex(Attributes input)
        {
            Surface o;
            o.positionWS = CrownPositionWS(input);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            o.pigment = input.pigmentAndFlex.rgb;
            half leaf = step(0.001h, input.pigmentAndFlex.a);
            float distanceToEye = distance(GetCameraPositionWS(), o.positionWS);
            o.pigmentUVAndWeight = float4(PigmentUV(input.positionOS, input.normalOS),
                leaf * (1 - smoothstep(35.0, 105.0, distanceToEye)), leaf);
            #if !defined(UNITY_COLORSPACE_GAMMA)
                o.pigment = SRGBToLinear(o.pigment);
            #endif
            o.lampBounce = VillageBounce(o.positionWS) * leaf;
            o.fog = ComputeFogFactor(o.positionCS.z);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Faceted canopy"
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SurfaceVertex
            #pragma fragment ShadeCrown
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #pragma multi_compile_fog

            half4 ShadeCrown(Surface i) : SV_Target
            {
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    Light sun = GetMainLight(ComputeScreenPos(TransformWorldToHClip(i.positionWS)));
                #else
                    Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                #endif
                half3 n = normalize(i.normalWS);
                half diffuse = saturate(0.23h + 0.77h * dot(n, sun.direction));
                half3 ambient = SampleSH(n);
                half3 lighting = ambient + sun.color * diffuse * lerp(0.12h, 1.h, sun.shadowAttenuation);
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    #if defined(_LIGHT_LAYERS)
                        uint renderingLayers = GetMeshRenderingLayer();
                    #endif
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light lamp = GetAdditionalLight(lightIndex, i.positionWS);
                        #if defined(_LIGHT_LAYERS)
                            if (!IsMatchingLightLayer(lamp.layerMask, renderingLayers)) continue;
                        #endif
                        half facing = saturate(dot(n, lamp.direction));
                        // Backlit leaves scatter a little lamp light. Solid boughs keep their shaded side.
                        half response = lerp(0.028h * i.pigmentUVAndWeight.w, 0.34h, facing);
                        lighting += lamp.color * (lamp.distanceAttenuation * response);
                    LIGHT_LOOP_END
                #endif
                half3 mark = SAMPLE_TEXTURE2D(_MaplePigment, sampler_MaplePigment, i.pigmentUVAndWeight.xy).rgb - 0.5h;
                half value = mark.r * 0.92h;
                half3 dye = 1.0h + i.pigmentUVAndWeight.z *
                    half3(value * 0.72h + mark.b * 0.16h,
                          value + mark.g * 0.81h,
                          value * 0.83h - mark.g * 0.58h);
                // The same pigment mask removes all light transmission from solid branches.
                half leaf = i.pigmentUVAndWeight.w;
                float3 offset = i.positionWS - float3(1, 17, 23);
                half glow = saturate(1.25 - dot(offset.xz, offset.xz) * .0046) *
                            saturate(1.03 - (i.positionWS.y - 12) * .072);
                half underside = .12h + .88h * saturate(dot(n, half3(-.42, -.7, -.42)));
                lighting += half3(1.19, .61, .16) * leaf * underside *
                    lerp(.16h, 1.18h, glow) * lerp(.58h, 1.h, _TownLightState.x);
                lighting += i.lampBounce * (.34 + .45 * underside) * _TownLightState.x;
                half3 eye = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half rim = 1 - saturate(dot(eye, n));
                half3 shine = half3(.062, .126, .217) * (rim * rim * rim) *
                    saturate(dot(n, half3(-.9, .45, .38))) * leaf;
                return half4(MixFog(i.pigment * dye * lighting + shine, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Opaque depth"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            float4 DepthVertex(Attributes input) : SV_POSITION { return TransformWorldToHClip(CrownPositionWS(input)); }
            half4 DepthFragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "Facet normals"
            Tags { "LightMode" = "DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex SurfaceVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 DepthNormalsFragment(Surface i) : SV_Target
            {
                half3 normalWS = normalize(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(normalWS);
                    return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0);
                #else
                    return half4(normalWS, 0);
                #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "Bough shadow"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection;
            float3 _LightPosition;
            float4 ShadowVertex(Attributes input) : SV_POSITION
            {
                float3 pos = CrownPositionWS(input);
                float3 n = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 direction = normalize(_LightPosition - pos);
                #else
                    float3 direction = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(pos, n, direction)));
            }
            half4 ShadowFragment() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
