Shader "Stage01/RouteHint"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Age, _Fade;
            struct Varyings { float4 position : SV_POSITION; float2 route : TEXCOORD0; };
            Varyings vert(float4 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(position);
                o.route = uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float pulse = pow(saturate(.5 + .5 * cos(6.28318 * (i.route.x / 5.75 - _Age * 1.55))), 3);
                float arrival = saturate((_Age * 28 - i.route.x) * 1.5);
                return half4(1, .65 + .28 * pulse, .18 + .47 * pulse, (.32 + .62 * pulse) * arrival * i.route.y * _Fade);
            }
            ENDHLSL
        }
    }
}
