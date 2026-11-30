Shader "NutNut/Settlement/Directional Contacts"
{
    Properties { _Opacity ("Contact occlusion", Range(0, 0.5)) = 0.23 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            Blend DstColor Zero
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Opacity;
                float4 _SettlementSun;
            CBUFFER_END

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                #endif
                float3 p = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 n = normalize(cross(ddx(p), ddy(p)));
                float3 eye = GetWorldSpaceViewDir(p);
                n *= dot(n, eye) < 0 ? -1 : 1;
                float distanceToSurface = -TransformWorldToView(p).z;
                if (distanceToSurface < 0.10 || distanceToSurface > 18.0) return 1;
                float angle = dot(n, _SettlementSun.xyz);
                if (angle <= 0.08) return 1;

                // Restrict intersections to a thin layer near the receiver. A foreground silhouette
                // that happens to overlap a distant wall must not paint a wide dark outline on it.
                float3 start = p + n * (0.009 + distanceToSurface * 0.00065);
                float contact = 0;
                [unroll] for (int tap = 1; tap <= 4; ++tap)
                {
                    float t = tap * tap * 0.015;
                    float3 target = start + _SettlementSun.xyz * t;
                    float4 clip = TransformWorldToHClip(target);
                    float2 sampleUV = ComputeScreenPos(clip).xy / clip.w;
                    if (any(sampleUV < 0.001) || any(sampleUV > 0.999)) continue;
                    float sceneZ = LinearEyeDepth(SampleSceneDepth(sampleUV), _ZBufferParams);
                    float gap = clip.w - sceneZ;
                    float weight = smoothstep(0.008, 0.023, gap) * (1.0 - smoothstep(0.055, 0.13, gap));
                    contact = max(contact, weight * (1.0 - t * 1.6));
                }
                half amount = _Opacity * contact * smoothstep(0.08, 0.45, angle) * (1.0 - smoothstep(10.0, 18.0, distanceToSurface));
                return half4(1.0h - amount * half3(1.0h, 0.93h, 0.82h), 1);
            }
            ENDHLSL
        }
    }
}
