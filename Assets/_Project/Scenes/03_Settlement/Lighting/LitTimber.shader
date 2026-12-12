Shader "NutNut/Settlement/Lit Timber"
{
    Properties
    {
        [MainTexture] _BaseMap("Wood and plaster", 2D) = "white" {}
        [MainColor] _BaseColor("Pigment", Color) = (1,1,1,1)
        [Enum(Cottage,0,Bark,1,Bridge,2,Stairs,3,Door,4)] _SurfaceKind("Detail", Float) = 0
        [HideInInspector] _Cutoff("Cutoff", Float) = .5
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Painted timber"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex WoodVertex
            #pragma fragment WoodFragment
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "VillageLight.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _SurfaceKind;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half3 fill : TEXCOORD3;
                half2 wear : TEXCOORD4;
            };

            Varyings WoodVertex(float3 position : POSITION, half3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(position);
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.uv = TRANSFORM_TEX(uv, _BaseMap);
                half3 n = TransformObjectToWorldNormal(normal);
                o.normalWS = n;
                half3 bounced = VillageBounce(p);
                half ambient = 1;
                half wear = 0;
                half wet = 0;
                half wrap = saturate(.54h + .36h * n.y - .23h * n.z);
                if (_SurfaceKind == 1)
                {
                    // Deep roots and inward-facing forks stay in the cool half-tones.
                    float3 radial = float3(p.x, 0, p.z - 30);
                    half inward = saturate(-dot(n, normalize(radial + .001)));
                    ambient = lerp(.50, 1, smoothstep(.1, 2.4, p.y)) * (1 - .43 * inward);
                    // Lower boughs are dark on the inside. Catch the orange
                    // reflected light on the upper facets nearest the crown.
                    half top = saturate(.28h + n.y * .86h - n.z * .18h);
                    wrap *= lerp(.45h, 1.02h, top);
                    wrap *= lerp(.56h, 1.h, smoothstep(9, 14, p.y));
                }
                if (_SurfaceKind == 2)
                {
                    // The low morning sun leaves the deck in the slope's shadow.
                    // Diffuse skylight and a cool return from the water reveal the arch.
                    wet = 1 - smoothstep(.14, .55, p.y);
                    ambient *= 1 - wet * .33;
                    wrap *= 1.45;
                    half3 skyFill = half3(.19, .192, .24) * (.54 + .46 * saturate(n.y));
                    half3 reflection = half3(.032, .092, .119) * saturate(.75 - n.y);
                    bounced += lerp(skyFill + reflection, half3(.026, .074, .13) * saturate(n.y), _TownLightState.x);
                }
                if (_SurfaceKind == 3)
                {
                    wrap *= 1.35;
                    half low = 1 - smoothstep(2.18, 2.42, p.y);
                    half junction = 1 - smoothstep(.12, .3, abs(p.y - 4.19));
                    wear = max(low, junction) * smoothstep(.7, .98, n.y);
                }
                if (_SurfaceKind == 4)
                {
                    // A pool of light over the usable door, below the two upper houses.
                    float2 d = (p.xy - float2(3.66, 5.32)) * float2(1.5, 2.1);
                    bounced += _TownLightState.x * half3(1.8, .74, .18) * saturate(1 - dot(d, d));
                }
                o.fill = SampleSH(n) * ambient + bounced * wrap;
                o.wear = half2(wear, wet);
                return o;
            }

            half4 WoodFragment(Varyings i) : SV_Target
            {
                half3 pigment = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 n = normalize(i.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half key = saturate(dot(n, sun.direction)) * sun.shadowAttenuation;
                half3 light = i.fill + sun.color * key * VillageDistantShade(i.positionWS) * .86;
                half3 colour = pigment * light;
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half fresnel = 1 - saturate(dot(n, v));
                colour += i.wear.y * fresnel * fresnel * half3(.034, .083, .115);
                colour += i.wear.x * half3(.16, .069, .012) * (.35 + fresnel);
                return half4(colour, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
