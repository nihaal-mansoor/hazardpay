// Full-screen ink outlines: draws a dark line wherever depth or surface direction changes sharply.
// Used by a URP Full Screen Pass renderer feature (needs the depth and normals textures).
// Lines fade with distance so fog and far scenery stay soft. Line width is in pixels at 1080p (scaled to the screen).
// Company Print (style B, _Misregister > 0): a second, coloured impression of the line slips out of register toward
// the edges of the frame, like a cheap two-plate print. Only line pixels change, so text and UI stay crisp.
Shader "HazardPay/InkOutline"
{
    Properties
    {
        _OutlineColor ("Line colour", Color) = (0.06, 0.04, 0.04, 1)
        _Thickness ("Thickness (pixels at 1080p)", Range(0.5, 3)) = 1.2
        _DepthThreshold ("Depth sensitivity", Range(0.01, 1)) = 0.12
        _NormalThreshold ("Normal sensitivity", Range(0.05, 2)) = 0.6
        _FadeDistance ("Fade out by (metres)", Float) = 55
        _Misregister ("Misregistration at the frame edge (pixels)", Float) = 0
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
            #include "HPLook.hlsl"

            float4 _OutlineColor;
            float _Thickness;
            float _DepthThreshold;
            float _NormalThreshold;
            float _FadeDistance;
            float _Misregister;

            float EyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            }

            // 1 on a line, 0 elsewhere (already faded with distance).
            float Edge(float2 uv, float2 texel, bool fogged)
            {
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
                float fade = 1 - saturate(d0 / _FadeDistance);
                // Lines sink into the height fog with everything else (no wireframe ghosts in the haze).
                if (!fogged) return saturate(max(depthEdge, normalEdge)) * fade;
                float3 ws = ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP);
                float clear = 1 - HPFogAmount(ws);
                fade *= clear * clear;
                return saturate(max(depthEdge, normalEdge)) * fade;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 colour = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float2 texel = (_Thickness * _ScreenParams.y / 1080.0) / _ScreenParams.xy;
                float edge = Edge(uv, texel, true);

                // Ink only ever darkens: the line is the darker of the ink colour and the pixel itself pushed down,
                // so in the dark (night, unlit rooms) lines sink into the shadows instead of glowing like a wireframe.
                half3 ink = min(_OutlineColor.rgb, colour.rgb * 0.45h);
                half3 result = lerp(colour.rgb, ink, edge * _OutlineColor.a);

                float2 cc = uv - 0.5;
                if (_Misregister * dot(cc, cc) * 3.2 > 0.3) // only toward the edges of the frame, where the slip is visible
                {
                    // The colour plate slips outward, more toward the corners: a faint warm second line beside the key line.
                    float2 c = uv - 0.5;
                    float slip = _Misregister * saturate(dot(c, c) * 3.2);
                    float2 shift = normalize(c + 1e-5) * slip / _ScreenParams.xy;
                    float ghost = Edge(uv - shift, texel, false) * (1 - edge) * (1 - HPFogAmount(ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP)));
                    result *= lerp(half3(1, 1, 1), half3(0.78, 0.6, 0.56), ghost * _OutlineColor.a);
                }
                return half4(result, colour.a);
            }
            ENDHLSL
        }
    }
}
