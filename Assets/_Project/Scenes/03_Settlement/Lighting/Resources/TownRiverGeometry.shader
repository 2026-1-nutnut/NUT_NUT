Shader "Hidden/NutNut/Settlement/River Geometry"
{
    Properties
    {
        _RiverAlbedo("Colour atlas", 2D) = "white" {}
        _RiverTint("Albedo and glow", Vector) = (1,1,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "RiverGeometry"
            Tags { "LightMode"="RiverGeometry" }
            HLSLPROGRAM
            #pragma raytracing RiverGeometry
            #include "UnityRayTracingMeshUtils.cginc"
            #include "../RiverHit.hlsl"

            Texture2D<float4> _RiverAlbedo;
            SamplerState sampler_RiverAlbedo;
            float4 _RiverTint;
            struct Attributes { float2 barycentrics; };

            [shader("closesthit")]
            void OnBank(inout RiverHit hit, in Attributes attr)
            {
                uint3 ids = UnityRayTracingFetchTriangleIndices(PrimitiveIndex());
                float3 weights = float3(1.0 - attr.barycentrics.x - attr.barycentrics.y, attr.barycentrics);
                float2 uv = UnityRayTracingFetchVertexAttribute2(ids.x, kVertexAttributeTexCoord0) * weights.x
                          + UnityRayTracingFetchVertexAttribute2(ids.y, kVertexAttributeTexCoord0) * weights.y
                          + UnityRayTracingFetchVertexAttribute2(ids.z, kVertexAttributeTexCoord0) * weights.z;
                float3 a = UnityRayTracingFetchVertexAttribute3(ids.x, kVertexAttributePosition);
                float3 b = UnityRayTracingFetchVertexAttribute3(ids.y, kVertexAttributePosition);
                float3 c = UnityRayTracingFetchVertexAttribute3(ids.z, kVertexAttributePosition);
                float3 n = normalize(mul(cross(b - a, c - a), (float3x3)WorldToObject3x4()));
                hit.normal = dot(WorldRayDirection(), n) > 0 ? -n : n;
                hit.albedo = _RiverAlbedo.SampleLevel(sampler_RiverAlbedo, uv, 0).rgb * _RiverTint.rgb;
                if (!UnityRayTracingHasVertexAttribute(kVertexAttributeTexCoord0))
                {
                    // Hand-painted market signage and the oak crown store colour per vertex.
                    hit.albedo *= UnityRayTracingFetchVertexAttribute4(ids.x, kVertexAttributeColor).rgb * weights.x
                                + UnityRayTracingFetchVertexAttribute4(ids.y, kVertexAttributeColor).rgb * weights.y
                                + UnityRayTracingFetchVertexAttribute4(ids.z, kVertexAttributeColor).rgb * weights.z;
                }
                hit.emission = _RiverTint.a;
                hit.distance = RayTCurrent();
            }
            ENDHLSL
        }
    }
}
