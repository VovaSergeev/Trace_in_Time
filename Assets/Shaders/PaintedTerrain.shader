Shader "Archipelago/PaintedTerrain"
{
    Properties
    {
        _MainTex ("Painted hex", 2D) = "white" {}
        _Color ("Edge color", Color) = (1,1,1,1)
        _MapTint ("Map tint", Color) = (1,1,1,1)
        _PaintStrength ("Paint strength", Range(0,1)) = 0.16
        _Motion ("Water motion", Range(0,1)) = 0
        _WaterPatternScale ("Water pattern scale", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 _Color, _MapTint;
            float _Motion, _WaterPatternScale, _PaintStrength;
            float4 _VillageFireGlow;
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct v2f { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float2 world:TEXCOORD1; };
            v2f vert(appdata v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xz;

                float2 p = (v.uv - 0.5) * 0.97;
                o.uv = float2(-p.y / 0.8660254, p.x) + 0.5;
                return o;
            }
            float2 WaterOffset(float2 world)
            {
                const float2 period = float2(3, 1.7320508);

                float2 a = (frac(world / period + .5) - .5) * period;
                float2 b = (frac(world / period) - .5) * period;
                return dot(a, a) < dot(b, b) ? a : b;
            }
            fixed4 frag(v2f i):SV_Target
            {
                fixed4 painted = tex2D(_MainTex, i.uv);
                fixed3 color = lerp(_Color.rgb, painted.rgb, painted.a * _PaintStrength);
                if (_Motion > 0)
                {
                    float2 p = i.world * _WaterPatternScale;
                    float2 offset = WaterOffset(p);
                    float2 waterUV = float2(-offset.y / .8660254, offset.x) * .485 + .5;
                    float2 centered = abs(waterUV - .5);
                    float edge = smoothstep(0, .12, .5 - max(centered.x, centered.x * .5 + centered.y));
                    float t = _Time.y * 1.15;
                    waterUV += _Motion * .035 * edge * float2(
                        sin(waterUV.y * 12 + t) + .3 * sin(waterUV.x * 19 - t * .7),
                        sin(waterUV.x * 11 - t * .8));
                    float2 gradientUV = float2(-p.y / .8660254, p.x) * .485;
                    fixed4 water = tex2Dgrad(_MainTex, waterUV, ddx(gradientUV), ddy(gradientUV));
                    fixed3 sea = lerp(_Color.rgb, water.rgb, water.a);
                    color = lerp(color, sea, _Motion);
                }
                float glow = (1 - smoothstep(0, max(.001, _VillageFireGlow.z), distance(i.world, _VillageFireGlow.xy))) * _VillageFireGlow.w;
                return fixed4(saturate(color * _MapTint.rgb + fixed3(.45,.19,.045) * glow), 1);
            }
            ENDCG
        }
    }
}