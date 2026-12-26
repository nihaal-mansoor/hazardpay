// 3D text (TextMesh) that belongs to the world: hidden behind walls, lit by the sun, lamps and ambient light
// in the same flat bands as the toon shader, and faded by fog, so a sign reads as paint on a plate instead of
// a UI label floating in space. _Emissive = 1 makes it glow (screens, clock faces).
Shader "HazardPay/WorldText"
{
    Properties
    {
        _MainTex ("Font Texture", 2D) = "white" {}
        _Color ("Text Color", Color) = (1,1,1,1)
        _Emissive ("Glow (screens)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "WorldText"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "HPLook.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _Emissive;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                // TextMesh has no normals; it faces its own -Z.
                o.normalWS = normalize(TransformObjectToWorldDir(float3(0, 0, -1)));
                o.color = v.color * _Color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.fogCoord = 0;
                return o;
            }

            half Band(half light)
            {
                half mid = smoothstep(0.02, 0.06, light);
                half full = smoothstep(0.45, 0.5, light);
                return lerp(0.45h, lerp(0.75h, 1.0h, full), mid);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half alpha = i.color.a * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                float3 n = i.normalWS;

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 lighting = mainLight.color * Band(saturate(dot(n, mainLight.direction)) * mainLight.shadowAttenuation);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = n;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light light = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    lighting += light.color * light.distanceAttenuation * Band(saturate(dot(n, light.direction)));
                LIGHT_LOOP_END
                #endif
                lighting += SampleSH(n);

                half3 colour = i.color.rgb * lerp(lighting, half3(1, 1, 1), _Emissive);
                // Fog by true distance from the camera (not depth along the view direction), so an object keeps the same
                // amount of fog when you turn your head.
                colour = HPApplyFog(colour, i.positionWS, 0);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
