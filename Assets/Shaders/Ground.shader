// Grass, asphalt and paving. The textures are laid on the world from above, so that meshes need no texture coordinates.
// They only bring structure, the colours come from the material. Procedural noise hides that the textures repeat
// and makes lighter and darker patches that can still be seen from high above.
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

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            float Hash(float2 cell)
            {
                float3 p = frac(float3(cell.xyx) * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            // Smooth random values between 0 and 1, one per unit.
            float Noise(float2 place)
            {
                float2 cell = floor(place);
                float2 share = place - cell;
                share = share * share * share * (share * (share * 6 - 15) + 10);
                return lerp(
                    lerp(Hash(cell), Hash(cell + float2(1, 0)), share.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), share.x), share.y);
            }

            // Large shapes with ever smaller ones on top. Turned each time, so that no grid shows.
            float FractalNoise(float2 place)
            {
                const float2x2 turn = float2x2(0.8, 0.6, -0.6, 0.8);
                float sum = 0;
                float weight = 0.5;
                for (int i = 0; i < 5; i++)
                {
                    sum += weight * Noise(place);
                    place = mul(turn, place) * 2.03 + 17.1;
                    weight *= 0.5;
                }
                return sum / 0.96875;
            }

            // The texture around its own average, so that it brings structure but no colour of its own.
            half3 Structure(float2 uv)
            {
                half3 average = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, 0.5, 16).rgb;
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb / max(average, 0.01);
            }

            half2 Bump(float2 uv)
            {
                return UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv)).xy;
            }

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);

                // From the side that the surface faces most, so that walls are not smeared.
                half3 facing = abs(normal);
                bool isWall = max(facing.x, facing.z) > facing.y;
                float2 place = !isWall ? input.positionWS.xz : facing.x > facing.z ? input.positionWS.zy : input.positionWS.xy;

                // The same texture a second time, turned and in another size. Noise decides where which one shows.
                // Not for a pattern such as paving, which lies in rows.
                float2 uv = place / _TextureSize;
                float2 otherUv = mul(float2x2(0.36, 0.93, -0.93, 0.36), uv) * 0.73 + 0.37;
                half mix = _Mixing * smoothstep(0.35, 0.65, FractalNoise(place / (_TextureSize * 0.8)));
                half3 structure = lerp(Structure(uv), Structure(otherUv), mix);

                // And a third time far larger, because from high above the fine structure melts into one colour.
                structure *= lerp(1, Structure(otherUv * 0.17), 0.6 * _Mixing);

                half patches = FractalNoise(place / _PatchSize + 5.3);
                half3 colour = lerp(_BaseColor.rgb, _PatchColor.rgb, smoothstep(0.3, 0.7, patches) * _PatchStrength);
                colour *= lerp(1, structure, _TextureStrength);

                if (!isWall)
                {
                    half2 bump = lerp(Bump(uv), Bump(otherUv), mix) * _BumpStrength;
                    normal = normalize(normal + half3(bump.x, 0, bump.y));
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normal;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.bakedGI = SampleSH(normal);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = 1;

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = saturate(colour);
                surface.smoothness = _Smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.normalTS = half3(0, 0, 1);
                return half4(UniversalFragmentBlinnPhong(inputData, surface).rgb, 1);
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
