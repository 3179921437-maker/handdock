Shader "MolViz/BackdropGradient"
{
    // 背景幕布：一块大面片，竖直渐变 + 中心柔光。
    // 纯色背景（SolidColor）在 3D 里是最"假"的一种，因为它完全没有空气感；
    // 换成暗部偏冷的渐变，再在口袋方向补一点微弱的光晕，画面立刻有纵深。
    Properties
    {
        _Top ("Top Color", Color) = (0.020, 0.028, 0.050, 1)
        _Bottom ("Bottom Color", Color) = (0.055, 0.070, 0.105, 1)
        _GlowColor ("Glow Color", Color) = (0.10, 0.18, 0.32, 1)
        _GlowCenter ("Glow Center (uv)", Vector) = (0.5, 0.55, 0, 0)
        _GlowRadius ("Glow Radius", Float) = 0.62
        _GlowStrength ("Glow Strength", Float) = 0.55
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Background" }
        Cull Off
        ZWrite Off
        ZTest Always        // 永远画在最底，不参与深度

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            float4 _Top, _Bottom, _GlowColor;
            float4 _GlowCenter;
            float _GlowRadius, _GlowStrength;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // 竖直渐变，用 smoothstep 让中段过渡更长，避免明显的分界
                float t = smoothstep(0.0, 1.0, i.uv.y);
                float3 c = lerp(_Bottom.rgb, _Top.rgb, t);

                // 中心柔光：口袋大致在画面中心，给一点"光从那里出来"的感觉
                float2 d = (i.uv - _GlowCenter.xy);
                d.x *= 1.15;                       // 略扁，贴合 16:9
                float r = length(d) / max(_GlowRadius, 0.001);
                float g = pow(saturate(1.0 - r), 2.4) * _GlowStrength;
                c += _GlowColor.rgb * g;

                // 轻微抖动，消除大面积渐变在 8bit 下的色带
                float n = frac(sin(dot(i.uv * 1024.0, float2(12.9898, 78.233))) * 43758.5453);
                c += (n - 0.5) / 255.0;

                return fixed4(c, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
