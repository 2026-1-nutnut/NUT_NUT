Shader "NutNut/Settlement/River Light"
{
    Properties
    {
        [NoScaleOffset] _RiverProfile("Depth, current, ripple noise, bridge shade", 2D) = "gray" {}
        [NoScaleOffset] _PaintedSky("Framed night panorama", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "River"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WaterVertex
            #pragma fragment WaterFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/GlobalSamplers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "../Meadow/MeadowWind.hlsl"
            #include "VillageLight.hlsl"
            TEXTURE2D(_TownRiverDXR);

            TEXTURE2D(_RiverProfile);
            TEXTURE2D(_PaintedSky);
            SAMPLER(sampler_PaintedSky);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 windAndDistance : TEXCOORD1;
            };

            Varyings WaterVertex(float3 position : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(position);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.windAndDistance.x = MeadowGust(o.positionWS.xz, _Time.y + .28);
                float3 eye = GetCameraPositionWS() - o.positionWS;
                float range = max(.1, _TownLightState.z);
                o.windAndDistance.z = smoothstep(17, 57, length(eye));
                o.windAndDistance.y = smoothstep(.56 * range * range, .91 * range * range, dot(eye, eye));
                return o;
            }

            // The ripple channel wraps independently of the bank coordinates.
            half Ripple(float2 p)
            {
                float2 f = frac(p);
                float2 uv = (floor(p) + .5 + f * f * (3 - 2 * f)) / float2(1024, 512);
                return SAMPLE_TEXTURE2D_LOD(_RiverProfile, sampler_LinearRepeat, uv, 0).b;
            }

            // Trace into URP's existing opaque colour and depth. The eye ray reflected
            // about the local water normal is linear in homogeneous screen space.
            float SceneZ(float2 uv)
            {
                float d = SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r;
                return LinearEyeDepth(d, _ZBufferParams);
            }

            half3 Opaque(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_LinearClamp, uv, 0).rgb;
            }

            half4 BankReflection(float3 world, float3 ray)
            {
                float4 start = ComputeScreenPos(TransformWorldToHClip(world));
                float4 dir = ComputeScreenPos(TransformWorldToHClip(world + ray)) - start;
                float lo = .05, hi = .24;
                // Limit the search to the opposite bank and the nearest tree line.
                [loop] for (int j = 0; j < 12; ++j)
                {
                    float4 h = start + dir * hi;
                    float2 uv = h.xy / max(h.w, .01);
                    if (h.w < .05 || any(abs(uv - .5) > .499)) break;
                    if (h.w > SceneZ(uv))
                    {
                        [unroll] for (int k = 0; k < 3; ++k)
                        {
                            float t = .5 * (lo + hi);
                            float4 test = start + dir * t;
                            float z = SceneZ(test.xy / test.w);
                            if (test.w > z) hi = t;
                            else lo = t;
                        }
                        h = start + dir * hi;
                        uv = h.xy / h.w;
                        float miss = h.w - SceneZ(uv);
                        float2 margin = min(uv, 1 - uv);
                        half hit = (1 - smoothstep(.25, .68 + hi * .104, miss))
                            * smoothstep(0, .085, min(margin.x, margin.y))
                            * (1 - smoothstep(13, 22, hi));
                        return half4(min(Opaque(uv), 3), hit);
                    }
                    lo = hi;
                    hi = hi * 1.36 + .13;
                }
                return 0;
            }

            half3 PaintedReflection(float3 r)
            {
                float azimuth = atan2(r.x, r.z + 1e-7);
                float elevation = asin(clamp(r.y, 0, 1));
                float2 uv = float2(.5 + (azimuth + .18 * sin(azimuth)) / TWO_PI,
                    (elevation + .21 * sin(2 * elevation) + .13) / 1.7);
                return SAMPLE_TEXTURE2D_LOD(_PaintedSky, sampler_PaintedSky, uv, 2).rgb;
            }

            half4 WaterFragment(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                half4 profile = SAMPLE_TEXTURE2D_LOD(_RiverProfile, sampler_LinearClamp,
                    (p + float2(64, 36.5)) / float2(128, 64), 0);
                float3 v = normalize(i.positionWS - GetCameraPositionWS());
                float3 s = _MainLightPosition.xyz;
                half night = _TownLightState.x;
                half depth = profile.r;
                half farWater = i.windAndDistance.z;
                // Small cross-waves ride slower eddies. Only the slopes move, not
                // the waterline, so the bobber and fish shadows remain attached.
                float time = _Time.y;
                float2 flow = normalize(float2(1, 2 * profile.g - 1));
                float2 stream = p + flow * (.27 * sin(time * .53 + p.x * .8))
                    + float2(.0, .16 * sin(dot(p, float2(.93,.52)) - time * .48));
                float2 drift = float2(stream.x + stream.y * .32, stream.y - stream.x * .32);
                half swell = Ripple(float2(p.x * .81 + p.y * .43, p.y * 1.96 - p.x * .44) - time * float2(.28, -.32)) - .5;
                half a = Ripple(drift * float2(1.45, 3.6) - time * float2(.54, .24)) - .5;
                half b = Ripple(p * float2(3.4, 8.8) + a * .63 - time * float2(.98, -.78)) - .5;
                half c = Ripple(float2(p.x - p.y, p.y + p.x * .35) * float2(4.1, 14.6)
                    + b * .47 - time * float2(1.16, .91)) - .5;
                half d = Ripple(drift * float2(8, 21) - time * float2(2.2, -.86)) - .5;
                half fine = 1 - smoothstep(4, 17, length(i.positionWS - GetCameraPositionWS()));
                float2 tilt = float2(.052 * a + .033 * b + .018 * c, .059 * b + .042 * c - .021 * a);
                tilt += fine * d * float2(.024, .042) + swell * float2(-.037, .082);
                tilt *= (.94 + .54 * i.windAndDistance.x) * (.55 + .45 * smoothstep(.01, .32, depth));
                float3 n = normalize(float3(tilt.x, 1, tilt.y));
                float3 r = reflect(v, n);
                half incidence = saturate(-dot(v, n));
                half fresnel = .026 + .974 * pow(1 - incidence, 5);
                half sun = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.positionWS + float3(0, .08, 0)));
                sun = lerp(sun, .82, i.windAndDistance.y);
                half light = (.52 + .48 * sun) * (1 - .55 * profile.a);
                float2 delta = p - _TownFishingFloat.xy;
                half quiet = _TownFishingFloat.z * (1 - smoothstep(.18, 1.44, dot(delta, delta)));

                // Shorter paths through shallow water transmit the gravel colour.
                half path = min(3, depth / max(.16, incidence));
                half transmission = exp2(-2.35 * path);
                half3 shallow = lerp(half3(.060, .212, .164), half3(.017, .088, .086), night);
                half3 deep = lerp(half3(.018, .091, .099), half3(.007, .032, .046), night);
                half3 scatter = lerp(deep, shallow, exp2(-2.4 * depth)) * light;
                scatter *= 1 + .19 * swell + .11 * b;
                // Broken skylight on the upstream slopes, without a repeating crest mask.
                half crest = saturate((tilt.y * .84 - tilt.x) * 5.0);
                scatter += crest * crest * lerp(half3(.072,.114,.11), half3(.028,.068,.083), night)
                    * (.32 + .68 * sun) * (1 - quiet);
                scatter += VillageBounce(i.positionWS) * .017;
                half3 horizon = lerp(half3(.373, .252, .218), half3(.060, .132, .212), night);
                half3 zenith = lerp(half3(.18, .23, .33), half3(.014, .038, .082), night);
                half3 sky = lerp(horizon, zenith, smoothstep(.06, .72, r.y));
                [branch] if (_TownLightState.y > .5)
                    sky = sky * .46 + PaintedReflection(r) * 1.25;

                half4 bank = 0;
                half alpha = 1 - transmission;
                half3 body = scatter;
                [branch] if (_CameraOpaqueTexture_TexelSize.z > 8 && _CameraDepthTexture_TexelSize.z > 8)
                {
                    float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                    float2 bend = TransformWorldToViewDir(float3(tilt.x, 0, tilt.y), false).xy;
                    bend *= float2(_ScaledScreenParams.y / _ScaledScreenParams.x, _ProjectionParams.x)
                        * min(depth, .5) * .42;
                    float2 refracted = saturate(uv + bend);
                    if (SceneZ(refracted) < (-TransformWorldToView(i.positionWS).z) + .02) refracted = uv;
                    half3 bed = Opaque(refracted) * lerp(1, half3(.47, .76, .49), saturate(7 * path));
                    body = lerp(scatter, bed, transmission * (1 - .28 * smoothstep(.005, .075, path)));
                    alpha = 1;
                    [branch] if (r.y > .01 && incidence < .82 && farWater < .9 && _TownMovement.w > .5)
                    {
                        [branch] if (_TownMovement.w > 1.5)
                        {
                            // Distort the planar trace with the same wave slope as refraction.
                            bank = SAMPLE_TEXTURE2D_LOD(_TownRiverDXR, sampler_LinearClamp,
                                saturate(uv - bend * 1.3), 0);
                            bank.rgb /= max(.04, bank.a);
                        }
                        else bank = BankReflection(i.positionWS, r);
                    }
                    bank.a *= (1 - smoothstep(.58, .82, incidence)) * smoothstep(.01, .09, r.y) * (1 - smoothstep(.48, .9, farWater));
                }

                half3 reflection = lerp(sky, bank.rgb, bank.a * .91);
                // Warm or cool light from the sky concentrates near the horizon.
                half forwardLight = saturate(dot(normalize(s.xz), normalize(r.xz + 1e-5)));
                reflection += lerp(half3(.58, .32, .155), half3(.119,.218,.34), night)
                    * pow(forwardLight, 9) * (1 - .65 * bank.a) * (1 - saturate(r.y));
                half reflectance = saturate(fresnel + .176 * (1 - incidence));
                half3 key = lerp(half3(1, .68, .36), half3(.53, .73, 1), night);
                float alignment = saturate(dot(r, s));
                half3 glint = key * sun * (1 - profile.a) * (.21 * pow(alignment, 73) + 2.05 * pow(alignment, 1050));
                [branch] if (night > .5)
                {
                    float3 shop = float3(14.96, 1.65, -2.58) - i.positionWS;
                    float facing = saturate(dot(r, normalize(shop)));
                    float lantern = saturate(dot(r, normalize(float3(5.9, 2.04, -3.25) - i.positionWS)));
                    glint += half3(1, .43, .15) * (pow(facing, 96) * .068 + pow(facing, 1040) * .72)
                        * saturate(1 - length(shop) / 19);
                    glint += half3(.59, .219, .057) * pow(lantern, 210) * light;
                }
                half3 colour = lerp(body, reflection, reflectance * (1 - quiet) * (1 - .48 * profile.a));
                colour += glint * (1 - quiet);
                colour = lerp(colour, horizon * .46, .82 * farWater);
                return half4(colour, saturate(alpha + reflectance));
            }
            ENDHLSL
        }
    }
}
