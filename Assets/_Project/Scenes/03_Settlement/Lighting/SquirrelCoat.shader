Shader "NutNut/Settlement/Squirrel Coat"
{
    Properties
    {
        [MainTexture] _BaseMap("Fur and eyes", 2D) = "white" {}
        [MainColor] _BaseColor("Coat", Color) = (1,1,1,1)
        [Toggle(_NEIGHBOUR)] _Neighbour("Neighbour portrait", Float) = 0
        [HideInInspector] _Cutoff("Cutoff", Float) = .5
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Name "Fur"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex CoatVertex
            #pragma fragment CoatFragment
            #pragma target 3.5
            #pragma shader_feature_local_fragment _NEIGHBOUR
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "VillageLight.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
            };

            Varyings CoatVertex(float3 pos : POSITION, float2 uv : TEXCOORD0, float3 normal : NORMAL)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(pos);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = TRANSFORM_TEX(uv, _BaseMap);
                o.normalWS = TransformObjectToWorldNormal(normal);
                return o;
            }

            half4 CoatFragment(Varyings i) : SV_Target
            {
                half3 pigment = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 n = normalize(i.normalWS);
                Light key = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 toEye = GetCameraPositionWS() - i.positionWS;
                half rim = pow(1 - saturate(dot(n, normalize(toEye))), 2.3);
                rim *= _TownMovement.z * smoothstep(.35, 2.3, length(toEye));
                #if defined(_NEIGHBOUR)
                    // A restrained fill keeps the shopkeeper's eyes readable under
                    // a hat, even in the hard shadow cast by a nearby house.
                    half3 ambient = lerp(half3(.52,.43,.42), half3(.18,.155,.22), _TownLightState.x);
                    half3 window = lerp(half3(.45,.28,.14), half3(.54,.31,.17), _TownLightState.x);
                    half wrap = saturate(.28h + dot(n, half3(-.38,.44,-.64)));
                    half keyValue = saturate(dot(n, key.direction)) * key.shadowAttenuation;
                    half3 lit = ambient + window * wrap + min(key.color, half3(1.55,1.06,.62)) * keyValue * lerp(.83h, .55h, _TownLightState.x);
                    half3 rimTint = lerp(half3(.85, .47, .18), half3(.21, .34, .54), _TownLightState.x);
                    return half4(pigment * lit + rimTint * rim * .34h * saturate(n.y + .24h), 1);
                #else
                half3 sun = min(key.color, half3(1.72, 1.32, .96)) *
                    (key.shadowAttenuation * .8 + .2) * saturate(dot(key.direction, n));
                half fill = saturate(dot(n, normalize(half3(-.96, .5, -.47))));
                half back = saturate(dot(n, normalize(half3(.88, .45, .21))));
                half3 night = half3(.16, .182, .31) + half3(.76, .36, .14) * fill + half3(.12, .28, .49) * back;
                half3 day = half3(.35, .38, .46) + half3(.47, .278, .154) * fill + half3(.14, .21, .32) * back;
                half3 coat = pigment * (lerp(day, night, _TownLightState.x) + sun * .72);
                half3 gold = half3(1, .44, .087);
                half3 ice = lerp(half3(.99, .63, .29), half3(.28, .663, 1.04), _TownLightState.x);
                coat += rim * (gold * saturate(dot(n, half3(.59, .98, .2))) +
                               ice * saturate(dot(n, half3(-.75, .6, .47)))) * .78;
                return half4(coat, 1);
                #endif
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
}
