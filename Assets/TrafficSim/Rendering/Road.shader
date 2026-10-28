Shader "TrafficSim/Road"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.16,0.18,0.19,1)
        _Marking ("Markings", Float) = 0
        _Tint ("Tint", Color) = (1,1,1,1)
        _Unlit ("Unlit controls", Float) = 0
        _LevelAnchorEnabled ("Use logical level", Float) = 0
        _LevelAnchorY ("Logical level", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseColor, _Tint;
        float _Marking, _Unlit, _LevelAnchorEnabled, _LevelAnchorY;
        CBUFFER_END
        float _TSLevelEnabled, _TSLevelHeight;
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float3 normal : TEXCOORD1; float3 positionWS : TEXCOORD2; };
            Varyings Vert(Attributes input)
            {
                Varyings output; output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normal = TransformObjectToWorldNormal(input.normalOS); output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.uv = input.uv; output.color = input.color; return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                if (_Marking > 0.5 && input.uv.x < 0.5 && frac(input.uv.y / 6) > 0.5) discard;
                float levelY = _LevelAnchorEnabled > 0.5 ? _LevelAnchorY : input.positionWS.y;
                if (_TSLevelEnabled > 0.5) clip(_TSLevelHeight + 1.5 - levelY);
                float3 surfaceColor = _BaseColor.rgb * input.color.rgb * _Tint.rgb;
                if (_TSLevelEnabled > 0.5 && levelY < _TSLevelHeight - 1.5) surfaceColor *= 0.42;
                if (_Unlit > 0.5) return half4(surfaceColor, 1);
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float3 illumination = 0.38 + light.color * (0.62 * saturate(dot(normalize(input.normal), light.direction)) * light.shadowAttenuation);
                return half4(surfaceColor * illumination, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float height : TEXCOORD1; };
            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 direction = _LightDirection;
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                direction = normalize(_LightPosition - positionWS);
                #endif
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, direction)));
                output.uv = input.uv; output.height = positionWS.y; return output;
            }
            half4 ShadowFrag(Varyings input) : SV_Target
            {
                if (_Marking > 0.5 && input.uv.x < 0.5 && frac(input.uv.y / 6) > 0.5) discard;
                if (_TSLevelEnabled > 0.5) clip(_TSLevelHeight + 1.5 - input.height);
                return 0;
            }
            ENDHLSL
        }
    }
}
