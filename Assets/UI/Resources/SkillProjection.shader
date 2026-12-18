Shader "Game/SkillProjection"
{
    Properties { _Color ("Tint", Color) = (0.45,0.9,1,0.45) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Color;
            struct v2f { float4 pos : SV_POSITION; half shade : TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 n = UnityObjectToWorldNormal(v.normal);
                o.shade = 0.64 + 0.36 * dot(n, normalize(float3(0.4,1,0.3)));
                return o;
            }
            half4 frag(v2f i) : SV_Target { return half4(_Color.rgb * i.shade, _Color.a); }
            ENDCG
        }
    }
}
