// The colour of a Team with its pattern, so that nobody needs the colours to tell the Teams apart: slanting stripes or dots.
// For the rings around the Vehicles and for their pennants. Stays sharp from afar, because nothing of it is a texture.
Shader "Bumpolino/Team Pattern"
{
    Properties
    {
        [MainColor] _BaseColor("Colour of the Team", Color) = (1, 0.48, 0.08, 1)
        _PatternColor("Colour of the pattern", Color) = (1, 0.98, 0.94, 1)
        _EdgeColor("Colour of the edge", Color) = (0.08, 0.1, 0.14, 0.85)
        [Toggle] _IsDotted("Dots instead of stripes", Float) = 0
        _Size("Length and width (m)", Vector) = (19.5, 0.75, 0, 0)
        _Repeat("Length and width of the pattern (m)", Vector) = (1.5, 0.75, 0, 0)
        _Edge("Width of the edge (m)", Float) = 0.1
        _Waving("How far the end waves (m)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-5" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _PatternColor;
                half4 _EdgeColor;
                float _IsDotted;
                float4 _Size;
                float4 _Repeat;
                float _Edge;
                float _Waving;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 place : TEXCOORD0;
                float across : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 position = input.positionOS.xyz;
                position.y += _Waving * input.uv.x * sin(input.uv.x * 7 - _Time.y * 9);
                output.positionCS = TransformObjectToHClip(position);
                output.place = input.uv * _Size.xy;
                output.across = input.uv.y * _Size.y;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half isPattern;
                if (_IsDotted > 0.5)
                {
                    // Every other row is shifted by half.
                    float row = floor(input.place.y / _Repeat.y);
                    float2 cell = float2(frac(input.place.x / _Repeat.x + 0.5 * fmod(abs(row), 2)), frac(input.place.y / _Repeat.y)) - 0.5;
                    float fromMiddle = length(cell * _Repeat.xy);
                    float radius = 0.34 * min(_Repeat.x, _Repeat.y);
                    // Not that of the place in the pattern, which jumps from one dot to the next.
                    float soft = length(fwidth(input.place)) * 0.5 + 0.0001;
                    isPattern = 1 - smoothstep(radius - soft, radius + soft, fromMiddle);
                }
                else
                {
                    float along = input.place.x / _Repeat.x + input.place.y / _Repeat.y * 0.5;
                    float soft = fwidth(along) + 0.0001;
                    isPattern = smoothstep(0.25 - soft / 2, 0.25 + soft / 2, abs(frac(along) - 0.5));
                }
                half4 colour = lerp(_BaseColor, _PatternColor, isPattern);
                float inside = min(input.across, _Size.y - input.across);
                float softEdge = fwidth(input.across) + 0.0001;
                colour = lerp(_EdgeColor, colour, _Edge > 0 ? smoothstep(_Edge - softEdge, _Edge, inside) : 1);
                return colour;
            }
            ENDHLSL
        }
    }
}
