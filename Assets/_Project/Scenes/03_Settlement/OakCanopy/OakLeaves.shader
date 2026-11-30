Shader "NutNut/Settlement/Oak leaf clusters"
{
    Properties
    {
        [MainTexture] _BaseMap ("Oak shoots and leafy boughs", 2D) = "white" {}
        _Cutoff ("Leaf edge", Range(0,1)) = 0.39
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half _Cutoff;
        CBUFFER_END
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            half4 tintAndFlex : COLOR;
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half4 tintAndFog : TEXCOORD3;
        };
        Varyings LeafVertex(Attributes v)
        {
            Varyings o;
            float3 world = TransformObjectToWorld(v.positionOS.xyz);
            float wave = world.x * .30 + world.z * .23 + _Time.y * 1.45;
            float flutter = sin(wave) + .24 * sin(wave * 2.9 + v.positionOS.y);
            world.xz += float2(.066, .038) * flutter * v.tintAndFlex.a;
            o.positionWS = world;
            o.positionCS = TransformWorldToHClip(world);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.uv = v.uv;
            o.tintAndFog = half4(v.tintAndFlex.rgb, ComputeFogFactor(o.positionCS.z));
            return o;
        }
        half4 ReadLeaf(float2 uv)
        {
            half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
            clip(texel.a - _Cutoff);
            return texel;
        }
        ENDHLSL
        Pass
        {
            Name "Oak foliage"
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex LeafVertex
            #pragma fragment ShadeFoliage
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            half4 ShadeFoliage(Varyings i) : SV_Target
            {
                half3 leaf = ReadLeaf(i.uv).rgb * i.tintAndFog.rgb;
                half3 n = normalize(i.normalWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    Light sun = GetMainLight(ComputeScreenPos(TransformWorldToHClip(i.positionWS)));
                #else
                    Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                #endif
                half nDotL = dot(n, sun.direction);
                half lambert = saturate(.37h + .63h * nDotL);
                half backlight = .19h * saturate(-nDotL);
                half3 diffuse = SampleSH(n) + sun.color * (lambert + backlight * half3(1,.78h,.45h)) * lerp(.25h,1.h,sun.shadowAttenuation);
                return half4(MixFog(leaf * diffuse, i.tintAndFog.a), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Oak depth"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex LeafVertex
            #pragma fragment LeafDepth
            half4 LeafDepth(Varyings i) : SV_Target { ReadLeaf(i.uv); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "Oak depth normals"
            Tags { "LightMode" = "DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex LeafVertex
            #pragma fragment LeafNormals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 LeafNormals(Varyings i) : SV_Target
            {
                ReadLeaf(i.uv);
                float3 normalWS = normalize(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(normalWS);
                    return half4(PackFloat2To888(saturate(oct * .5 + .5)), 0);
                #else
                    return half4(normalWS, 0);
                #endif
            }
            ENDHLSL
        }
        // Only the closed bough proxy casts shadows; there is no leaf-texture lookup in this pass.
        Pass
        {
            Name "Oak shadow volume"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            float3 _LightDirection;
            float4 ShadowVertex(Attributes v) : SV_POSITION
            {
                float3 pos = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(pos, n, _LightDirection)));
            }
            half4 ShadowFragment() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
