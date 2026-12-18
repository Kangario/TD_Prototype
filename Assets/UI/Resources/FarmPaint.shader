Shader "Game/FarmPaint"
{
    Properties { _Tint ("Placement tint", Color) = (1,1,1,0) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _Tint;
            struct Input { float4 vertex : POSITION; float3 normal : NORMAL; half4 color : COLOR; };
            struct Output { float4 pos : SV_POSITION; half3 color : COLOR; };
            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                half shade = .56 + .44 * dot(UnityObjectToWorldNormal(v.normal), normalize(float3(-.35,1,-.6)));
                o.color = lerp(v.color.rgb, _Tint.rgb, _Tint.a) * shade;
                return o;
            }
            half4 frag(Output i) : SV_Target { return half4(i.color, 1); }
            ENDCG
        }
    }
}
