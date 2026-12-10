Shader "NutNut/Settlement/Acorn reels"
{
    Properties
    {
        [MainTexture] _BaseMap ("Reel strips", 2D) = "white" {}
        _Travel ("Reel travel", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Travel;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o; o.positionCS=TransformObjectToHClip(v.positionOS.xyz); o.uv=v.uv; return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 uv=float2(i.uv.x,(1.5-i.uv.y*3.0-_Travel-0.5)/16.0);
                half3 ink=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                float rim=1.-pow(abs(i.uv.y*2.-1.),3.)*.53;
                return half4(ink*rim*1.45,1.);
            }
            ENDHLSL
        }
    }
}
