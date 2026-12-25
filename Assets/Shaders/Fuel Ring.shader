// A dark ring with an edge, filled with one colour as far round as there is fuel.
Shader "Bumpolino/Fuel Ring"
{
    Properties
    {
        [MainColor] _BaseColor("Colour of the fuel", Color) = (0.43, 0.84, 0.38, 1)
        _EmptyColor("Colour without fuel", Color) = (0.08, 0.1, 0.14, 0.75)
        _Fuel("Share of the tank that is full", Range(0, 1)) = 1
        _Edge("Share of the width on each side", Range(0, 0.5)) = 0.17
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-5" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EmptyColor;
                float _Fuel;
                float _Edge;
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
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 soft = fwidth(input.uv) + 0.0001;
                float fromMiddle = abs(input.uv.y - 0.5);
                half isInside = 1 - smoothstep(0.5 - _Edge - soft.y, 0.5 - _Edge, fromMiddle);
                half isFull = saturate((_Fuel - input.uv.x) / soft.x + 0.5);
                half4 colour = lerp(_EmptyColor, _BaseColor, isInside * isFull);
                colour.a *= 1 - smoothstep(0.5 - soft.y, 0.5, fromMiddle);
                return colour;
            }
            ENDHLSL
        }
    }
}
