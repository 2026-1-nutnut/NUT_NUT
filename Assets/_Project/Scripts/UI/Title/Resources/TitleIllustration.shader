Shader "NutNut/UI/Title Illustration"
{
    Properties
    {
        [PerRendererData] _MainTex ("Artwork", 2D) = "white" {}
        _TitleClock ("Unscaled animation time", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ TITLE_LOGO
            #include "UnityCG.cginc"

            struct Input { float4 position : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            sampler2D _MainTex;
            float _TitleClock;

            Varyings vert(Input input)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(input.position);
                o.uv = input.uv;
                o.color = input.color;
                return o;
            }

            // Coordinates are top-down pixels of the transparent squirrel sprite.
            float mask(float2 p, float2 center, float2 radius)
            {
                float2 d = (p - center) / radius;
                return 1 - smoothstep(.52, 1, dot(d, d));
            }

            float2 turn(float2 p, float2 pivot, float angle)
            {
                float2 d = p - pivot;
                float s, c;
                sincos(angle, s, c);
                return float2(c*d.x-s*d.y, s*d.x+c*d.y)-d;
            }

            float pulse(float t, float period, float duration)
            {
                float phase = frac(t / period) * period;
                return smoothstep(0, .45 * duration, phase) * (1-smoothstep(.55 * duration, duration, phase));
            }

            float eyelid(float2 p, float2 center, float2 eye, float closed)
            {
                float2 d = p - center;
                float amount = closed * (1 - smoothstep(.9, 1.4, abs(d.x)/eye.x));
                float curve = saturate(1 - (d.x*d.x)/(eye.x*eye.x));
                float lidBend = .13 * eye.y * amount * curve * (1-smoothstep(eye.y,eye.y+29,abs(d.y)));
                d.y -= lidBend;
                // Compress the iris to a thin crease and stretch adjacent fur to meet it.
                float extent = eye.y + 29;
                float lid = eye.y * (1 - .955 * amount);
                float y = abs(d.y);
                float sampleY = y < lid ? y * eye.y / lid :
                    eye.y + (y-lid) * (extent-eye.y) / (extent-lid);
                return y < extent ? sign(d.y)*(sampleY-y)-lidBend : 0;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                #if defined(TITLE_LOGO)
                    half4 ink = tex2D(_MainTex, uv);
                    float ridge = smoothstep(.36,.51,uv.y) * (1-smoothstep(.51,.6,uv.y));
                    float sweep = frac(_TitleClock / 4.6) * 2.4 - .55;
                    float gleam = 1-smoothstep(.015,.105,abs(uv.x + .13*uv.y - sweep));
                    half3 silver = lerp(half3(.68,.76,.81), half3(.98,.985,1), smoothstep(.1,.74,uv.y));
                    ink.rgb *= lerp(silver, half3(1,1,1), saturate(ridge*.65+gleam));
                    return ink * input.color;
                #else
                    const float2 size = float2(1328,1184);
                    float2 p = float2(uv.x,1-uv.y)*size;
                    float2 q = p;
                    float blink = pulse(_TitleClock,1,.16);
                    q.y += eyelid(p,float2(831,449),float2(52,59),blink);
                    q.y += eyelid(p,float2(1033,437),float2(25,54),blink);
                    float twitch = pulse(_TitleClock,1.8,.23);
                    q += turn(p,float2(676,265), .107*twitch*mask(p,float2(690,123),float2(130,164)));
                    q += turn(p,float2(956,251),-.09*twitch*mask(p,float2(952,120),float2(121,148)));
                    float sway = sin(_TitleClock*UNITY_PI);
                    q += turn(p,float2(450,737),.030*sway*mask(p,float2(317,369),float2(300,390)));
                    half4 fur = tex2D(_MainTex,float2(q.x/size.x,1-q.y/size.y));
                    // Discard residual matte noise outside the fur while retaining the soft painted edge.
                    fur.a = saturate((fur.a - .035h) / .955h);
                    return fur * input.color;
                #endif
            }
            ENDHLSL
        }
    }
}
