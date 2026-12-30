// A round spot on the ground: the soft shadow below something in the air, or with a ragged edge what is left of a tomato. The
// texture coordinates run from -1 to 1, the edge is at a distance of 1.
Shader "Bumpolino/Spot"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (0, 0, 0, 1)
        _InnerColor("Colour in the Middle", Color) = (0, 0, 0, 1)
        _InnerShare("Share of it that has the colour in the middle", Range(0.35, 1)) = 0.6
        _Softness("Share of it that fades towards the edge", Range(0.02, 1)) = 0.6
        _Raggedness("How ragged its edge is", Range(0, 1)) = 0
        _Seeds("Number of Seeds in it", Range(0, 1)) = 0
        _Spread("How far it has spread", Range(0, 1)) = 1
        _Strength("How much is left of it", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }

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
                half4 _InnerColor;
                half _InnerShare;
                half _Softness;
                half _Raggedness;
                half _Seeds;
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
                float angle = atan2(input.uv.y, input.uv.x);
                float distance = length(input.uv);
                // Splashes of different lengths all around.
                float splashes = pow(saturate(0.5 + 0.5 * sin(9 * angle + 2 * sin(2 * angle))), 3) * (0.7 + 0.3 * sin(4 * angle + 1));
                float edge = max(1e-3, (1 - _Raggedness * 0.42 * (1 - splashes)) * _Spread);
                half inside = 1 - smoothstep(edge * (1 - _Softness), edge, distance);
                half3 colour = lerp(_InnerColor.rgb, _BaseColor.rgb, smoothstep(_InnerShare - 0.35, _InnerShare, distance / edge));
                float2 cell = input.uv * 4.5;
                float2 offset = frac(cell) - 0.5 + 0.25 * sin(floor(cell).yx * 5.3 + 1);
                colour = lerp(colour, half3(1, 0.85, 0.45), _Seeds * (1 - smoothstep(0.1, 0.16, length(offset * float2(1, 1.6)))) * step(distance, edge * 0.55));
                return half4(AtThisTime(colour), _BaseColor.a * inside * _Strength);
            }
            ENDHLSL
        }
    }
}
