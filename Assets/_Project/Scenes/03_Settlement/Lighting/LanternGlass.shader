Shader "NutNut/Settlement/Blown Lantern Glass"
{
    Properties
    {
        _BaseMap ("Glass density", 2D) = "white" {}
        [HDR] _Mantle ("Wick light", Color) = (2, 0.83, 0.22, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _Mantle;
            CBUFFER_END
            struct Attributes { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; half3 normal : TEXCOORD2; half fog : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            Output Vert(Attributes v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world=TransformObjectToWorld(v.vertex.xyz);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.uv=v.uv;
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                half3 n=normalize(i.normal), view=GetWorldSpaceNormalizeViewDir(i.world);
                half3 dye=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half center=saturate(dot(n,view));
                half wick=smoothstep(0.03h,0.46h,i.uv.y)*(1.0h-smoothstep(0.62h,0.98h,i.uv.y));
                half3 halfVector=SafeNormalize(view+_MainLightPosition.xyz);
                half glint=pow(saturate(dot(n,halfVector)),48);
                half3 color=dye*(_Mantle.rgb*(0.24h+wick*(0.44h+center*0.43h))+SampleSH(n)*0.45h);
                color+=_MainLightColor.rgb*glint*0.63h;
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
