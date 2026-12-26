// What a Bridge hides, in one colour on top of it. Only where the Bridge has left its mark.
Shader "Bumpolino/Silhouette"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        _Strength("Strength", Range(0, 1)) = 0.8
        _LeastDepth("Hidden by at least (m)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+50" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Greater
            // Every place once, however many parts lie behind each other.
            Stencil { Ref 1 ReadMask 1 WriteMask 1 Comp Equal Pass Zero }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Strength;
                float _LeastDepth;
            CBUFFER_END

            float4 Vertex(float4 positionOS : POSITION) : SV_POSITION
            {
                float3 place = TransformObjectToWorld(positionOS.xyz);
                float4 onScreen = TransformWorldToHClip(place);
                // Compares a place closer to the camera, so that tyres that sink into the road a little don't shine through.
                float4 closer = TransformWorldToHClip(place + GetWorldSpaceNormalizeViewDir(place) * _LeastDepth);
                onScreen.z = closer.z / closer.w * onScreen.w;
                return onScreen;
            }

            half4 Fragment() : SV_Target { return half4(_BaseColor.rgb, _Strength); }
            ENDHLSL
        }
    }
}
