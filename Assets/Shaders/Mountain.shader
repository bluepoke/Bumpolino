// The land above a tunnel. Looks like the rest of the ground, but turns transparent together with the Roof beneath it.
// Its shadow fades with it.
Shader "Bumpolino/Mountain"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap("Texture", 2D) = "white" {}
        [NoScaleOffset][Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        _PatchColor("Colour of the Patches", Color) = (1, 1, 1, 1)
        _TextureSize("Size of the Texture (m)", Float) = 5
        _TextureStrength("Strength of the Texture", Range(0, 1.5)) = 1
        _BumpStrength("Strength of the Normal Map", Range(0, 2)) = 1
        _PatchSize("Size of the Patches (m)", Float) = 20
        _PatchStrength("Strength of the Patches", Range(0, 1)) = 0.6
        _Mixing("Mixing with Copies in other Sizes and Directions", Range(0, 1)) = 1
        _Smoothness("Smoothness", Range(0, 1)) = 0
        _Rocks("How much bare Rock, first where it is steep", Range(0, 1)) = 0
        _RockColor("Colour of the Rock", Color) = (0.5, 0.48, 0.45, 1)
        _SnowFrom("Snow from this Height on (m)", Float) = 1000
        _Opacity("Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+101" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "SimpleLit" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // The same for all passes, otherwise surfaces can be drawn with the values of another material.
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _PatchColor;
            float _TextureSize;
            half _TextureStrength;
            half _BumpStrength;
            float _PatchSize;
            half _PatchStrength;
            half _Mixing;
            half _Smoothness;
            half _Rocks;
            half4 _RockColor;
            float _SnowFrom;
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

            #include "GroundSurface.hlsl"

            half4 Fragment(Varyings input) : SV_Target { return half4(LitGround(input), _Opacity); }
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
