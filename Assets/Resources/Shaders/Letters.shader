// Letters that something in front of them hides, unlike those that Unity draws by itself. Only needed from close by, in the
// Highlights.
Shader "Bumpolino/Letters"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _MainTex("Letters", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+1" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            // They lie on something flat.
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 colour : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 colour : COLOR;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.colour = input.colour;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                return half4(input.colour.rgb, input.colour.a * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a);
            }
            ENDHLSL
        }
    }
}
