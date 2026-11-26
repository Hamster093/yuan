// 刀身拖尾用的加法材质（Built-in RP）
// uv.x = 时间轴（旧→新）, uv.y = 沿刀身（根→尖）
Shader "Custom/SwordTrailRibbon"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Strength ("Strength", Range(0, 6)) = 1.6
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
            fixed4 _Color;
            float _Strength;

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
                fixed4 tex = tex2D(_MainTex, i.uv);

                // 贴图（内向渐隐）× 顶点色（随时间衰减）× 材质色
                float alpha = tex.a * i.color.a * _Color.a;

                fixed3 col = tex.rgb * _Color.rgb * i.color.rgb * _Strength;

                // 加法混合：把 alpha 烘进颜色，输出即亮度
                return fixed4(col * alpha, 1);
            }
            ENDCG
        }
    }

    Fallback Off
}
