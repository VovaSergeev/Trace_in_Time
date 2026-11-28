Shader "Custom/PulseOutlineImage"
{
    Properties
    {
        _MainTex ("Screen Image", 2D) = "white" {}
        _OutlineColor ("Outline Color", Color) = (0,0,0,1)
        _OutlineWidth ("Outline Width (pixels)", Float) = 3
        _Speed ("Pulses Per Second", Float) = 12
        _MinAmp ("Min Amplitude", Float) = 0.02
        _Amp ("Max Amplitude", Float) = 0.15
        _Scroll ("Scroll (x,y)", Vector) = (0,0,0,0)
        _WaveFreq ("Wave Frequency", Float) = 15
        _WaveSpeed ("Wave Speed", Float) = 1.5
        _WaveAmp ("Wave Amplitude", Float) = 0.01
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _MainTex;
        fixed4 _OutlineColor;
        float4 _Scroll;
        float _OutlineWidth, _Speed, _MinAmp, _Amp;
        float _WaveFreq, _WaveSpeed, _WaveAmp;

        float hash11(float n) { return frac(sin(n * 127.1) * 43758.5453); }

        float PulseScale()
        {
            float phase = _Time.y * _Speed;
            float id = floor(phase);
            float f = frac(phase);
            float a = lerp(_MinAmp, _Amp, hash11(id));
            return 1.0 + a * sin(f * 3.14159265);
        }
        ENDCG

        // Проход 1: обводка фиксированной толщины в пикселях
        Pass
        {
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float4 vert(appdata_base v) : SV_POSITION
            {
                float4 pos = v.vertex;
                pos.xyz *= PulseScale();

                float4 clipPos = UnityObjectToClipPos(pos);

                float3 viewN = mul((float3x3)UNITY_MATRIX_IT_MV, normalize(v.vertex.xyz));
                float2 dir = normalize(viewN.xy + 1e-6);
                dir.y *= _ProjectionParams.x;

                float2 offsetNDC = dir * _OutlineWidth * 2.0 / _ScreenParams.xy;
                clipPos.xy += offsetNDC * clipPos.w;

                return clipPos;
            }

            fixed4 frag() : SV_Target { return _OutlineColor; }
            ENDCG
        }

        // Проход 2: заливка картинкой по экранным координатам
        Pass
        {
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 scrPos : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                float4 p = v.vertex;
                p.xyz *= PulseScale();
                o.pos = UnityObjectToClipPos(p);
                o.scrPos = ComputeScreenPos(o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.scrPos.xy / i.scrPos.w;

                // движение в одну сторону
                uv += _Scroll.xy * _Time.y/10;

                // волны
                float t = _Time.y * _WaveSpeed;
                uv.x += sin(uv.y * _WaveFreq + t) * _WaveAmp;
                uv.y += cos(uv.x * _WaveFreq + t) * _WaveAmp;

                return tex2D(_MainTex, uv);
            }
            ENDCG
        }
    }
}