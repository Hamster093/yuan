// 刀身拖尾用的加法材质（Built-in RP）
// uv.x = 时间轴（新→旧）, uv.y = 沿刀身（根→尖）
Shader "Custom/SwordTrailRibbon"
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

                // 刀身两侧软边：uv.y = 0/1 是刀刃边缘
                float edge = smoothstep(0.0, _EdgeSoftness, uv.y)
                           * smoothstep(0.0, _EdgeSoftness, 1.0 - uv.y);

                // 旧端/新端各留一点淡出，避免断面
                float ends = smoothstep(0.0, 0.04, uv.x)
                           * smoothstep(0.0, 0.08, 1.0 - uv.x);

                // 噪声沿时间轴流动，轻微扰动用色带纹理，避免纯色
                float2 noiseUV = uv * _NoiseScale + float2(_Time.y * _ScrollSpeed, 0.0);
                float noise = tex2D(_NoiseTex, noiseUV).r;

                float2 distortion = (noise - 0.5) * _NoiseStrength * 0.12;
                fixed4 tex = tex2D(_MainTex, uv + distortion);

                float alpha = tex.a * i.color.a * _Color.a * edge * ends;

                // 新端偏亮、旧端偏深，颜色随拖尾年龄过渡
                float3 tint = lerp(_Color.rgb, _ColorEnd.rgb, uv.x);
                float3 col = tex.rgb * tint * i.color.rgb * _Strength;

                // 噪声同时做亮度起伏，形成丝状高光
                col *= lerp(1.0, 0.55 + noise * 0.9, _NoiseStrength);

                // 加法混合：把 alpha 烘进颜色，输出即亮度
                return fixed4(col * alpha, 1);
            }
            ENDCG
        }
    }

    Fallback Off
}
