Shader "MainStage/SlamWarning" {
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" }
  Pass {
   ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   float _Radius, _Charge, _HalfWidth;
   struct V { float4 pos:SV_POSITION; float2 ground:TEXCOORD0; };
   V vert(float4 p:POSITION) {
    V o; o.pos=UnityObjectToClipPos(p); o.ground=p.xz; return o;
   }
   half4 frag(V i):SV_Target {
    float d=_HalfWidth>0 ? i.ground.y : length(i.ground);
    float front=_Radius*saturate(_Charge*1.15);
    float rim=smoothstep(_Radius-.16,_Radius-.09,d);
    if (_HalfWidth>0) {
        rim=max(rim,smoothstep(_HalfWidth-.13,_HalfWidth-.05,abs(i.ground.x)));
        rim=max(rim,1-smoothstep(.04,.12,d));
        float arrow=abs(frac((d+.65*abs(i.ground.x))/2)-.5);
        rim=max(rim,.64*(1-smoothstep(.025,.06,arrow))*(1-smoothstep(.65,.75,abs(i.ground.x))));
    }
    float fill=1-smoothstep(front-.28,front,d);
    float ring=1-smoothstep(.035,.17,abs(d-front));
    float pulse=.5+.5*cos(_Charge*24);
    float opacity=.105+fill*(.16+.16*_Charge)+.12*pulse*_Charge;
    return half4(1,.025+.13*ring,.02,max(opacity,.88*max(rim,ring)));
   }
   ENDHLSL
  }
 }
}
