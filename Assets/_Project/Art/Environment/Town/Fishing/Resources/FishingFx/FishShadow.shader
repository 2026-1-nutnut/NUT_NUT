Shader "NutNut/Fishing/FishShadow"
{
    Properties
    {
        _TailBend("Tail bend", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
                float _TailBend;
            CBUFFER_END
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                // A single smooth shadow shape with a tapered body and a gently moving tail.
                float taper = lerp(0.72, 1.0, smoothstep(-0.35, 0.25, p.y));
                float body = length(float2(p.x / (0.66 * taper), (p.y - 0.23) / 0.66)) - 1.0;
                float tailX = p.x - _TailBend * (1.0 - smoothstep(-0.92, -0.24, p.y));
                float spread = lerp(0.11, 0.49, saturate((-p.y - 0.23) / 0.62));
                float tail = max(abs(tailX) - spread, max(p.y + 0.20, -p.y - 0.88));
                float notch = min(0.14 - abs(tailX), -p.y - 0.72);
                tail = max(tail, notch);
                float silhouette = min(body, tail);
                half opacity = (1.0 - smoothstep(-0.045, 0.085, silhouette)) * 0.80;
                return half4(0.0015, 0.003, 0.006, opacity);
            }
            ENDHLSL
        }
    }
}
