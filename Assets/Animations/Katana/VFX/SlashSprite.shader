// 刀光贴图用的加法精灵 shader（Built-in RP）
// 贴图本身已经是弧形，直接用四边形展示即可
Shader "Custom/SlashSprite"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Strength ("Strength", Range(0, 6)) = 1.6
        _Flow ("Flow Speed", Range(-3, 3)) = 0.5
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
            float _Strength;
            float _Flow;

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
                fixed4 tex = tex2D(_MainTex, i.uv);

                // 沿贴图横向做轻微的呼吸变化，避免完全静止
                float flow = 0.85 + 0.15 * sin(i.uv.x * 8.0 - _Time.y * _Flow * 6.0);

                fixed3 col = tex.rgb * _Color.rgb * _Color.a * _Strength * flow;
                // 用贴图 alpha 做强度遮罩，加法混合下直接输出
                return fixed4(col * tex.a, 1);
            }
            ENDCG
        }
    }

    Fallback Off
}
