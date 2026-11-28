
Shader "JOIDA/AnimatedIslandMist"
{
    Properties
    {
        _FogColor ("Fog Color", Color) = (0.035, 0.20, 0.205, 1)
        _VariationColor ("Fog Variation", Color) = (0.085, 0.28, 0.265, 1)

        _Opacity ("Fog Opacity", Range(0, 1)) = 1

        _LargeScale ("Large Clouds Scale", Range(0.1, 5)) = 0.8
        _DetailScale ("Detail Scale", Range(1, 10)) = 2.0

        _LargeSpeed ("Large Clouds Speed", Range(0, 2)) = 0.25
        _DetailSpeed ("Detail Speed", Range(0, 2)) = 0.5

        _Distortion ("Cloud Distortion", Range(0, 2)) = 0.35
        _DetailStrength ("Detail Strength", Range(0, 1)) = 0.3
        _Contrast ("Cloud Contrast", Range(0.5, 2)) = 1.0

        _ColorInfluence ("Color Influence", Range(0, 1)) = 0.7
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent-100"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1

            CGPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _FogColor;
            fixed4 _VariationColor;

            float _Opacity;
            float _LargeScale;
            float _DetailScale;
            float _LargeSpeed;
            float _DetailSpeed;
            float _Distortion;
            float _DetailStrength;
            float _Contrast;
            float _ColorInfluence;

            struct Input
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
            };

            struct Output
            {
                float4 pos : SV_POSITION;
                float2 world : TEXCOORD0;
                float4 color : COLOR;
            };

            Output vert(Input v)
            {
                Output o;

                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xz;

                // Preserve vertex colors and alpha
                o.color = v.color;

                return o;
            }

            float mistHash(float2 p)
            {
                return frac(
                    sin(dot(p, float2(127.1, 311.7))) * 43758.5453
                );
            }

            float mistNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);

                f = f * f * (3.0 - 2.0 * f);

                float a = mistHash(i);
                float b = mistHash(i + float2(1, 0));
                float c = mistHash(i + float2(0, 1));
                float d = mistHash(i + float2(1, 1));

                return lerp(
                    lerp(a, b, f.x),
                    lerp(c, d, f.x),
                    f.y
                );
            }

            // Smooth multi-layer cloud noise
            float mistFBM(float2 p)
            {
                float value = 0;
                float amplitude = 0.5;

                for (int j = 0; j < 4; j++)
                {
                    value += mistNoise(p) * amplitude;

                    p *= 2.0;
                    amplitude *= 0.5;
                }

                return value;
            }

            fixed4 frag(Output i) : SV_Target
            {
                float t = _Time.y;

                float2 p = i.world * _LargeScale;

                // Independent cloud movement
                float2 wind1 = float2(
                    t * _LargeSpeed,
                    -t * _LargeSpeed * 0.45
                );

                float2 wind2 = float2(
                    -t * _DetailSpeed * 0.5,
                    t * _DetailSpeed
                );

                // Soft organic coordinate distortion
                float2 warp;

                warp.x = mistFBM(
                    p * 0.7 + wind1 + float2(3.2, 1.7)
                );

                warp.y = mistFBM(
                    p * 0.7 + wind2 + float2(8.1, 4.3)
                );

                float2 distorted = p +
                    (warp - 0.5) * _Distortion;

                // Large soft cloud formations
                float broad = mistFBM(
                    distorted + wind1
                );

                // Smaller moving cloud details
                float detail = mistFBM(
                    distorted * _DetailScale + wind2
                );

                // Combine without harsh contours
                float cloud = lerp(
                    broad,
                    detail,
                    _DetailStrength
                );

                // Gentle density variation
                cloud = saturate(
                    0.5 + (cloud - 0.5) * _Contrast
                );

                // Soft cloud colors
                float3 haze = lerp(
                    _FogColor.rgb,
                    _VariationColor.rgb,
                    cloud
                );

                float3 mist = lerp(
                    i.color.rgb,
                    haze,
                    _ColorInfluence
                );

                // Preserve grid-based territory reveal
                float alpha = saturate(
                    i.color.a * _Opacity
                );

                return fixed4(mist, alpha);
            }

            ENDCG
        }
    }
}
