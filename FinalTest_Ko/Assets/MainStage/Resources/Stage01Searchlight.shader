Shader "Stage01/Searchlight"
{
    Properties { _Length ("Visible distance", Float) = 8
        _Stops ("Light-space occlusion", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Front ZTest Always ZWrite Off Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float _Length;
            static const float spread = .44523;
            sampler2D _Stops;
            float4 _Stops_TexelSize;
            float StopDistance(float3 p)
            {
                float2 uv = .5 + .5 * p.xy / max(.055, .055 + p.z * spread);
                uv = uv * (1 - _Stops_TexelSize.xy) + .5 * _Stops_TexelSize.xy;
                return tex2Dlod(_Stops, float4(uv,0,0)).r * _Length;
            }

            // tan(24 degrees), matching the spotlight half-angle.

            struct Varyings { float4 position : SV_POSITION; float3 local : TEXCOORD0; };
            Varyings vert(float3 vertex : POSITION)
            {
                Varyings o;
                float z = (vertex.z + .5) * _Length;
                o.local = float3(vertex.xy * (2 * (.055 + z * spread)), z);
                o.position = TransformObjectToHClip(o.local);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 eye = TransformWorldToObject(GetCameraPositionWS());
                float2 screenUV = GetNormalizedScreenSpaceUV(i.position);
                float rawDepth = SampleSceneDepth(screenUV);
                #if !UNITY_REVERSED_Z
                    rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, rawDepth);
                #endif
                float3 surface = TransformWorldToObject(ComputeWorldSpacePosition(screenUV, rawDepth, UNITY_MATRIX_I_VP));
                float surfaceDistance = distance(eye, surface);
                float3 toEye = eye - i.local;
                float entry = max(0, length(toEye) - _Length * 1.5);
                float exitDistance = min(length(toEye), surfaceDistance);
                float travel = max(0, exitDistance - entry);
                float3 stepVector = normalize(toEye) * (travel / 32);
                float3 p = eye - normalize(toEye) * exitDistance + .5 * stepVector;
                float density = 0;
                [unroll] for (int n=0; n<32; ++n, p+=stepVector)
                {
                    float radius = max(.055, .055 + p.z * spread);
                    float radial = length(p.xy) / radius;
                    float edge = 1 - smoothstep(.35, 1, radial);
                    float depth = saturate(p.z / max(.001, _Length));
                    density += (p.z >= 0 && p.z <= StopDistance(p)) ?
                        edge * (1 - smoothstep(.65, 1, depth)) / (1 + .4 * max(0,p.z)) : 0;
                }
                return half4(1,.87,.64, 1-exp(-density * travel * (.36/32)));
            }
            ENDHLSL
        }
    }
}
