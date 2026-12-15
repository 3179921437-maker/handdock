Shader "MolViz/Glow"
{
    // 加色混合的发光小球：用于"口袋能量云"和"撞击火花"。
    // 不写深度是为了让一堆点自然叠加成体积感；关掉剔除是因为点云内部也会被看到。
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _Intensity ("Intensity", Float) = 1.2
        _SoftPower ("Soft Edge", Float) = 2.6
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode"="Always" }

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
                float4 pos   : SV_POSITION;
                float3 nWS   : TEXCOORD0;
                float3 posWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
            UNITY_INSTANCING_BUFFER_END(Props)

            float _Intensity;
            float _SoftPower;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.nWS = UnityObjectToWorldNormal(normalize(v.normal));
                o.posWS = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 col = UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb;

                // 球心正对相机最亮、边缘衰减到 0 —— 读起来是一颗柔软的光点，
                // 而不是一个带硬边的几何球。
                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.posWS);
                float ndv = saturate(dot(normalize(i.nWS), V));
                float a = pow(ndv, _SoftPower);

                return fixed4(col * a * _Intensity, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}