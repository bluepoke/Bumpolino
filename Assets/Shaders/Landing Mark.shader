// Where a cannonball will land: a ring and in it the shadow of the ball, which grows until it fills the ring. The texture
// coordinates run from -1 to 1, the edge is at a distance of 1.
Shader "Bumpolino/Landing Mark"
{
    Properties
    {
        [MainColor] _BaseColor("Colour of the Ring", Color) = (0.93, 0.16, 0.1, 0.95)
        _Shadow("Colour of the Shadow", Color) = (0.04, 0.03, 0.05, 0.75)
        _Near("How near the ball is", Range(0, 1)) = 1
        _Strength("How much is to be seen", Range(0, 1)) = 1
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
                half4 _Shadow;
                half _Near;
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
                float distance = length(input.uv);
                float blur = fwidth(distance);
                half ring = smoothstep(0.8 - blur, 0.8, distance) * (1 - smoothstep(0.97 - blur, 0.97, distance));
                // The nearer the ball, the larger and sharper is its shadow.
                float edge = lerp(0.2, 0.8, _Near);
                half shadow = (1 - smoothstep(edge * lerp(0.4, 0.9, _Near), edge, distance)) * lerp(0.45, 1, _Near) * _Shadow.a;
                // The ring glows, so that the night leaves it as it is.
                half4 colour = lerp(half4(AtThisTime(_Shadow.rgb), shadow), _BaseColor, ring);
                return half4(colour.rgb, colour.a * _Strength);
            }
            ENDHLSL
        }
    }
}
