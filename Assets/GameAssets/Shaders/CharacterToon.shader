Shader "ZombieSurvival/CharacterToon"
{
    // 3D 人物用的卡通着色：固定光照方向 + 三档明暗（偏像素风格），支持贴图（脸）和镂空。
    // 深度被压缩到很薄的一层，这样 3D 人物可以和 2D 精灵按 Y 坐标正确前后排序。
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _Flash ("Flash", Range(0,1)) = 0
        _BaseZ ("Base Z", Float) = 0
        _Darken ("Darken", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "IgnoreProjector"="True" }
        ZWrite On
        ZTest LEqual
        Cull Off
        Blend Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _Flash;
            float _BaseZ;
            float _Darken;
            float4 _CharAmbient;   // 全局：昼夜环境光（w = 0 时视为白色）

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 n : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                float4 wp = mul(unity_ObjectToWorld, v.vertex);
                // isometric world: real 3D depth (no flattening)
                o.pos = mul(UNITY_MATRIX_VP, wp);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.uv = v.texcoord.xy;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                clip(tex.a - 0.5);
                float3 L = normalize(float3(-0.35, -0.45, -0.82));
                float d = saturate(dot(normalize(i.n), L));
                float band = d > 0.6 ? 1.0 : (d > 0.25 ? 0.84 : (d > 0.05 ? 0.7 : 0.6));
                float3 amb = _CharAmbient.w > 0 ? _CharAmbient.rgb : float3(1,1,1);
                fixed3 c = tex.rgb * _Color.rgb * band * amb * (1 - _Darken * 0.35);
                c = lerp(c, fixed3(1, 0.3, 0.25), _Flash);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
