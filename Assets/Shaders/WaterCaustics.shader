Shader "Archipelago/CalmWater"
{
    Properties
    {
        _DeepColor     ("Deep Color",     Color) = (0.00, 0.55, 0.90, 1)
        _ShallowColor  ("Shallow Color",  Color) = (0.25, 0.85, 1.00, 1)
        _LineColor     ("Line Color",     Color) = (1, 1, 1, 1)

        _Tiling        ("Tiling (cells per world unit XY)", Vector) = (0.35, 0.35, 0, 0)
        _Offset        ("Offset", Vector) = (0, 0, 0, 0)
        [Toggle] _UseXZ ("Use XZ plane (3D top-down)", Float) = 0
        _Speed         ("Speed",          Range(0, 3))      = 0.5
        _LineWidth     ("Line Width",     Range(0.01, 0.5)) = 0.14
        _LineIntensity ("Line Intensity", Range(0, 3))      = 1.2
        _Distort       ("Wobble",         Range(0, 0.3))    = 0.06
        _Sparkle       ("Sparkle",        Range(0, 5))      = 2.0
        _RippleStrength ("Small wave strength", Range(0, 0.5)) = 0.18
        _SunStrength ("Sun reflection", Range(0, 2)) = 0.65
        _SunSharpness ("Sun highlight sharpness", Range(8, 128)) = 48
        _SkyTint ("Sky reflection tint", Color) = (0.65, 0.84, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            fixed4 _DeepColor, _ShallowColor, _LineColor;
            float4 _Tiling, _Offset;
            float _RippleStrength, _SunStrength, _SunSharpness;
            fixed4 _SkyTint;
            float _UseXZ, _Speed, _LineWidth, _LineIntensity, _Distort, _Sparkle;

            // Период повтора узора в ячейках (нужен только для точности float/hash).
            // При 0.35 ячейки/юнит это ~365 юнитов до повтора - незаметно.
            static const float PERIOD = 128.0;

            struct appdata { float4 vertex : POSITION; };
            struct v2f     { float4 pos : SV_POSITION; float3 wpos : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos  = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float2 hash22 (float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)),
                           dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            // (F1, F2) - расстояния до ближайшей и второй ближайшей точки
            float2 voronoi (float2 p, float t)
            {
                float2 g = floor(p);
                float2 f = frac(p);
                float F1 = 8.0, F2 = 8.0;

                for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    float2 o = float2(i, j);
                    float2 c = g + o;
                    c -= PERIOD * floor(c / PERIOD);

                    float2 h  = hash22(c);
                    float2 pt = 0.5 + 0.28 * sin(t * 0.65 + 6.2831853 * h);
                    float  d  = length(o + pt - f);

                    if (d < F1) { F2 = F1; F1 = d; }
                    else if (d < F2) { F2 = d; }
                }
                return float2(F1, F2);
            }

            // p - уже масштабированные мировые координаты
            float2 causticLayer (float2 p, float t)
            {
                p += _Distort * float2(sin(p.y * 1.7 + t * 1.3),
                                       cos(p.x * 1.9 - t * 1.1));

                float2 F = voronoi(p, t);
                float edge = F.y - F.x;
                float aa = max(fwidth(edge), 0.001);
                float glow = 1.0 - smoothstep(max(0.0, _LineWidth - aa), _LineWidth + aa, edge);
                glow = saturate(glow);
                return float2(glow, F.x);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y * _Speed;

                float2 w = (_UseXZ > 0.5) ? i.wpos.xz : i.wpos.xy;
                w = w * _Tiling.xy + _Offset.xy;

                float2 flow = float2(0.09, 0.045) * t;
                float2 L1 = causticLayer(w + flow, t);
                float2 L2 = causticLayer(w * 1.37 - flow * 0.65 + 17.3, -t * 0.55 + 3.0);

                float body  = 1.0 - smoothstep(0.0, 0.9, L1.y);
                float body2 = 1.0 - smoothstep(0.0, 0.9, L2.y);
                float shade = saturate(body * 0.6 + body2 * 0.4);
                fixed3 col = lerp(_DeepColor.rgb, _ShallowColor.rgb, shade);

                float shimmer = 0.85 + 0.15 * sin(w.x * 1.3 + w.y * 0.8 + t);
                float lines = saturate((L1.x * 0.8 + L2.x * 0.2) * _LineIntensity * shimmer);
                col = lerp(col, _LineColor.rgb, lines);
                col = lerp(col, _LineColor.rgb, saturate(L1.x * L2.x * _Sparkle * 0.12));

                // Small crossed waves perturb the normal without moving tile edges.
                float2 surface = (_UseXZ > 0.5) ? i.wpos.xz : i.wpos.xy;
                float waveTime = _Time.y * _Speed;
                float2 slope = float2(1.0, 0.35) * cos(dot(surface, float2(1.8, 0.63)) + waveTime * 2.1);
                slope += float2(-0.4, 0.9) * cos(dot(surface, float2(-1.12, 2.52)) - waveTime * 1.6) * 0.6;
                // Fade fine detail at distance to avoid shimmering pixels.
                float detail = 1.0 - smoothstep(0.15, 0.8, length(fwidth(surface)));
                slope += float2(0.7, -0.6) * cos(dot(surface, float2(5.6, -4.8)) + waveTime * 2.8) * 0.22 * detail;
                slope *= _RippleStrength;
                float3 normal = (_UseXZ > 0.5) ? normalize(float3(-slope.x, 1, -slope.y))
                    : normalize(float3(-slope.x, -slope.y, 1));
                float3 perspectiveView = normalize(_WorldSpaceCameraPos.xyz - i.wpos);
                float3 orthoView = normalize(UNITY_MATRIX_V[2].xyz);
                float3 viewDir = normalize(lerp(perspectiveView, orthoView, unity_OrthoParams.w));
                float3 lightDir = normalize(UnityWorldSpaceLightDir(i.wpos));
                float3 halfDir = normalize(lightDir + viewDir);
                float facing = saturate(dot(normal, halfDir));
                float highlight = pow(facing, _SunSharpness);
                float broadReflection = pow(facing, 12.0) * 0.14;
                float fresnel = pow(1.0 - saturate(dot(normal, viewDir)), 4.0);
                col = lerp(col, _SkyTint.rgb, fresnel * 0.3);
                float sun = (highlight + broadReflection) * _SunStrength * saturate(dot(normal, lightDir));
                // Screen blend keeps the blue surface under the bright highlights.
                col = 1.0 - (1.0 - col) * (1.0 - saturate(_LightColor0.rgb * sun));
                return fixed4(saturate(col), 1);
            }
            ENDCG
        }
    }
}
