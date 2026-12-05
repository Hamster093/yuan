Shader "Hidden/SimpleBloom"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _Threshold ("Threshold", Float) = 0.9
        _BlurSize ("Blur Size", Float) = 1.5
        _Intensity ("Intensity", Float) = 0.8
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass // 0: prefilter
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _Threshold;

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

            float4 frag(v2f i) : SV_Target
            {
                float4 color = tex2D(_MainTex, i.uv);
                float brightness = max(color.r, max(color.g, color.b));
                float soft = smoothstep(_Threshold, _Threshold + 0.25, brightness);
                return color * soft;
            }
            ENDCG
        }

        Pass // 1: horizontal blur
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BlurSize;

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
                o.uv = v.uv;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 stepUV = float2(_MainTex_TexelSize.x * _BlurSize, 0.0);

                float4 sum = tex2D(_MainTex, i.uv) * 0.227027;
                sum += tex2D(_MainTex, i.uv + stepUV * 1.0) * 0.1945946;
                sum += tex2D(_MainTex, i.uv - stepUV * 1.0) * 0.1945946;
                sum += tex2D(_MainTex, i.uv + stepUV * 2.0) * 0.1216216;
                sum += tex2D(_MainTex, i.uv - stepUV * 2.0) * 0.1216216;
                sum += tex2D(_MainTex, i.uv + stepUV * 3.0) * 0.054054;
                sum += tex2D(_MainTex, i.uv - stepUV * 3.0) * 0.054054;
                sum += tex2D(_MainTex, i.uv + stepUV * 4.0) * 0.016216;
                sum += tex2D(_MainTex, i.uv - stepUV * 4.0) * 0.016216;

                return sum;
            }
            ENDCG
        }

        Pass // 2: vertical blur
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BlurSize;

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
                o.uv = v.uv;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 stepUV = float2(0.0, _MainTex_TexelSize.y * _BlurSize);

                float4 sum = tex2D(_MainTex, i.uv) * 0.227027;
                sum += tex2D(_MainTex, i.uv + stepUV * 1.0) * 0.1945946;
                sum += tex2D(_MainTex, i.uv - stepUV * 1.0) * 0.1945946;
                sum += tex2D(_MainTex, i.uv + stepUV * 2.0) * 0.1216216;
                sum += tex2D(_MainTex, i.uv - stepUV * 2.0) * 0.1216216;
                sum += tex2D(_MainTex, i.uv + stepUV * 3.0) * 0.054054;
                sum += tex2D(_MainTex, i.uv - stepUV * 3.0) * 0.054054;
                sum += tex2D(_MainTex, i.uv + stepUV * 4.0) * 0.016216;
                sum += tex2D(_MainTex, i.uv - stepUV * 4.0) * 0.016216;

                return sum;
            }
            ENDCG
        }

        Pass // 3: composite
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _BloomTex;
            float _Intensity;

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
                o.uv = v.uv;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 source = tex2D(_MainTex, i.uv);
                float3 bloom = tex2D(_BloomTex, i.uv).rgb * _Intensity;
                return float4(source.rgb + bloom, source.a);
            }
            ENDCG
        }
    }

    Fallback Off
}
