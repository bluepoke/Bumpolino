// Grass, sand, asphalt and paving, and on request rock and snow. The textures are laid on the world from above, so that
// meshes need no texture coordinates. They only bring structure, the colours come from the material. Procedural noise hides
// that the textures repeat and makes lighter and darker patches that can still be seen from high above. An unpaved road
// runs out softly into the land that was drawn before, and wheels can have worn it.
Shader "Bumpolino/Ground"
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
        _ShineInRain("How much it shines in the rain", Range(0, 1)) = 0.2
        _Rocks("How much bare Rock, first where it is steep", Range(0, 1)) = 0
        _RockColor("Colour of the Rock", Color) = (0.5, 0.48, 0.45, 1)
        _SnowFrom("Snow from this Height on (m)", Float) = 1000
        _SnowColor("Colour of the Snow", Color) = (0.84, 0.88, 0.93, 1)
        _SoftEdge("Width of soft Edges (m), 0 for none. Needs blending", Float) = 0
        _WornByWheels("How worn by Wheels a Road is", Range(0, 1)) = 0
        _BetweenWheels("Tint where no Wheels roll", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.BlendMode)] _SourceBlend("Blending of the Ground", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _TargetBlend("Blending of what is below", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "SimpleLit" }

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
            half _ShineInRain;
            half _Rocks;
            half4 _RockColor;
            float _SnowFrom;
            half4 _SnowColor;
            float _SoftEdge;
            half _WornByWheels;
            half4 _BetweenWheels;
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
            Blend [_SourceBlend] [_TargetBlend]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex RoadVertex
            #pragma fragment Fragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #include "GroundSurface.hlsl"

            struct RoadAttributes
            {
                Attributes ground;
                // m to the left and to the right edge
                float2 toEdges : TEXCOORD0;
            };

            struct RoadVaryings
            {
                Varyings ground;
                float2 toEdges : TEXCOORD2;
            };

            RoadVaryings RoadVertex(RoadAttributes input)
            {
                RoadVaryings output;
                output.ground = Vertex(input.ground);
                output.toEdges = input.toEdges;
                return output;
            }

            // Frayed, with a few stones lying apart.
            half Opacity(float metresToEdge, float2 place)
            {
                half share = saturate(metresToEdge / _SoftEdge);
                half fray = 0.6 * FractalNoise(place / 2.3 + 3.1) + 0.4 * Noise(place * 5) - 0.5;
                return smoothstep(0.2, 0.8, share + fray * 5 * share * (1 - share));
            }

            // Two lanes, worn by the wheels on either side, and tufts of grass where nobody drives.
            half3 Worn(float2 toEdges, float2 place)
            {
                // The Pit Lane has no such middle. Its open edge is 1000 m away.
                if (max(toEdges.x, toEdges.y) > 100) return 1;
                float wander = 0.9 * (FractalNoise(place / 9) - 0.5);
                float beside = abs(toEdges.y - toEdges.x) / 2 + wander;
                half worn = smoothstep(0.75, 0.25, abs(abs(beside - 3) - 1.25));
                half tufts = smoothstep(0.42, 0.62, Noise(place * 1.7) * 0.6 + Noise(place * 5) * 0.4);
                half middle = smoothstep(1.1, 0.3, beside) + 0.7 * smoothstep(0.7, 0.2, abs(beside - 3));
                return lerp(1, lerp(1 - 0.24 * worn, _BetweenWheels.rgb, saturate(middle * tufts)), _WornByWheels);
            }

            half4 Fragment(RoadVaryings input) : SV_Target
            {
                half opacity = _SoftEdge > 0 ? Opacity(min(input.toEdges.x, input.toEdges.y), input.ground.positionWS.xz) : 1;
                half3 colour = LitGround(input.ground);
                if (_WornByWheels > 0) colour *= Worn(input.toEdges, input.ground.positionWS.xz);
                return half4(colour, opacity);
            }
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

            half4 Fragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            float4 Vertex(Attributes input) : SV_POSITION { return TransformObjectToHClip(input.positionOS.xyz); }

            half Fragment(float4 position : SV_POSITION) : SV_Target { return position.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target { return half4(NormalizeNormalPerPixel(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
