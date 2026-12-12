Shader "NutNut/Settlement/Valley Air"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "VillageLight.hlsl"

        float3 RayToSurface(float2 uv, out float d, out float geometry)
        {
            float raw = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                geometry = step(1e-6, raw);
            #else
                geometry = step(1e-6, 1 - raw);
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
            float3 ray = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP) - GetCameraPositionWS();
            d = max(.001, length(ray));
            return ray / d;
        }

        float _TownHigh;

        // Estimate contact shadows in a small world-space neighbourhood. Opposite
        // depth gradients cancel on flat slopes. Reject distant silhouettes.
        half Contact(float2 uv, float d)
        {
            if (_TownHigh < .5 || d > 22) return 0;
            float z = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            float2 texels = .5 * float2(UNITY_MATRIX_P._m00, abs(UNITY_MATRIX_P._m11)) / max(.6, z);
            const float2 offsets[4] = { float2(.11,0), float2(0,.11), float2(.16,.16), float2(.16,-.16) };
            half shadow = 0;
            [unroll] for (int k = 0; k < 4; ++k)
            {
                float2 delta = offsets[k] * texels;
                float a = z - LinearEyeDepth(SampleSceneDepth(uv + delta), _ZBufferParams);
                float b = z - LinearEyeDepth(SampleSceneDepth(uv - delta), _ZBufferParams);
                float scale = k < 2 ? .11 : .226;
                half weight = 1 - smoothstep(1, 2.5, max(abs(a),abs(b)) / scale);
                shadow += weight * saturate((a + b) / scale - .055);
            }
            return shadow * .076 * (1 - smoothstep(12, 22, d));
        }

        // Integrate light at half resolution, sharing the target with contact shadows.
        half4 Trace(Varyings i) : SV_Target
        {
            float d, geometry;
            float3 ray = RayToSurface(i.texcoord, d, geometry);
            float limit = min(d, 58);
            half contact = Contact(i.texcoord, d);
            float mu = dot(ray, _MainLightPosition.xyz);
            [branch] if (mu < .27 || limit < 2)
                return half4(0, limit / 58, contact, 1);

            int steps = _TownHigh > .5 ? 12 : 8;
            float stepLength = limit / steps;
            float jitter = .15 + .70 * frac(52.982 * frac(dot(i.positionCS.xy, float2(.06711056, .00583715))));
            float3 eye = GetCameraPositionWS();
            float3 stepUV = mul((float3x3)_TownLightProjection, ray) * stepLength;
            float3 uvz = VillageLightUV(eye) + stepUV * jitter;
            float t = jitter * stepLength;
            half sum = 0;
            [loop] for (int k = 0; k < steps; ++k)
            {
                half2 vis = VillageVisibility(uvz);
                half density = saturate(1.05 - (eye.y + ray.y * t) * .046);
                sum += density * smoothstep(2, 9, t) * vis.x * vis.y;
                t += stepLength;
                uvz += stepUV;
            }
            return half4(sum * stepLength / 58, limit / 58, contact, 1);
        }

        half2 ReadLighting(float2 uv, float limit)
        {
            // Four overlapping bilinear taps suppress stratification without a
            // second blur buffer. Reject light longer than this solid sightline.
            half3 sum = 0;
            [unroll] for (int k = 0; k < 4; k++)
            {
                float2 off = float2((k & 1) ? 1 : -1, (k & 2) ? 1 : -1) * 1.54 / _ScaledScreenParams.xy;
                half3 field = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv + off, 0).rgb;
                half weight = 1 - smoothstep(.009, .086, abs(field.y - limit / 58));
                sum += half3(field.x, field.z, 1) * weight;
            }
            return sum.xy / max(1, sum.z);
        }

        half4 Valley(float2 uv, bool shafts)
        {
            float d, geometry;
            float3 v = RayToSurface(uv, d, geometry);
            float3 eye = GetCameraPositionWS();
            half night = _TownLightState.x;
            half mu = saturate(dot(v, _MainLightPosition.xyz));
            half lobe = pow(mu, 5);
            half core = pow(mu, 35);
            half3 dusk = lerp(half3(.183, .137, .219), half3(.008, .022, .073), night);
            half3 sun = lerp(half3(1, .43, .127), half3(.15, .502, .97), night);
            half3 farTint = lerp(half3(.359, .21, .284), half3(.021, .056, .146), night);
            half3 tint = lerp(dusk, farTint, smoothstep(12, 72, d)) +
                sun * lerp(.155 * lobe + .23 * core, .054 * lobe + .057 * core, night);

            // Closed-form distance bands with one height sample in the valley.
            float limit = min(d, 58);
            float height = max(0, eye.y + v.y * limit * .68);
            float ground = max(0, limit - 18) * exp2(-height * .46);
            float mass = .002 * smoothstep(8, 24, d) * limit + smoothstep(20, 47, d) * saturate(dot(v, float3(.2, 0, -.95))) * .52
                       + max(0, limit - 5) * .0017 + max(0, d - 15) * .0026
                       + max(0, d - 41) * .033 + ground * .020;
            half fog = (1 - exp(-mass)) * geometry;
            half3 light = 0;
            half contact = 0;
            [branch] if (shafts && ((mu > .36 && limit > 2) || (_TownHigh > .5 && d < 22)))
            {
                half2 lighting = ReadLighting(uv, limit);
                half path = lighting.x;
                contact = lighting.y * geometry;
                half energy = lerp(3.22, .83, night) * smoothstep(.36, .52, mu);
                light = sun * (path * 58) * (.00003 + lobe * .0042 + core * .018) * energy;
            }
            half3 halo = lerp(sun, half3(.8, 1, 1), .15) *
                (.008 * lobe + .062 * core + pow(mu, 780) * lerp(.68, .03, night)) * smoothstep(13, 62, d);
            return half4(tint * fog + light + halo, fog + (1 - fog) * contact);
        }
        half4 Composite(Varyings i) : SV_Target { return Valley(i.texcoord, true); }
        half4 HazeOnly(Varyings i) : SV_Target { return Valley(i.texcoord, false); }
        ENDHLSL

        Pass
        {
            Name "Shaft lengths"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Trace
            ENDHLSL
        }
        Pass
        {
            Name "Valley"
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Composite
            ENDHLSL
        }
        Pass
        {
            Name "Mist only"
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment HazeOnly
            ENDHLSL
        }
    }
}
