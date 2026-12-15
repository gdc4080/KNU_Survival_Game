Shader "MainStage/Foundry Sky"
{
    Properties { _Exposure ("Brightness", Range(0, 2)) = 1 }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Exposure;
            struct Varyings { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.ray = vertex.xyz;
                return o;
            }

            float hashCell(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float cloudNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hashCell(i),hashCell(i+float2(1,0)),f.x),
                            lerp(hashCell(i+float2(0,1)),hashCell(i+1),f.x),f.y);
            }
            float clouds(float2 p)
            {
                float sum = 0, weight = .51;
                [unroll] for(int i=0; i<6; i++)
                {
                    sum += cloudNoise(p)*weight;
                    p = mul(float2x2(1.64,-1.23,1.23,1.64),p) + 13.2;
                    weight *= .5;
                }
                return sum;
            }
            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.ray);
                float h = saturate(d.y);
                // Project both cloud decks from the same direction across all six faces.
                float2 p = d.xz * float2(1.45,2.1) / (h + .14);
                float drift = _Time.y * .005;
                float high = clouds(p*.72 + drift);
                float low = clouds(p*1.55 + high*.85 + float2(drift*2.1,7.4));
                float cover = smoothstep(.25,.76,high*.42 + low*.58);
                float light = pow(saturate(dot(d,normalize(float3(-.65,.33,.7)))),6);
                float3 sky = lerp(float3(.51,.54,.53),float3(.125,.155,.18),cover);
                sky += float3(.18,.135,.075)*light*(1-cover);
                sky *= 1-.24*h;
                sky = lerp(float3(.42,.395,.33),sky,smoothstep(.025,.32,h));
                #ifndef UNITY_COLORSPACE_GAMMA
                    sky = GammaToLinearSpace(sky);
                #endif
                return half4(lerp(unity_FogColor.rgb,sky*_Exposure,smoothstep(0,.13,h)),1);
            }
            ENDCG
        }
    }
}