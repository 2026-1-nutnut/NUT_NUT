Shader "NutNut/Settlement/Hand Painted Details"
{
    Properties
    {
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DetailVertex
            #pragma fragment DetailFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "VillageLight.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 pigment : TEXCOORD2;
                half3 ambient : TEXCOORD3;
            };

            Varyings DetailVertex(float3 p : POSITION, half3 n : NORMAL, half4 paint : COLOR)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.pigment = paint;
                o.normalWS = TransformObjectToWorldNormal(n);
                o.ambient = SampleSH(o.normalWS) + half3(.14, .094, .059);
                if (_TownLightState.w > .5)
                    o.ambient += .56 * VillageBounce(o.positionWS);
                return o;
            }

            half4 DetailFragment(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 n = normalize(i.normalWS) * IS_FRONT_VFACE(face, 1, -1);
                Light key = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 sun = key.color * key.shadowAttenuation * saturate(.12 + .88 * dot(n, key.direction));
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half gleam = pow(saturate(dot(n, normalize(key.direction + v))), 24);
                half3 accent = i.pigment.a * half3(.96, .63, .24) * (.43 + gleam);
                return half4(i.pigment.rgb * (i.ambient + sun + accent), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
