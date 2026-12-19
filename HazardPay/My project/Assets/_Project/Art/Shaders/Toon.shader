// Hazard Pay toon shading for URP: flat light/shadow bands, a soft rim, emission, fog,
// main-light shadows and additional (point/spot) lights. Same property names as URP Lit
// (_BaseColor, _EmissionColor) so materials can switch between the two.
Shader "HazardPay/Toon"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _ShadowLevel ("Shadow brightness", Range(0, 1)) = 0.45
        _MidLevel ("Mid-band brightness", Range(0, 1)) = 0.75
        _RimStrength ("Rim light", Range(0, 1)) = 0.25
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        _Smoothness ("(unused, kept for Lit compatibility)", Range(0, 1)) = 0.15
        [NoScaleOffset] _DetailMap ("Surface detail (0.5 grey = neutral)", 2D) = "grey" {}
        _DetailScale ("Detail tiles per metre", Float) = 0.4
        _DetailStrength ("Detail strength", Range(0, 1)) = 0
        _ObjectSpace ("Project in object space (moving things)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _EmissionColor;
            half _ShadowLevel;
            half _MidLevel;
            half _RimStrength;
            half _Smoothness;
            float _DetailScale;
            half _DetailStrength;
            float _ObjectSpace;
        CBUFFER_END
        TEXTURE2D(_DetailMap);
        SAMPLER(sampler_DetailMap);

        // Triplanar surface detail: no UVs needed (the low-poly meshes have none). Each face picks the projection
        // that faces it, so flat-shaded faces get clean, undistorted texture. A second, larger sample breaks up tiling.
        half3 SurfaceDetail(float3 positionWS, float3 normalWS, float3 positionOS, float3 normalOS)
        {
            float3 p = lerp(positionWS, positionOS, _ObjectSpace) * _DetailScale;
            float3 n = abs(normalize(lerp(normalWS, normalOS, _ObjectSpace)));
            n = pow(n, 4.0);
            n /= (n.x + n.y + n.z + 1e-5);
            half3 a = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.zy).rgb * n.x
                    + SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.xz).rgb * n.y
                    + SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.xy).rgb * n.z;
            float3 q = p * 0.27 + 0.31;
            half3 b = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, q.zy).rgb * n.x
                    + SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, q.xz).rgb * n.y
                    + SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, q.xy).rgb * n.z;
            half3 d = lerp(a, b, 0.35h) * 2.0h;
            return lerp(half3(1, 1, 1), d, _DetailStrength);
        }
        ENDHLSL

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _EMISSION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogCoord : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
                float3 normalOS : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogCoord = ComputeFogFactor(pos.positionCS.z);
                o.positionOS = v.positionOS.xyz;
                o.normalOS = v.normalOS;
                return o;
            }

            // Three flat bands: shadow, mid, lit.
            half Band(half light)
            {
                half mid = smoothstep(0.02, 0.06, light);
                half full = smoothstep(0.45, 0.5, light);
                return lerp(_ShadowLevel, lerp(_MidLevel, 1.0h, full), mid);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                float3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half mainAmount = saturate(dot(n, mainLight.direction)) * mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                half3 lighting = mainLight.color * Band(mainAmount);

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = n;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light light = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    half amount = saturate(dot(n, light.direction)) * light.shadowAttenuation;
                    lighting += light.color * light.distanceAttenuation * Band(amount);
                LIGHT_LOOP_END
                #endif

                half3 ambient = SampleSH(n);
                half rim = pow(1.0h - saturate(dot(n, viewDir)), 4.0h) * _RimStrength;

                half3 albedo = _BaseColor.rgb * SurfaceDetail(i.positionWS, n, i.positionOS, i.normalOS);
                half3 colour = albedo * (lighting + ambient) + rim * (mainLight.color + ambient) * albedo;
                #if defined(_EMISSION)
                colour += _EmissionColor.rgb;
                #endif
                colour = MixFog(colour, i.fogCoord);
                return half4(colour, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirection = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirection = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
                #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return TransformObjectToHClip(v.positionOS.xyz);
            }

            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        // Needed by the ink-outline effect (and SSAO): writes this surface's normal.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings NormalsVert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 NormalsFrag(Varyings i) : SV_Target
            {
                float3 normalWS = NormalizeNormalPerPixel(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                float2 remapped = saturate(octNormalWS * 0.5 + 0.5);
                return half4(PackFloat2To888(remapped), 0.0);
                #else
                return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
