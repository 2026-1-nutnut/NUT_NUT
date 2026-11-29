Shader "NutNut/Settlement/Oak Garden Petals"
{
    Properties
    {
        [MainTexture] _BaseMap("Flower and leaf atlas", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [HideInInspector] _Cull("Culling", Float) = 0
        [HideInInspector] _Cutoff("Cutout", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "GardenForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; float2 uv:TEXCOORD2; half fog:TEXCOORD3; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p=GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS=p.positionCS; o.positionWS=p.positionWS;
                o.normalWS=TransformObjectToWorldNormal(v.normalOS);
                o.uv=v.uv; o.fog=ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half3 GardenLight(Light light,half3 normal,half thin)
            {
                half cosine=dot(normal,light.direction);
                half back=saturate(-cosine);
                half diffuse=saturate((cosine+0.31h)/1.31h);
                // Pigment scatters backlighting at petal-scale. Clay and seed cases receive ordinary diffuse.
                half transmit=thin*(0.18h+0.35h*back);
                half shade=lerp(light.shadowAttenuation,1.0h,0.18h*thin);
                return light.color*light.distanceAttenuation*shade*(diffuse+transmit*half3(1.0h,.93h,.85h));
            }
            half4 Frag(Varyings i):SV_Target
            {
                half3 n=normalize(i.normalWS);
                half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
                float2 tile=floor(saturate(i.uv)*3.9999);
                half tileIndex=tile.x+4*tile.y;
                half thin=tileIndex<6?1:tileIndex<12?.78h:0;
                half3 upGI=SampleSH(half3(0,1,0));
                half3 illum=lerp(SampleSH(n),upGI,.38h*thin);
                Light key=GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                illum+=GardenLight(key,n,thin);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData=(InputData)0;
                inputData.positionWS=i.positionWS;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light fill=GetAdditionalLight(lightIndex,i.positionWS);
                    illum+=GardenLight(fill,n,thin);
                LIGHT_LOOP_END
                #endif
                return half4(MixFog(base*illum,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
