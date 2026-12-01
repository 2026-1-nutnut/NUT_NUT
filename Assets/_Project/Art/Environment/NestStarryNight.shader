Shader "NutNut/Sky/Starry Night"
{
    Properties
    {
        [NoScaleOffset] _Panorama ("Painted upper hemisphere", 2D) = "black" {}
        [NoScaleOffset] _FlowLight ("Current direction (RG), stellar halo (B), core (A)", 2D) = "gray" {}
        [NoScaleOffset] _Filaments ("Golden crests, turquoise dust, diffuse filaments", 2D) = "black" {}
        [NoScaleOffset] _Horizon ("Distant painted landscape", 2D) = "black" {}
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
            TEXTURE2D(_Horizon);
            SAMPLER(sampler_Horizon);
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

            // Centres of the blue whorls in the painted 4:1 panorama. Fade the
            // magnification of source UVs to zero before each neighbouring motif.
            float2 CompactWhorls(float2 uv)
            {
                float u = frac(uv.x);
                float3 whorl; // centre UV, outer radius in panorama widths
                if      (u < .052) whorl = float3(.017, .336, .032);
                else if (u < .145) whorl = float3(.095, .530, .043);
                else if (u < .230) whorl = float3(.188, .408, .041);
                else if (u < .370) whorl = float3(.278, .596, .047);
                else if (u < .512) whorl = float3(.470, .452, .042);
                else if (u < .680) whorl = float3(.538, .320, .026);
                else if (u < .865) whorl = float3(.804, .548, .060);
                else if (u < .984) whorl = float3(.916, .684, .050);
                else               whorl = float3(1.017, .336, .032);
                float2 offset = float2(u, uv.y) - whorl.xy;
                float radius = length(offset * float2(1, .25)) / whorl.z;
                return uv + offset * (.16 * (1.0 - smoothstep(.58, 1.0, radius)));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.ray);
                float longitude = atan2(d.x, d.z + 1e-7);
                float elevation = asin(clamp(d.y, -1.0, 1.0));
                // Bring the moon and double spiral into one upward glance. Both remappings
                // meet smoothly at the back seam and preserve the zenith and horizon.
                float heading = longitude + radians(_Heading);
                float azimuth = heading + .18 * sin(heading);
                float altitude = elevation + .21 * sin(2.0 * elevation);
                float2 uv = float2(0.5 + azimuth / TWO_PI, (altitude + 0.13) / 1.70);
                float2 domeUV = uv;
                uv = CompactWhorls(uv);

                // Shortest longitude differences keep mip selection continuous on the back seam.
                float2 dx = ddx(uv), dy = ddy(uv);
                dx.x -= round(dx.x);
                dy.x -= round(dy.x);
                float time = _Time.y;
                half4 field = SAMPLE_TEXTURE2D_GRAD(_FlowLight, sampler_FlowLight, uv, dx, dy);
                // One signed displacement describes the same angular speed on both texture axes.
                float2 uvTravel = float2(.024, .096);
                float2 travel = (field.rg * 2.0 - 1.0) * uvTravel;
                // Adjacent arcs turn over at different moments; the whole dome never pauses in unison.
                float phaseA = frac(time * .19 + .21 * sin(2.0 * heading + 3.0 * elevation));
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
                // The broader pigment bands drift more slowly than the flecks carried over them.
                half3 a = SAMPLE_TEXTURE2D_GRAD(_Panorama, sampler_Panorama, lerp(uv, flowA, .52), dx, dy).rgb;
                half3 b = SAMPLE_TEXTURE2D_GRAD(_Panorama, sampler_Panorama, lerp(uv, flowB, .52), dx, dy).rgb;
                half3 paint = lerp(a, b, blend);
                half cobalt = smoothstep(.01h, .13h, paint.b - paint.r);
                paint *= lerp(half3(1, 1, 1), half3(.48h, .69h, 1.04h), cobalt);
                half3 sparksA = SAMPLE_TEXTURE2D_GRAD(_Filaments, sampler_Filaments, flowA, dx, dy).rgb;
                half3 sparksB = SAMPLE_TEXTURE2D_GRAD(_Filaments, sampler_Filaments, flowB, dx, dy).rgb;
                // Hand off narrow strokes by energy, so their tips stay legible as phases overlap.
                half3 sparks = sqrt(lerp(sparksA * sparksA, sparksB * sparksB, blend));
                // A bright front travels along the ribbons, leaving cooler dust in its wake.
                float pathPhase = 5.0 * longitude + 3.0 * elevation + sin(2.0 * longitude - 5.0 * elevation);
                half crest = smoothstep(-.35h, .92h, sin(pathPhase - time * .84));
                // The wave catches a little pearl light on its raised blue strokes, then
                // falls back into ultramarine. Keep this out of the shadowed folds.
                half ridge = cobalt * smoothstep(.08h, .37h, Luminance(paint));
                // Deepen the midnight ground while retaining the light on the brush crests.
                paint *= lerp(.68h, 1.0h, smoothstep(.025h, .33h, Luminance(paint)));
                paint += ridge * crest * crest * half3(.056h, .075h, .06h);
                half3 gold = lerp(half3(1.12h, .50h, .10h), half3(3.1h, 1.95h, .65h), sparks.r * crest);
                half3 turquoise = lerp(half3(.035h, .47h, .62h), half3(.34h, 1.18h, 1.46h), sparks.g);
                // Only the heads of the brightest gold strokes catch this brief warm glint.
                float glintPhase = dot(d, float3(39.0, 61.0, -24.0)) + time * 1.3;
                half glint = smoothstep(.72h, .99h, sin(glintPhase)) * smoothstep(.38h, .87h, sparks.r);
                paint += sparks.r * (.41h + .99h * crest) * gold
                       + glint * half3(.85h, .65h, .33h)
                       + sparks.g * (1.0h - .24h * crest) * turquoise
                       + sparks.b * half3(.022h, .16h, .24h);
                // The stable atmospheric halo and incandescent centre stay attached to the star.
                half halo = pow(saturate(field.b), 1.18h);
                half core = field.a;
                half shimmer = 1.0h + .055h * sin(time * 1.08 + 10.0 * d.x + 8.7 * d.z);
                float2 moonOffset = (uv - float2(.6245, .621)) * float2(4.0, 1.0);
                half moon = 1.0h - smoothstep(.09, .17, length(moonOffset));
                // Let the painted ring show through a narrow amber penumbra. The brightest
                // ivory is reserved for the crescent itself and a few stellar pinpoints.
                half pigment = smoothstep(.035h, .42h, Luminance(paint));
                half outerGlow = halo * (.28h + .30h * pigment) + .32h * halo * halo;
                paint += outerGlow * lerp(half3(.29h, .18h, .085h), half3(.54h, .27h, .058h), moon);
                paint += core * core * shimmer * lerp(half3(1.10h, .77h, .35h), half3(1.8h, .86h, .15h), moon)
                       + core * core * core * half3(.63h, .56h, .38h);

                // The veil has finite apparent distance; bounded head translation gives it
                // parallax without letting large world coordinates stretch or swim the stars.
                float3 eye = _WorldSpaceCameraPos;
                float3 veilRay = normalize(d + .21 * eye / (48.0 + length(eye)));
                half veil = Veil(veilRay, time);
                paint = paint * (1.0h - .16h * veil) + half3(.013h, .038h, .076h) * veil;
                paint += PinStars(domeUV, time) * half3(.41h, .54h, .78h) * smoothstep(.01, .15, elevation);
                half3 ink = SRGBToLinear(half3(.046h, .074h, .142h));
                #if defined(UNITY_COLORSPACE_GAMMA)
                    ink = half3(.046h, .074h, .142h);
                #endif
                paint = lerp(ink, paint, smoothstep(-0.10, 0.08, elevation));
                paint = lerp(paint, ink, smoothstep(1.27, 1.56, elevation));
                // Keep the silhouette still against the moving sky. The range of the matte
                // is -10 to +35 degrees, independent of the sky's vertical composition.
                float2 landscapeUV = float2(domeUV.x + .015, (degrees(elevation) + 10.0) / 45.0);
                float2 landDx = ddx(landscapeUV), landDy = ddy(landscapeUV);
                landDx.x -= round(landDx.x);
                landDy.x -= round(landDy.x);
                half4 landscape = SAMPLE_TEXTURE2D_GRAD(_Horizon, sampler_Horizon, landscapeUV,
                    landDx, landDy);
                paint = lerp(paint, landscape.rgb, landscape.a * smoothstep(-.65, -.18, elevation));
                return half4(paint, 1.0h);
            }
            ENDHLSL
        }
    }
}
