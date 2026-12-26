// What covers the road in an underpass or a tunnel: painted or raw, like the other surfaces, but it can turn transparent.
// Drawn after everything else that is transparent, so that this shows through too. Its shadow
// fades with it, so that it is not dark beneath.
Shader "Bumpolino/Roof"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap("Texture", 2D) = "white" {}
        [NoScaleOffset][Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        _TextureSize("Size of the Texture (m)", Float) = 2
        _TextureStrength("Strength of the Texture", Range(0, 1.5)) = 1
        _BumpStrength("Strength of the Normal Map", Range(0, 2)) = 1
        _Smoothness("Smoothness", Range(0, 1)) = 0
        _Highlight("Strength of the Highlight", Range(0, 1)) = 0
        _Opacity("Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+100" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "SimpleLit" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // The same for all passes, otherwise surfaces can be drawn with the values of another material.
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _TextureSize;
            half _TextureStrength;
            half _BumpStrength;
            half _Smoothness;
            half _Highlight;
            half _Opacity;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
        };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #include "TexturedSurface.hlsl"

            half4 Fragment(Varyings input) : SV_Target { return half4(LitColour(input), _Opacity); }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            float4 Vertex(Attributes input) : SV_POSITION
            {
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 light = normalize(_LightPosition - position);
                #else
                    float3 light = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, TransformObjectToWorldNormal(input.normalOS), light)));
            }

            half4 Fragment(float4 position : SV_POSITION) : SV_Target
            {
                // Leaves out a share of the points, which the soft shadow blurs.
                float2 cell = floor(fmod(position.xy, 4));
                float2 large = floor(cell / 2);
                float2 rest = cell - 2 * large;
                float order = 4 * (2 * abs(rest.x - rest.y) + rest.y) + 2 * abs(large.x - large.y) + large.y;
                clip(_Opacity - (order + 0.5) / 16);
                return 0;
            }
            ENDHLSL
        }
    }
}
