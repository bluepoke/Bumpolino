// Paint, chrome and glass of the Vehicles. They mirror a simple sky that is painted right here, because the scenes
// have no reflection probes. The symbol on the bonnet and the gaps around the doors are drawn at places on the
// Vehicle, so that they stay sharp however coarse the mesh is.
Shader "Bumpolino/Vehicle"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        _Reflectivity("Reflectivity from the Front", Range(0, 1)) = 0.05
        _Metallic("Metallic", Range(0, 1)) = 0
        _Gloss("Size of the Highlight", Range(8, 1024)) = 400

        [Header(Sky that is mirrored)]
        _SkyColor("Above", Color) = (0.45, 0.68, 0.95, 1)
        _HorizonColor("Horizon", Color) = (1, 0.97, 0.9, 1)
        _GroundColor("Below", Color) = (0.2, 0.26, 0.17, 1)

        [Header(Symbol on the Bonnet)]
        [NoScaleOffset] _SymbolMap("Symbol", 2D) = "white" {}
        _SymbolSize("Size (m), 0 for none", Float) = 0
        _SymbolMiddle("Middle (m ahead of the middle of the Vehicle)", Float) = 1.38

        [Header(Gaps around the Doors)]
        _DoorFront("Front (m)", Float) = 0.6
        _DoorRear("Rear (m)", Float) = -0.55
        _DoorBottom("Bottom (m)", Float) = -0.36
        _GapStrength("Strength", Range(0, 1)) = 0

        [Header(Blending)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Source", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destination", Float) = 0
        [ToggleUI] _ZWrite("Write Depth", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // The same for all passes, otherwise surfaces can be drawn with the values of another material.
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _SkyColor;
            half4 _HorizonColor;
            half4 _GroundColor;
            half _Reflectivity;
            half _Metallic;
            half _Gloss;
            float _SymbolSize;
            float _SymbolMiddle;
            float _DoorFront;
            float _DoorRear;
            float _DoorBottom;
            half _GapStrength;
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
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]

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
            #include "Night.hlsl"

            // Paint and symbols shine a little by themselves at night, so that Player Markers stay easy to tell apart.
            static const half GlowAtNight = 0.2;

            TEXTURE2D(_SymbolMap); SAMPLER(sampler_SymbolMap);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                half3 normalOS : TEXCOORD3;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionOS = input.positionOS.xyz;
                output.normalOS = input.normalOS;
                return output;
            }

            // 1 inside and 0 outside, about one pixel soft. The distance is negative inside.
            half Inside(float distance)
            {
                return saturate(0.5 - distance / max(fwidth(distance), 1e-5));
            }

            // Laid on the surface from above, its top towards the front.
            half4 Symbol(float3 place, half3 normal)
            {
                float2 uv = (place.xz - float2(0, _SymbolMiddle)) / max(_SymbolSize, 0.01) + 0.5;
                half4 symbol = SAMPLE_TEXTURE2D(_SymbolMap, sampler_SymbolMap, uv);
                bool isOnIt = _SymbolSize > 0 && all(saturate(uv) == uv) && normal.y > 0.1;
                return isOnIt ? symbol : 0;
            }

            // The outline of the door, on the sides only.
            half Gap(float3 place, half3 normal)
            {
                float2 middle = float2((_DoorFront + _DoorRear) * 0.5, _DoorBottom + 1);
                float2 size = float2((_DoorFront - _DoorRear) * 0.5, 1);
                float2 q = abs(place.zy - middle) - size + 0.12;
                float outline = abs(length(max(q, 0)) + min(max(q.x, q.y), 0) - 0.12);
                return Inside(outline - 0.012) * smoothstep(0.5, 0.7, abs(normal.x)) * _GapStrength;
            }

            // Clear above, bright towards the horizon, with one soft bank of clouds.
            half3 Sky(half3 direction)
            {
                half3 above = lerp(_HorizonColor.rgb, _SkyColor.rgb, smoothstep(0, 0.55, direction.y));
                half clouds = smoothstep(0.5, 0.58, direction.y) * (1 - smoothstep(0.72, 0.8, direction.y));
                above = lerp(above, _HorizonColor.rgb, clouds * 0.7);
                return lerp(_GroundColor.rgb, above, smoothstep(-0.06, 0.03, direction.y));
            }

            // From street lamps and the headlights of others. There are none by day.
            half3 Lamplight(Varyings input, half3 normal)
            {
                half3 sum = 0;
                #if defined(_ADDITIONAL_LIGHTS) || USE_CLUSTER_LIGHT_LOOP
                    // The loop looks for the lights near here with these.
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light = GetAdditionalLight(lightIndex, input.positionWS);
                        sum += light.color * (light.distanceAttenuation * saturate(dot(normal, light.direction)));
                    LIGHT_LOOP_END
                #endif
                return sum;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 normalOS = normalize(input.normalOS);

                half4 symbol = Symbol(input.positionOS, normalOS);
                half3 colour = lerp(_BaseColor.rgb, symbol.rgb, symbol.a);
                half gap = Gap(input.positionOS, normalOS);
                colour *= 1 - 0.8 * gap;

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half occlusion = 1;
                half directOcclusion = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor factor = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
                    // Of a shiny surface it would look like dirt.
                    occlusion = lerp(1, factor.indirectAmbientOcclusion, 0.6);
                    directOcclusion = lerp(1, factor.directAmbientOcclusion, 0.6);
                #endif
                half3 sunlight = sun.color * (sun.shadowAttenuation * directOcclusion);

                half3 lit = colour * (1 - _Metallic) * (SampleSH(normal) * occlusion + sunlight * saturate(dot(normal, sun.direction)) + Lamplight(input, normal) + GlowAtNight * _Night);

                half facing = saturate(dot(normal, view));
                half3 front = lerp(_Reflectivity.xxx, colour, _Metallic);
                half3 mirrored = front + (max(front, 0.75) - front) * pow(1 - facing, 5);
                half3 sky = AtThisTime(Sky(reflect(-view, normal))) * lerp(0.6, 1, sun.shadowAttenuation) * occlusion;
                half highlight = pow(saturate(dot(normal, normalize(sun.direction + view))), _Gloss);

                half3 shine = mirrored * (1 - gap) * sky + highlight * saturate(front * 8) * sunlight;
                half alpha = saturate(_BaseColor.a + max(mirrored.r, highlight));
                return half4(lit + shine, alpha);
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
