// Rubber on the road and ruts in the grass, with the tread of the tyre. Only changes the colour of what is below, so
// that light and shadows stay as they are.
Shader "Bumpolino/Tyre Mark"
{
    Properties
    {
        [NoScaleOffset] _Tread("Tread, dark where it presses", 2D) = "black" {}
        [NoScaleOffset] _Earth("Earth in the Ruts", 2D) = "white" {}
        _TreadLength("Length of the Tread (m)", Float) = 0.9
        _EarthSize("Size of the Earth (m)", Float) = 1.5
        _Rubber("What Rubber leaves of the Road", Color) = (0.28, 0.28, 0.3, 1)
        _Rut("What a Rut makes of the Grass, half is unchanged", Color) = (0.62, 0.3, 0.45, 1)
        _FadingPieces("Oldest Pieces that fade out", Float) = 1500
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-100" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Darken"
            Tags { "LightMode" = "UniversalForward" }
            // Twice the product, so that earth can be redder than the grass.
            Blend DstColor SrcColor
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Rubber;
                half4 _Rut;
                float _FadingPieces;
                float _TreadLength;
                float _EarthSize;
                float _Oldest;
            CBUFFER_END

            TEXTURE2D(_Tread); SAMPLER(sampler_Tread);
            TEXTURE2D(_Earth); SAMPLER(sampler_Earth);

            struct Attributes
            {
                float4 positionOS : POSITION;
                // Across from 0 to 1, strength, 1 for a rut, number of the piece.
                float4 mark : TEXCOORD0;
                float along : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 mark : TEXCOORD0;
                float3 place : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                float age = saturate((input.mark.w - _Oldest) / _FadingPieces);
                output.mark = float3(input.mark.x, input.mark.y * age, input.mark.z);
                output.place = float3(input.positionOS.xz, input.along);
                return output;
            }

            float Hash(float2 cell)
            {
                float3 p = frac(float3(cell.xyx) * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise(float2 place)
            {
                float2 cell = floor(place);
                float2 share = smoothstep(0, 1, place - cell);
                return lerp(
                    lerp(Hash(cell), Hash(cell + float2(1, 0)), share.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), share.x), share.y);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                // Soft at the sides, and patchy like the ground that takes the mark.
                half edge = 1 - abs(input.mark.x * 2 - 1);
                half strength = input.mark.y * smoothstep(0, 0.3, edge) * lerp(0.7, 1, Noise(input.place.xy * 4));

                float2 uv = float2(input.place.z / _TreadLength, lerp(0.12, 0.86, input.mark.x));
                half pressed = smoothstep(0.65, 0.3, SAMPLE_TEXTURE2D(_Tread, sampler_Tread, uv).r);

                // Whoever slides smears the tread, in soft ground it stays.
                half rubber = strength * lerp(0.55, 1, pressed);
                half3 average = SAMPLE_TEXTURE2D_LOD(_Earth, sampler_Earth, 0.5, 16).rgb;
                half3 earth = SAMPLE_TEXTURE2D(_Earth, sampler_Earth, input.place.xy / _EarthSize).rgb / max(average, 0.01);
                half3 rut = _Rut.rgb * earth * lerp(1, 0.6, pressed);

                half3 change = input.mark.z > 0.5 ? lerp(0.5, rut, saturate(strength)) : lerp(0.5, _Rubber.rgb * 0.5, saturate(rubber));
                return half4(change, 1);
            }
            ENDHLSL
        }
    }
}
