Shader "NutNut/Sky/Starry Night"
{
    Properties
    {
        [NoScaleOffset] _Panorama ("Painted upper hemisphere", 2D) = "black" {}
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

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.ray);
                float longitude = atan2(d.x, d.z + 1e-7);
                float elevation = asin(clamp(d.y, -1.0, 1.0));
                float2 uv = float2(0.5 + longitude / TWO_PI + _Heading / 360.0, (elevation + 0.13) / 1.70);

                // Gently advect the paint without sliding the whole sky against the skyline.
                float phase = _Time.y * 0.14;
                uv += float2(0.0009 * sin(phase + 3.0 * longitude + 9.0 * elevation),
                             0.0017 * cos(phase + longitude - 7.0 * elevation));
                // Shortest longitude differences keep mip selection continuous on the back seam.
                float2 dx = ddx(uv), dy = ddy(uv);
                dx.x -= round(dx.x);
                dy.x -= round(dy.x);
                half3 paint = SAMPLE_TEXTURE2D_GRAD(_Panorama, sampler_Panorama, uv, dx, dy).rgb;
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
