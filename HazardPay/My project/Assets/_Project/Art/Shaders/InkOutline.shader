// Full-screen ink outlines: draws a dark line wherever depth or surface direction changes sharply.
// Used by a URP Full Screen Pass renderer feature (needs the depth and normals textures).
// Lines fade with distance so fog and far scenery stay soft.
Shader "HazardPay/InkOutline"
{
    Properties
    {
        _OutlineColor ("Line colour", Color) = (0.06, 0.04, 0.04, 1)
        _Thickness ("Thickness (pixels)", Range(0.5, 3)) = 1.2
        _DepthThreshold ("Depth sensitivity", Range(0.01, 1)) = 0.12
        _NormalThreshold ("Normal sensitivity", Range(0.05, 2)) = 0.6
        _FadeDistance ("Fade out by (metres)", Float) = 55
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "InkOutline"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float4 _OutlineColor;
            float _Thickness;
            float _DepthThreshold;
            float _NormalThreshold;
            float _FadeDistance;

            float EyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 colour = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float2 texel = _Thickness / _ScreenParams.xy;
                float2 offsets[4] = { float2(texel.x, 0), float2(-texel.x, 0), float2(0, texel.y), float2(0, -texel.y) };

                float d0 = EyeDepth(uv);
                float3 n0 = SampleSceneNormals(uv);

                float depthDiff = 0;
                float normalDiff = 0;
                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    float d = EyeDepth(uv + offsets[k]);
                    depthDiff += max(0, d - d0);                       // only the nearer side gets the line
                    normalDiff += 1 - saturate(dot(n0, SampleSceneNormals(uv + offsets[k])));
                }

                float depthEdge = step(_DepthThreshold, depthDiff / max(d0, 0.001));
                float normalEdge = step(_NormalThreshold, normalDiff);
                float edge = saturate(max(depthEdge, normalEdge));

                float fade = 1 - saturate(d0 / _FadeDistance);
                return half4(lerp(colour.rgb, _OutlineColor.rgb, edge * fade * _OutlineColor.a), colour.a);
            }
            ENDHLSL
        }
    }
}
