Shader "TrafficSim/Viewport Grid"
{
    Properties { _Spacing ("Grid spacing", Float) = 10 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Spacing, _ShowGrid, _MetresPerPixel;
            float4 _GridOffset, _Area, _Cursor, _Selection;
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 localXZ : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.localXZ = input.positionOS.xz;
                return output;
            }
            float Grid(float2 position, float spacing)
            {
                float2 p = position / spacing;
                float2 d = abs(frac(p + 0.5) - 0.5) / max(fwidth(p), 0.000001);
                return 1 - saturate(min(d.x, d.y));
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.localXZ;
                float2 grid = p + _GridOffset.xy;
                float minor = Grid(grid, _Spacing) * 0.28 * _ShowGrid;
                float major = Grid(grid, _Spacing * 10) * 0.55 * _ShowGrid;
                float2 edge = min(abs(p - _Area.xy), abs(p - _Area.zw));
                float border = 1 - saturate(min(edge.x / max(fwidth(p.x), 0.001), edge.y / max(fwidth(p.y), 0.001)) * 0.5);
                float cursor = (1 - smoothstep(1, 2.5, abs(length(p - _Cursor.xy) / _MetresPerPixel - 7))) * _Cursor.z;
                float selection = (1 - smoothstep(1, 2.5, abs(length(p - _Selection.xy) / _MetresPerPixel - 11))) * _Selection.z;
                float alpha = max(max(minor, major), max(border, max(cursor, selection)));
                float3 color = float3(0.67, 0.76, 0.74);
                color = lerp(color, float3(0.28, 0.78, 1), max(border, selection));
                color = lerp(color, float3(1, 0.8, 0.25), cursor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
