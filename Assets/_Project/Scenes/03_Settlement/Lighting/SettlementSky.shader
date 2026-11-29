Shader "NutNut/Settlement/Autumn Sky"
{
    Properties
    {
        _Zenith ("Upper sky", Color) = (0.28, 0.50, 0.76, 1)
        _Horizon ("Distant air", Color) = (0.85, 0.77, 0.65, 1)
        _Valley ("Below horizon", Color) = (0.58, 0.54, 0.48, 1)
        [HDR] _Sunlight ("Light near the sun", Color) = (1.4, 1.05, 0.64, 1)
        _SunDirection ("Toward sun", Vector) = (0, 0.6, -0.8, 0)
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon, _Valley, _Sunlight;
                float4 _SunDirection;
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
            half4 SkyColor(Sky i) : SV_Target
            {
                float3 d = normalize(i.ray);
                float sun = saturate(dot(d, normalize(_SunDirection.xyz)));
                half3 air = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(d.y), 0.55));
                air = lerp(air, _Valley.rgb, smoothstep(0, 0.45, -d.y));
                half halo = 0.12h * pow(sun, 12) + 0.13h * pow(sun, 210);
                half disc = smoothstep(0.99988, 0.99995, sun);
                return half4(air + _Sunlight.rgb * (halo + disc), 1);
            }
            ENDHLSL
        }
    }
}
