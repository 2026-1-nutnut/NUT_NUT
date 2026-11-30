Shader "NutNut/Sky/Starry Night"
{
    Properties
    {
        [NoScaleOffset] _Panorama ("Painted upper hemisphere", 2D) = "black" {}
        [NoScaleOffset] _FlowLight ("Current direction (RG), stellar halo (B), core (A)", 2D) = "gray" {}
        [NoScaleOffset] _Filaments ("Golden crests, turquoise dust, diffuse filaments", 2D) = "black" {}
        _Heading ("Heading (degrees)", Range(-180, 180)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_Panorama);
            SAMPLER(sampler_Panorama);
            TEXTURE2D(_FlowLight);
            SAMPLER(sampler_FlowLight);
            TEXTURE2D(_Filaments);
            SAMPLER(sampler_Filaments);
            CBUFFER_START(UnityPerMaterial)
                float _Heading;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 ray : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.ray = input.positionOS.xyz;
                return output;
            }

            float3 NoiseKey(float3 p)
            {
                p = frac(p * float3(.1031, .1030, .0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yzz) * p.zyx);
            }

            // Slowly moving foreground strands trace a different radius than the distant stars.
            float Veil(float3 ray, float time)
            {
                float bend = sin(2.9 * ray.x + 4.7 * ray.z + time * .036)
                           + .40 * sin(7.3 * ray.z - 4.1 * ray.x - time * .027);
                float height = ray.y - (.155 + .072 * bend);
                float fringe = sin(63.0 * height + 3.2 * sin(5.7 * ray.z + time * .053));
                return exp2(-120.0 * height * height) * (.45 + .20 * fringe + .12 * cos(126.0 * height + bend));
            }

            float PinStars(float2 skyUV, float time)
            {
                float2 grid = skyUV * float2(216, 54);
                float2 cell = floor(grid);
                float3 seed = NoiseKey(float3(frac(cell.x / 216.0) * 216.0, cell.y, 11.7));
                float2 starOffset = frac(grid) - lerp(.18, .82, seed.xy);
                float footprint = min(.14, max(.018, max(fwidth(grid.x), fwidth(grid.y)) * .55));
                float radius = .023 + .034 * seed.x;
                float glow = 1.0 - smoothstep(max(0.0, radius - footprint), radius + footprint, length(starOffset));
                return glow * smoothstep(.951, .995, seed.z) * (.74 + .26 * sin(time * (.65 + seed.x) + seed.y * 51.0));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.ray);
                float longitude = atan2(d.x, d.z + 1e-7);
                float elevation = asin(clamp(d.y, -1.0, 1.0));
                float2 uv = float2(0.5 + longitude / TWO_PI + _Heading / 360.0, (elevation + 0.13) / 1.70);

                // Shortest longitude differences keep mip selection continuous on the back seam.
                float2 dx = ddx(uv), dy = ddy(uv);
                dx.x -= round(dx.x);
                dy.x -= round(dy.x);
                float time = _Time.y;
                half4 field = SAMPLE_TEXTURE2D_GRAD(_FlowLight, sampler_FlowLight, uv, dx, dy);
                // One signed displacement describes the same angular speed on both texture axes.
                float2 uvTravel = float2(.024, .096);
                float2 travel = (field.rg * 2.0 - 1.0) * uvTravel;
                float phaseA = frac(time * .22);
                float phaseB = frac(phaseA + .5);
                // Midpoint tracing follows the curve around an eddy's eye. Each phase resets
                // while its partner is at full weight, so the streams never reverse or jump.
                float2 midA = uv - (.5 * (phaseA - .5)) * travel;
                float2 midB = uv - (.5 * (phaseB - .5)) * travel;
                float2 velA = SAMPLE_TEXTURE2D_GRAD(_FlowLight, sampler_FlowLight, midA, dx, dy).rg * 2.0 - 1.0;
                float2 velB = SAMPLE_TEXTURE2D_GRAD(_FlowLight, sampler_FlowLight, midB, dx, dy).rg * 2.0 - 1.0;
                float2 flowA = uv - velA * uvTravel * (phaseA - .5);
                float2 flowB = uv - velB * uvTravel * (phaseB - .5);
                half blend = smoothstep(0.0, 1.0, abs(2.0 * phaseA - 1.0));
                half3 a = SAMPLE_TEXTURE2D_GRAD(_Panorama, sampler_Panorama, flowA, dx, dy).rgb;
                half3 b = SAMPLE_TEXTURE2D_GRAD(_Panorama, sampler_Panorama, flowB, dx, dy).rgb;
                half3 paint = lerp(a, b, blend);
                half cobalt = smoothstep(.01h, .13h, paint.b - paint.r);
                paint *= lerp(half3(1, 1, 1), half3(.48h, .69h, 1.04h), cobalt);
                half3 sparksA = SAMPLE_TEXTURE2D_GRAD(_Filaments, sampler_Filaments, flowA, dx, dy).rgb;
                half3 sparksB = SAMPLE_TEXTURE2D_GRAD(_Filaments, sampler_Filaments, flowB, dx, dy).rgb;
                half3 sparks = lerp(sparksA, sparksB, blend);
                // A bright front travels along the ribbons, leaving cooler dust in its wake.
                float pathPhase = 5.0 * longitude + 3.0 * elevation + sin(2.0 * longitude - 5.0 * elevation);
                half crest = smoothstep(-.35h, .92h, sin(pathPhase - time * .84));
                paint += sparks.r * (.20h + 1.10h * crest) * half3(3.2h, 1.62h, .075h)
                       + sparks.g * (1.0h - .34h * crest) * half3(.045h, .9h, 1.55h)
                       + sparks.b * half3(.012h, .13h, .24h);
                // The stable atmospheric halo and incandescent centre stay attached to the star.
                half halo = field.b;
                half core = field.a;
                half shimmer = 1.0h + .055h * sin(time * 1.08 + 10.0 * d.x + 8.7 * d.z);
                paint += halo * half3(.34h, .183h, .047h) + halo * halo * half3(.36h, .224h, .074h);
                paint += core * shimmer * half3(2.35h, 1.44h, .48h) + core * core * half3(.48h, .49h, .34h);

                // The veil has finite apparent distance; bounded head translation gives it
                // parallax without letting large world coordinates stretch or swim the stars.
                float3 eye = _WorldSpaceCameraPos;
                float3 veilRay = normalize(d + .21 * eye / (48.0 + length(eye)));
                half veil = Veil(veilRay, time);
                paint = paint * (1.0h - .12h * veil) + half3(.016h, .070h, .125h) * veil;
                paint += PinStars(uv, time) * half3(.41h, .54h, .78h) * smoothstep(.01, .15, elevation);
                half3 ink = SRGBToLinear(half3(0.059h, 0.092h, 0.17h));
                #if defined(UNITY_COLORSPACE_GAMMA)
                    ink = half3(0.059h, 0.092h, 0.17h);
                #endif
                paint = lerp(ink, paint, smoothstep(-0.10, 0.08, elevation));
                paint = lerp(paint, ink, smoothstep(1.27, 1.56, elevation));
                return half4(paint, 1.0h);
            }
            ENDHLSL
        }
    }
}
