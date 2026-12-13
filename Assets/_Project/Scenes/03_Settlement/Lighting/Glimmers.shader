Shader "NutNut/Settlement/Lanterns and Fireflies"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+6" "RenderType"="Transparent" }
        Pass
        {
            Name "Lanterns and fireflies"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite Off ZTest LEqual Cull Off Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GlimmerVertex
            #pragma fragment GlimmerFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "../Meadow/MeadowWind.hlsl"
            #include "VillageLight.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half2 local : TEXCOORD0;
                half4 colour : TEXCOORD1;
            };

            Varyings GlimmerVertex(float3 anchor : POSITION, float4 shape : TEXCOORD0, half4 colour : COLOR)
            {
                float3 p = TransformObjectToWorld(anchor);
                float phase = dot(p, float3(3.5, .8, 1.7));
                float t = _Time.y;
                half strength = 1;
                float size = shape.z;
                if (shape.w > 2.5)
                {
                    // The current breaks against the shop piles. Low beads stay at
                    // the waterline. A crest throws a few droplets up, then back down.
                    float seed = frac(dot(p.xz, float2(53.7, 89.1)));
                    float gust = MeadowGust(p.xz, t - .13);
                    float u = frac(t * (.69 + .52 * seed) + phase * 3.2 + seed);
                    if (shape.w < 3.5)
                    {
                        u = saturate(u * 2.2);
                        p.y += u * (1 - u) * (.30 + .47 * seed);
                        p.xz += u * float2(-.12 + .04 * seed, .28 * seed - .14);
                        strength = gust * smoothstep(0, .10, u) * (1 - smoothstep(.69, 1, u));
                    }
                    else
                    {
                        strength = (.15 + .63 * gust) * (.53 + .47 * sin(u * TWO_PI));
                        p.x -= .055 * gust;
                    }
                    float2 offset = p.xz - _TownFishingFloat.xy;
                    strength *= (1 - _TownFishingFloat.z * (1 - smoothstep(.18, 1.44, dot(offset, offset))));
                    size *= .57;
                    strength *= lerp(1.64, .91, _TownLightState.x);
                }
                else if (shape.w > .5)
                {
                    if (shape.w > 1.5)
                    {
                        // Each bank spark has its own delay. They lift through the grass and
                        // dissolve before reaching the stairs. No particle systems per spark.
                        float path = saturate((_TownMovement.x - frac(phase) * 1.24) / 4.75);
                        strength = smoothstep(0, .18, path) * (1 - smoothstep(.62, 1, path));
                        p += float3(-2.7 * path, 3.3 * path + sin(PI * path), 21 * path);
                    }
                    float beat = sin(phase + t * 1.32);
                    float gust = MeadowGust(p.xz, t - .34);
                    p += float3(.18 * beat + .25 * gust, .13 * sin(phase + t * .87), .22 * cos(t + phase));
                    strength *= .87 + .36 * beat;
                    strength *= lerp(.31, 1, _TownLightState.x);
                }
                else
                {
                    strength = 1.25 * _TownLightState.x;
                    strength *= 1 + .068 * _TownMovement.y * sin(t * 2.85 + phase);
                }

                float3 view = TransformWorldToView(p);
                if (shape.w < .5 && strength > 0)
                {
                    // Test the source as well as the billboard pixels so light cannot
                    // peek out on the far side of a wall when the wick is hidden.
                    float4 clip = TransformWViewToHClip(view);
                    float4 screen = ComputeScreenPos(clip);
                    float2 uv = screen.xy / max(.001, screen.w);
                    float scene = LinearEyeDepth(LoadSceneDepth(uint2(saturate(uv) * (_ScaledScreenParams.xy - 1))), _ZBufferParams);
                    strength *= smoothstep(-.93, -.24, scene + view.z);
                    view -= normalize(view) * min(.46 * size, .76);
                }
                strength *= smoothstep(.8, 3.4, -view.z);
                view.xy += shape.xy * size * step(.001, strength);
                Varyings o;
                o.local = shape.xy;
                o.colour = half4(colour.rgb * strength, colour.a);
                o.positionCS = TransformWViewToHClip(view);
                return o;
            }

            half4 GlimmerFragment(Varyings i) : SV_Target
            {
                half d = length(i.local);
                half f = saturate(1 - d);
                half cube = f * f * f;
                // A ten-sided hull ends at d >= .827. Fade to black inside the edge.
                half glow = max(0, cube - .0055) * (.32 + cube * cube * .83);
                glow += i.colour.a * (1 - smoothstep(.072, .22, d)) * 2.75;
                return half4(i.colour.rgb * glow, 0);
            }
            ENDHLSL
        }
    }
}
