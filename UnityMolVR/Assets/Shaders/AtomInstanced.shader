Shader "MolViz/AtomInstanced"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _LightDir ("Light Direction (world)", Vector) = (0.4, 0.7, -0.55, 0)
        _Ambient ("Ambient", Color) = (0.16, 0.17, 0.21, 1)
        _RimPower ("Rim Power", Float) = 2.5
        _RimStrength ("Rim Strength", Float) = 0.35
        _ClipOn ("Clip Enabled", Float) = 0
        _ClipPlane ("Clip Plane (world n.xyz, d)", Vector) = (0,0,0,0)
        _Alpha ("Alpha", Float) = 1
        _FocusOn ("Focus Enabled", Float) = 0
        _FocusCenter ("Focus Center (world)", Vector) = (0,0,0,0)
        _FocusRadius ("Focus Radius (A)", Float) = 16
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Tags { "LightMode"="Always" }
            Cull Off      // 剖面切开后会看到球的内壁，必须双面
            ZWrite On

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos    : SV_POSITION;
                float3 nWS    : TEXCOORD0;
                float3 posWS  : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Glow)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Reveal)
            UNITY_INSTANCING_BUFFER_END(Props)

            // 入场动画的全局时间线（由 DockingDemo 每帧写入；_RevealOn=0 时完全关闭）
            float _RevealOn;
            float _RevealTime;

            float4 _LightDir;
            float4 _Ambient;
            float _RimPower;
            float _RimStrength;
            float _ClipOn;
            float4 _ClipPlane;
            float _Alpha;
            float _FocusOn;
            float4 _FocusCenter;
            float _FocusRadius;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);

                float3 n = normalize(v.normal);
                // 球是均匀缩放的，法线可直接用（非均匀缩放时需 mul((float3x3)unity_WorldToObject, n) 的逆转置）
                o.nWS = UnityObjectToWorldNormal(n);
                o.posWS = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);

                // 入场：每个原子按自己的延迟从 0 弹到 1（OutBack 略微过冲）。
                // 默认 _RevealOn=0 → 缩放恒为 1，编辑模式/自检看到的还是最终尺寸。
                if (_RevealOn > 0.5)
                {
                    float rv = UNITY_ACCESS_INSTANCED_PROP(Props, _Reveal).x;
                    float tt = saturate((_RevealTime - rv) / 0.38);
                    float uu = tt - 1.0;
                    float s = 1.0 + 2.70158 * uu * uu * uu + 1.70158 * uu * uu;
                    v.vertex.xyz *= s;
                    o.pos = UnityObjectToClipPos(v.vertex);
                }
                return o;
            }

            fixed4 frag(v2f i, fixed vface : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);

                float3 baseCol = UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb;
                // 逐原子自发光：能量上色走这一路，所以原子仍然是碳灰/氮蓝/氧红，
                // 只是"好接触"的原子会透出绿光，而不是整颗被换成绿色。
                float3 glow = UNITY_ACCESS_INSTANCED_PROP(Props, _Glow).rgb;

                // 背面 = 剖面切开的球内壁。按"实心材质的截面"处理：
                // 翻转法线、去掉边缘光、压暗并偏冷，读起来像被刀切开的实体，
                // 而不是空心的塑料球。
                float backFace = vface < 0 ? 1.0 : 0.0;
                float3 n = normalize(i.nWS) * (backFace > 0.5 ? -1.0 : 1.0);
                baseCol = lerp(baseCol, baseCol * 0.55 + float3(0.10, 0.12, 0.16), backFace);
                float3 L = normalize(_LightDir.xyz);

                // 半兰伯特：背光面也不会全黑，分子内部结构仍然可读
                float ndl = dot(n, L);
                float diff = saturate(ndl * 0.5 + 0.5);
                diff = diff * diff;          // 提高对比，球的立体感更强

                // 环境光按法线朝上程度加权，模拟天光
                float up = saturate(n.y * 0.5 + 0.5);
                float3 ambient = _Ambient.rgb * lerp(0.75, 1.45, up);

                // 边缘光：让密集原子堆里单个原子的轮廓可辨
                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.posWS);
                float rim = pow(1.0 - saturate(dot(n, V)), _RimPower) * _RimStrength * (1.0 - backFace);

                // 漫反射峰值压到 ~0.62，保证亮面仍是本色而不是被削顶成白色
                float3 c = baseCol * (ambient + diff * 0.62) + rim * float3(0.35, 0.42, 0.58);

                // 剖面：丢掉平面法线正侧的原子，让相机这一半的蛋白壁消失，
                // 露出结合口袋内部。蛋白单独开，配体不开。
                // 口袋聚焦：远离结合位点的原子直接丢掉，只留口袋内壁。
                // 否则整个蛋白外壳的原子会把口袋埋掉，看上去就是一团灰球。
                if (_FocusOn > 0.5)
                {
                    if (distance(i.posWS, _FocusCenter.xyz) > _FocusRadius) discard;
                }

                if (_ClipOn > 0.5)
                {
                    if (dot(i.posWS, _ClipPlane.xyz) + _ClipPlane.w > 0) discard;
                }

                c += glow;
                return fixed4(c, _Alpha);
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
