// 守岸人武器专用的刀光拖尾材质（Built-in RP）
// uv.x = 时间轴（新→旧）, uv.y = 沿刀身（根→尖）
Shader "Custom/ShorekeeperTrail"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _NoiseTex ("Noise (R)", 2D) = "white" {}
        _Color ("Head Color", Color) = (0.55, 0.8, 1, 1)
        _ColorEnd ("Tail Color", Color) = (0.15, 0.35, 0.85, 1)
        _Strength ("Strength", Range(0, 6)) = 2.2
        _EdgeSoftness ("Edge Softness", Range(0.01, 0.5)) = 0.18
        _NoiseScale ("Noise Scale", Float) = 1.5
        _NoiseStrength ("Noise Strength", Range(0, 1)) = 0.45
        _ScrollSpeed ("Noise Scroll Speed", Float) = 0.6
        _TextureScroll ("Texture Scroll Speed", Float) = 0.25
        _HeadBoost ("Head Boost", Range(0, 4)) = 1.2
        _TailErosion ("Tail Erosion", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Blend One One
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _NoiseTex;
            fixed4 _Color;
            fixed4 _ColorEnd;
            float _Strength;
            float _EdgeSoftness;
            float _NoiseScale;
            float _NoiseStrength;
            float _ScrollSpeed;
            float _TextureScroll;
            float _HeadBoost;
            float _TailErosion;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;

                // 刀身两侧软边
                float edge = smoothstep(0.0, _EdgeSoftness, uv.y)
                           * smoothstep(0.0, _EdgeSoftness, 1.0 - uv.y);

                // 时间两端淡出
                float ends = smoothstep(0.0, 0.04, uv.x)
                           * smoothstep(0.0, 0.08, 1.0 - uv.x);

                // 噪声沿时间轴流动，做轻微扰动和丝状高光
                float2 noiseUV = uv * _NoiseScale + float2(_Time.y * _ScrollSpeed, 0.0);
                float noise = tex2D(_NoiseTex, noiseUV).r;

                float2 distortion = (noise - 0.5) * _NoiseStrength * 0.12;
                float2 mainUV = uv + float2(_Time.y * _TextureScroll, 0.0);
                fixed4 tex = tex2D(_MainTex, mainUV + distortion);

                float alpha = tex.a * i.color.a * _Color.a * edge * ends;

                float3 tint = lerp(_Color.rgb, _ColorEnd.rgb, uv.x);
                float3 col = tex.rgb * tint * i.color.rgb * _Strength;

                col *= lerp(1.0, 0.55 + noise * 0.9, _NoiseStrength);

                // 刀头亮边
                col += _Color.rgb * _HeadBoost * pow(saturate(1.0 - uv.x), 8.0) * edge;

                // 尾部用噪声做侵蚀，边缘不规则
                float tailMask = smoothstep(0.45, 1.0, uv.x);
                float erosion = smoothstep(0.3, 0.85, noise);
                alpha *= lerp(1.0, erosion, tailMask * _TailErosion);

                return fixed4(col * alpha, 1);
            }
            ENDCG
        }
    }

    Fallback Off
}
