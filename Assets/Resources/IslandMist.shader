Shader "JOIDA/IslandMist"
{
    SubShader
    {
        Tags { "Queue"="Transparent-100" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex : POSITION; float4 color : COLOR; };
            struct Output { float4 pos : SV_POSITION; float2 world : TEXCOORD0; float4 color : COLOR; };
            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xz;
                o.color = v.color;
                return o;
            }
            float mistHash(float2 cell)
            {
                return frac(sin(cell.x * 17.31 + cell.y * 43.73) * 829.72);
            }
            float mistNoise(float2 coord)
            {
                float2 square = floor(coord);
                float2 blend = frac(coord);
                blend = blend * blend * (3 - 2 * blend);
                float4 corners = float4(mistHash(square), mistHash(square + float2(1,0)),
                    mistHash(square + float2(0,1)), mistHash(square + 1));
                return lerp(lerp(corners.x,corners.y,blend.x),lerp(corners.z,corners.w,blend.x),blend.y);
            }
            fixed4 frag(Output i) : SV_Target
            {
                float2 wind = float2(_Time.y * .16, -_Time.y * .08);
                float2 p = i.world * float2(.43,.68);
                float broad = mistNoise(p + wind);
                float detail = mistNoise(p * 2.05 - wind * .66 + broad * .45);
                float wisps = mistNoise(p * 4.1 + wind * .55);
                float cloud = smoothstep(.26,.79,broad * .58 + detail * .29 + wisps * .13);
                float3 haze = lerp(float3(.035,.20,.205),float3(.085,.28,.265),cloud);
                float3 mist = lerp(i.color.rgb,haze,.70);
                return fixed4(mist,i.color.a);
            }
            ENDCG
        }
    }
}
