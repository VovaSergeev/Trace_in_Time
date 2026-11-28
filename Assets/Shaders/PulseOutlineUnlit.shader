Shader "Custom/PulseOutline"
{
    Properties
    {
        _FillColor ("Fill Color", Color) = (1,1,1,1)
        _OutlineColor ("Outline Color", Color) = (0,0,0,1)
        _OutlineWidth ("Outline Width", Float) = 0.03
        _Speed ("Pulses Per Second", Float) = 12
        _MinAmp ("Min Amplitude", Float) = 0.02
        _Amp ("Max Amplitude", Float) = 0.15
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        CGINCLUDE
        #include "UnityCG.cginc"

        fixed4 _FillColor, _OutlineColor;
        float _OutlineWidth, _Speed, _MinAmp, _Amp;

        float hash11(float n) { return frac(sin(n * 127.1) * 43758.5453); }

        float PulseScale()
        {
            float phase = _Time.y * _Speed;
            float id = floor(phase);          // номер пульса
            float f = frac(phase);            // прогресс внутри пульса 0..1
            float a = lerp(_MinAmp, _Amp, hash11(id)); // случайная амплитуда
            return 1.0 + a * sin(f * 3.14159265);
        }

        float4 Expand(float4 v, float3 n, float width)
        {
            v.xyz *= PulseScale();            // пульсация
            v.xyz += normalize(n) * width;    // обводка постоянной толщины
            return UnityObjectToClipPos(v);
        }
        ENDCG

        // Проход 1: обводка
        Pass
        {
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(appdata_base v) : SV_POSITION { return Expand(v.vertex, v.normal, _OutlineWidth); }
            fixed4 frag() : SV_Target { return _OutlineColor; }
            ENDCG
        }

        // Проход 2: белая заливка
        Pass
        {
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(appdata_base v) : SV_POSITION { return Expand(v.vertex, v.normal, 0); }
            fixed4 frag() : SV_Target { return _FillColor; }
            ENDCG
        }
    }
}