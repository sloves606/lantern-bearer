Shader "Game/Night"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Lights[8];
            float _LightCount;
            float _Aspect;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.vertex.xy + 0.5;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float a = 1.0;
                for (int k = 0; k < 8; k++)
                {
                    if (k >= _LightCount) break;
                    float2 d = float2((i.uv.x - _Lights[k].x) * _Aspect, i.uv.y - _Lights[k].y);
                    a *= smoothstep(0.32 * _Lights[k].z, _Lights[k].z, length(d));
                }
                return fixed4(0.010, 0.026, 0.052, a * 0.865);
            }
            ENDCG
        }
    }
}
