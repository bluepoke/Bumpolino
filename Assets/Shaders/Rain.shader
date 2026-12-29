// Falling drops in front of every camera, as large on the screen from high above as from close by. The mesh only says which
// corner of which drop it is. The drops fill a cube around the place that the camera looks at, and whichever leaves it on
// one side comes back on the other.
Shader "Bumpolino/Rain"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (0.86, 0.93, 1, 0.4)
        _Length("Length of the Streaks, as a Share of the Cube", Range(0, 0.2)) = 0.04
        _Width("Width of the Streaks, as a Share of the Cube", Range(0, 0.01)) = 0.0011
        _Speed("Cubes per Second", Range(0, 5)) = 0.9
        _Wind("Way that the Drops fall", Vector) = (0.22, -1, 0.1, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+200" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Length;
                float _Width;
                float _Speed;
                float4 _Wind;
            CBUFFER_END

            struct Attributes
            {
                // Where the drop is in the cube, from 0 to 1.
                float3 drop : POSITION;
                // Across from -1 to 1 and along from 0 to 1.
                float2 corner : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                half opacity : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                float3 eye = GetCameraPositionWS();
                float3 ahead = -UNITY_MATRIX_V[2].xyz;
                // To the ground, which is about as high as the origin.
                float distance = clamp(eye.y / max(-ahead.y, 0.2), 15, 300);
                float size = 1.6 * distance;
                float3 middle = eye + ahead * distance * 0.6;

                float3 fall = _Wind.xyz;
                float3 share = frac(input.drop + fall * _Speed * _Time.y - middle / size + 0.5) - 0.5;
                float3 place = middle + share * size;
                float3 way = normalize(fall);
                float3 side = normalize(cross(way, place - eye));
                place += way * input.corner.y * _Length * size + side * input.corner.x * _Width * size;

                Varyings output;
                output.positionCS = TransformWorldToHClip(place);
                output.corner = input.corner;
                // Those right in front of the camera would be huge, and none may appear or vanish at once.
                float3 toSide = abs(share) * 2;
                output.opacity = smoothstep(0.2, 0.45, dot(place - eye, ahead) / distance) * smoothstep(1, 0.8, max(toSide.x, max(toSide.y, toSide.z)));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half opacity = _BaseColor.a * input.opacity * (1 - abs(input.corner.x)) * smoothstep(0, 0.7, input.corner.y);
                return half4(_BaseColor.rgb, opacity);
            }
            ENDHLSL
        }
    }
}
