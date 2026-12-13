Shader "NutNut/Settlement/Distant Forest"
{
    Properties { [NoScaleOffset] _BaseMap("Autumn treeline", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-120" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Ridge
            #pragma fragment Haze
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VillageLight.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Output
            {
                float4 clip : SV_POSITION;
                float4 uv : TEXCOORD0;
                half4 tint : TEXCOORD1;
            };
            Output Ridge(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Output o;
                float3 p = TransformObjectToWorld(positionOS);
                p.y = p.y * .49 - 1.4;
                float d = saturate(dot(normalize(p - GetCameraPositionWS()), _MainLightPosition.xyz));
                o.clip = TransformWorldToHClip(p);
                // Two receding slopes from the same ring. The upper silhouette
                // breaks into the mist, the nearer one closes the river ends.
                float ridge = .52 + .18 * sin(p.z * .18 + p.x * .14) + .10 * sin(p.x * .46 - p.z * .33);
                float front = .32 + .13 * sin(p.x * .28 + p.z * .36) + .052 * sin(p.z * .76);
                o.uv = float4(uv.x, (p.y + 3) / 17.8, ridge, front);
                o.tint = half4(lerp(half3(.273, .125, .186), half3(.006, .024, .078), _TownLightState.x),
                    _TownLightState.w * (1 - smoothstep(.74, .98, d)));
                return o;
            }
            half4 Haze(Output i) : SV_Target
            {
                half4 trees = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(i.uv.x, min(.99, .84 + i.uv.y - i.uv.z)));
                half4 nearTrees = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap,
                    float2(i.uv.x * 1.75 + .42, clamp(.84 + (i.uv.y - i.uv.w) * 1.7, .01, .99)));
                half back = smoothstep(.08, .86, trees.a) * (1 - smoothstep(.03, .15, i.uv.y - i.uv.z));
                half front = smoothstep(.08, .86, nearTrees.a) * (1 - smoothstep(.02, .09, i.uv.y - i.uv.w));
                half mist = smoothstep(.18, .68, i.uv.y);
                half opacity = max(back * .50, front * .87) * (1 - .28 * mist);
                return half4(i.tint.rgb * (1.15 + trees.g * .22 - .29 * front), i.tint.a * opacity);
            }
            ENDHLSL
        }
    }
}
