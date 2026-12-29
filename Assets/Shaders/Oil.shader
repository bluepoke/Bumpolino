// A film of oil on the ground with a wavy edge and the colours of the rainbow. The texture coordinates run from
// -1 to 1, the edge is at a distance of 1.
Shader "Bumpolino/Oil"
{
    Properties
    {
        [MainColor] _BaseColor("Colour of the Oil", Color) = (0.03, 0.025, 0.05, 0.93)
        _Shimmer("Strength of the Rainbow", Range(0, 1)) = 0.45
        _Spread("How far it has spread", Range(0, 1)) = 1
        _Strength("How much is left of it", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-11" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Night.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Shimmer;
                half _Spread;
                half _Strength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float angle = atan2(input.uv.y, input.uv.x);
                float edge = (0.86 + 0.08 * sin(3 * angle + 1) + 0.05 * sin(7 * angle)) * _Spread;
                float distance = length(input.uv);
                half inside = 1 - smoothstep(edge - 0.05, edge, distance);

                float bands = distance * 7 + 1.3 * sin(input.uv.x * 5 + 1) + 1.1 * sin(input.uv.y * 6 - input.uv.x * 2);
                half3 rainbow = 0.5 + 0.5 * cos(bands + float3(0, 2.1, 4.2));
                float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                half glint = pow(saturate(0.5 + 0.5 * sin(bands * 0.6 + view.x * 4)), 6);
                half3 colour = _BaseColor.rgb + rainbow * _Shimmer * glint + 0.02;
                return half4(AtThisTime(colour), _BaseColor.a * inside * _Strength);
            }
            ENDHLSL
        }
    }
}
