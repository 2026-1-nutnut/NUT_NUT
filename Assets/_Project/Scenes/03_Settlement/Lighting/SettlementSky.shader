Shader "NutNut/Settlement/Autumn Sky"
{
    Properties
    {
        _Zenith ("Upper sky", Color) = (0.28, 0.50, 0.76, 1)
        _Horizon ("Distant air", Color) = (0.85, 0.77, 0.65, 1)
        _DawnAir ("Sunward horizon", Color) = (1.0, 0.72, 0.50, 1)
        _Valley ("Below horizon", Color) = (0.58, 0.54, 0.48, 1)
        [HDR] _Sunlight ("Light near the sun", Color) = (1.4, 1.05, 0.64, 1)
        _SunDirection ("Toward sun", Vector) = (0, 0.6, -0.8, 0)
        [Toggle(_NIGHT_STARS)] _NightStars ("Night sky", Float) = 0
        [NoScaleOffset] _StarField ("Starlight (square-root luminance)", 2D) = "black" {}
        [NoScaleOffset] _MilkyWay ("Milky Way (dust and aurora)", 2D) = "black" {}
        _MilkyWayIntensity ("Milky Way brightness", Range(0, 4)) = 1
        [NoScaleOffset] _MoonSurface ("Lunar surface", 2D) = "gray" {}
        _StarRadiance ("Starlight", Range(0, 4)) = 1.8
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex SkyVertex
            #pragma fragment SkyColor
            #pragma shader_feature_local_fragment _NIGHT_STARS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_StarField);
            SAMPLER(sampler_StarField);
            TEXTURE2D(_MilkyWay);
            SAMPLER(sampler_MilkyWay);
            TEXTURE2D(_MoonSurface);
            SAMPLER(sampler_MoonSurface);
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon, _DawnAir, _Valley, _Sunlight;
                float4 _SunDirection;
                half _StarRadiance, _MilkyWayIntensity;
            CBUFFER_END
            struct Input { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Sky { float4 positionCS : SV_POSITION; float3 ray : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Sky SkyVertex(Input v)
            {
                Sky o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.ray = v.positionOS.xyz;
                return o;
            }
            #if defined(_NIGHT_STARS)
            half3 EveningStarlight(float3 d)
            {
                // Equal-area hemisphere. A continuous footprint allows mip filtering through
                // the zenith and across all six faces of the skybox.
                float2 uv = 0.5 + 0.485 * d.xz * rsqrt(1.0 + max(0.0, d.y));
                half2 band = SAMPLE_TEXTURE2D(_MilkyWay, sampler_MilkyWay, uv).rg;
                half3 haze = band.r * half3(0.032, 0.055, 0.110)
                           + band.g * half3(0.013, 0.080, 0.062);
                // One intensity channel holds both the core and its halo.
                half strength = SAMPLE_TEXTURE2D(_StarField, sampler_StarField, uv).r;
                float phase = dot(d, float3(47.1, 83.7, 65.3));
                half warmth = abs(frac(phase * 0.19) * 2.0h - 1.0h);
                half3 stars = strength * strength * 1.5h *
                    lerp(half3(0.82h, 0.99h, 1.24h), half3(1.23h, 0.97h, 0.78h), warmth);
                half twinkle = 1.0h + 0.08h * sin(_Time.y * 1.37 + phase);
                half extinction = smoothstep(-0.008, 0.075, d.y) * lerp(0.34, 1.0, smoothstep(0.025, 0.29, d.y));
                return extinction * (haze * _MilkyWayIntensity + stars * (_StarRadiance * twinkle));
            }
            #endif
            half4 SkyColor(Sky i) : SV_Target
            {
                float3 d = normalize(i.ray);
                float3 toSun = normalize(_SunDirection.xyz);
                float sun = saturate(dot(d, toSun));
                half3 air = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(d.y), 0.55));
                air = lerp(air, _Valley.rgb, smoothstep(0, 0.45, -d.y));
                half halo = 0.12h * pow(sun, 12) + 0.13h * pow(sun, 210);
                half disc = smoothstep(0.99988, 0.99995, sun);
                #if defined(_NIGHT_STARS)
                    air += EveningStarlight(d);
                    float3 right = normalize(cross(float3(0, 1, 0), toSun) + float3(0.00001, 0, 0));
                    float3 up = cross(toSun, right);
                    // Two degrees of angular radius makes the maria legible from the plaza.
                    float2 face = float2(dot(d, right), dot(d, up)) / 0.03490;
                    float radius = length(face);
                    float edge = max(fwidth(radius), 0.001);
                    float cover = (1.0 - smoothstep(1.0 - edge, 1.0 + edge, radius)) * step(0.0, dot(d, toSun));
                    float2 uv = face * 0.5 + 0.5;
                    float2 footprintX = ddx(uv), footprintY = ddy(uv);
                    air += _Sunlight.rgb * (0.025h * pow(sun, 16) + 0.045h * pow(sun, 190));
                    if (cover > 0)
                    {
                        half surface = SAMPLE_TEXTURE2D_GRAD(_MoonSurface, sampler_MoonSurface,
                            saturate(uv), footprintX, footprintY).r;
                        air = lerp(air, surface * half3(1.18h, 1.21h, 1.27h), cover);
                    }
                    return half4(air, 1);
                #else
                    // Near the rising sun, a longer path through the atmosphere warms the
                    // horizon. The other side of the sky still supplies a cool silhouette.
                    float alongHorizon = dot(d.xz, normalize(toSun.xz + float2(1e-5, 0)));
                    half east = smoothstep(-0.22, 0.98, alongHorizon);
                    half lowSky = exp2(-5.0 * max(0.0, d.y)) * smoothstep(-0.20, 0.02, d.y);
                    air = lerp(air, _DawnAir.rgb, lowSky * lerp(0.12h, 0.90h, east));
                    halo = 0.085h * pow(sun, 15.0) + 0.19h * pow(sun, 240.0);
                    float edge = max(0.000018, fwidth(sun));
                    disc = smoothstep(0.99986 - edge, 0.99986 + edge, sun);
                #endif
                return half4(air + _Sunlight.rgb * (halo + disc), 1);
            }
            ENDHLSL
        }
    }
}
