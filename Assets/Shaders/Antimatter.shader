Shader "Custom/PulseOutline"
{
    Properties
    {
        _FillColor ("Fill Color", Color) = (1,1,1,1)
        _OutlineColor ("Outline Color", Color) = (0,0,0,1)
        _OutlineWidth ("Outline Width (pixels)", Float) = 3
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
            float id = floor(phase);
            float f = frac(phase);
            float a = lerp(_MinAmp, _Amp, hash11(id));
            return 1.0 + a * sin(f * 3.14159265);
        }
        ENDCG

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

        Pass
        {
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float4 vert(appdata_base v) : SV_POSITION
            {
                float4 pos = v.vertex;
                pos.xyz *= PulseScale();
                return UnityObjectToClipPos(pos);
            }

            fixed4 frag() : SV_Target { return _FillColor; }
            ENDCG
        }
    }
}