Shader "MainStage/SlamDust" {
 SubShader {
  Tags { "Queue"="Transparent+1" "RenderType"="Transparent" }
  Pass {
   ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct V { float4 pos:SV_POSITION; half4 tint:COLOR; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; };
   V vert(float4 p:POSITION, float3 normal:NORMAL, half4 color:COLOR) {
    V o; o.pos=UnityObjectToClipPos(p); o.world=mul(unity_ObjectToWorld,p).xyz;
    o.normal=UnityObjectToWorldNormal(normal); o.tint=color; return o;
   }
   half4 frag(V i):SV_Target {
    float3 n=normalize(i.normal);
    float edge=saturate(dot(n,normalize(_WorldSpaceCameraPos-i.world)));
    float3 q=i.world*10;
    float grain=.80+.20*sin(q.x+sin(q.y*2))*sin(q.z+q.y);
    return half4(i.tint.rgb*(.85+.23*n.y)*grain,i.tint.a*edge*edge*grain);
   }
   ENDHLSL
  }
 }
}
