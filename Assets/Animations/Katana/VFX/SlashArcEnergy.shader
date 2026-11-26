// 刀气版扇形刀光（Built-in RP，加法混合，无需后处理）
// uv: x = 沿扇形张角方向, y = 从内径到外径
Shader "Custom/SlashArcEnergy"
{
    Properties
    {
        _MainTex ("Mask", 2D) = "white" {}
        _Color ("Color", Color) = (0.75, 0.9, 1, 1)
        _TintColor ("Tint (alpha = fade)", Color) = (1, 1, 1, 1)
        _Strength ("Strength", Range(0, 6)) = 1.8
        _Scroll ("Scroll Speed", Range(-3, 3)) = 0.8
        _EdgePower ("Angular Edge Power", Range(0.2, 8)) = 1.6
        _RimPower ("Outer Rim Power", Range(0.2, 8)) = 2.5
        _Streak ("Streak Density", Range(0, 80)) = 24
        _StreakStrength ("Streak Strength", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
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
            fixed4 _Color;
            fixed4 _TintColor;
            float _Strength;
            float _Scroll;
            float _EdgePower;
            float _RimPower;
            float _Streak;
            float _StreakStrength;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;

                // 注意：这里不能用 uv + Time 直接滚动。
                // 贴图是 Clamp 的，u 超过 1 后会一直采样到边缘（alpha = 0），
                // 表现就是"第一秒有、之后彻底看不见"。
                fixed4 maskA = tex2D(_MainTex, uv);
                fixed4 maskB = tex2D(_MainTex, saturate(uv * float2(1.35, 1.0)));

                // 两侧收口 + 外缘提亮
                float angular = pow(saturate(sin(uv.x * 3.14159265)), _EdgePower);
                float rim = pow(saturate(uv.y), _RimPower);

                // 用沿角度方向流动的波来表现能量流动，不依赖 UV 偏移
                float wave = 0.65 + 0.35 * sin(uv.x * 12.0 - _Time.y * _Scroll * 8.0);

                // 环向条纹
                float streak = 1.0 - _StreakStrength
                             + _StreakStrength * (0.5 + 0.5 * sin(uv.y * _Streak + _Time.y * 6.0));

                float energy = (maskA.a * wave + maskB.a * 0.4) * angular * rim * streak;

                fixed3 col = _Color.rgb * energy * _Strength;
                col *= _TintColor.rgb * _TintColor.a;

                return fixed4(col, 1);
            }
            ENDCG
        }
    }

    Fallback Off
}
