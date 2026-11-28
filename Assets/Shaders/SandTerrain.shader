Shader "Custom/SandTerrain"
{
    Properties
    {
        _DarkColor      ("Dark Sand",  Color) = (0.78, 0.65, 0.40, 1)
        _LightColor     ("Light Sand", Color) = (0.96, 0.87, 0.62, 1)
        _SpeckColor     ("Speck Color", Color) = (0.55, 0.42, 0.25, 1)

        _Tiling         ("Tiling (cells per world unit XY)", Vector) = (0.35, 0.35, 0, 0)
        _Offset         ("Offset", Vector) = (0, 0, 0, 0)
        [Toggle] _UseXZ ("Use XZ plane (3D top-down)", Float) = 0

        _PatchContrast  ("Patch Contrast",  Range(0, 2))   = 1.0
        _RippleStrength ("Ripple Strength", Range(0, 1))   = 0.35
        _RippleFreq     ("Ripple Frequency", Range(1, 40)) = 14
        _RippleWarp     ("Ripple Warp",     Range(0, 3))   = 1.2
        _Grain          ("Grain Strength",  Range(0, 1))   = 0.18
        _GrainScale     ("Grain Scale",     Range(5, 120)) = 40
        _Specks         ("Specks Amount",   Range(0, 0.2)) = 0.04
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _DarkColor, _LightColor, _SpeckColor;
            float4 _Tiling, _Offset;
            float _UseXZ, _PatchContrast, _RippleStrength, _RippleFreq, _RippleWarp;
            float _Grain, _GrainScale, _Specks;

            struct appdata { float4 vertex : POSITION; };
            struct v2f     { float4 pos : SV_POSITION; float3 wpos : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos  = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float hash21 (float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise (float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm (float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += a * vnoise(p);
                    p *= 2.03;
                    a *= 0.5;
                }
                return v;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 w = (_UseXZ > 0.5) ? i.wpos.xz : i.wpos.xy;
                w = w * _Tiling.xy + _Offset.xy;

                // крупные пятна: светлее / темнее
                float broad = saturate((fbm(w * 0.6) - 0.5) * _PatchContrast + 0.5);

                // рябь от ветра (волнистые полосы)
                float warp = fbm(w * 1.3 + 7.0);
                float rip = sin((w.x * 0.9 + w.y * 0.5 + warp * _RippleWarp * 6.0) * _RippleFreq * 0.35);
                rip = smoothstep(0.35, 0.95, rip * 0.5 + 0.5);

                float shade = saturate(broad + (rip - 0.5) * _RippleStrength);
                fixed3 col = lerp(_DarkColor.rgb, _LightColor.rgb, shade);

                // зерно
                float g = hash21(floor(w * _GrainScale));
                col *= 1.0 + (g - 0.5) * _Grain;

                // редкие тёмные крупинки
                float sp = hash21(floor(w * _GrainScale * 0.5) + 31.7);
                col = lerp(col, _SpeckColor.rgb, step(1.0 - _Specks, sp) * 0.8);

                return fixed4(saturate(col), 1);
            }
            ENDCG
        }
    }
}
