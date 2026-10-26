Shader "TrafficSim/Road"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.16,0.18,0.19,1)
        _Marking ("Markings", Float) = 0
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _Tint;
            float _Marking;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float3 normal : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings output; output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normal = TransformObjectToWorldNormal(input.normalOS); output.uv = input.uv; output.color = input.color; return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                if (_Marking > 0.5 && input.uv.x < 0.5 && frac(input.uv.y / 6) > 0.5) discard;
                float light = _Marking > 0.5 ? 1 : 0.7 + 0.3 * abs(normalize(input.normal).y);
                return half4(_BaseColor.rgb * input.color.rgb * _Tint.rgb * light, 1);
            }
            ENDHLSL
        }
    }
}
