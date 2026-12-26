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
        _VertexColour ("Use vertex colours (Blender models)", Float) = 0
        _VertexGlow ("Glow strength for faces marked by vertex alpha 0", Float) = 2.5
        _FogResist ("Shines through fog (creature eyes)", Range(0, 1)) = 0
        // Ground-only: roads, stains, dust and tracks painted into one world-space mask (see Core/GroundMask.cs).
        [NoScaleOffset] _GroundMask ("Ground mask (R road, G stain, B tracks, A dust)", 2D) = "black" {}
        _MaskRect ("Mask rect (x0, z0, sizeX, sizeZ)", Vector) = (0, 0, 1, 1)
        _GroundMaskOn ("Use ground mask", Float) = 0
        _RoadColor ("Road colour", Color) = (0.62, 0.49, 0.36, 1)
        _RoadWorn ("Road worn colour", Color) = (0.56, 0.45, 0.34, 1)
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
            half _VertexColour;
            half _VertexGlow;
            half _FogResist;
            float4 _MaskRect;
            float _GroundMaskOn;
            half4 _RoadColor;
            half4 _RoadWorn;
        CBUFFER_END
        TEXTURE2D(_DetailMap);
        SAMPLER(sampler_DetailMap);
        TEXTURE2D(_GroundMask);
        SAMPLER(sampler_GroundMask);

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
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _EMISSION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "HPLook.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 colour : COLOR;
                float4 groundTint : TEXCOORD1; // the ground mesh only: ground colour relative to The Flats, w = mud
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
                float4 groundTint : TEXCOORD5;
                half4 colour : COLOR;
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
                o.fogCoord = 0;
                o.positionOS = v.positionOS.xyz;
                o.normalOS = v.normalOS;
                o.colour = v.colour;
                o.groundTint = v.groundTint;
                return o;
            }

            // Three flat bands: shadow, mid, lit. In the dark (night, the plant) the steps soften (_HP_BandSoftness,
            // set by DayCycle) so dim moonlight and torch beams shade smoothly instead of in harsh stripes.
            // Tallow Noir (C) sinks the shadow band to near black; Company Print (B) prints the shadow band at the mid tone
            // and lets a halftone dot screen carry the dark (see Frag).
            float _HP_BandSoftness;
            half Band(half light, out half shadowness)
            {
                half s = _HP_BandSoftness;
                half mid = smoothstep(0.02, 0.06 + 0.3 * s, light);
                half full = smoothstep(0.45 - 0.3 * s, 0.5 + 0.25 * s, light);
                shadowness = 1.0h - mid;
                half shadowLevel = lerp(_ShadowLevel * lerp(1.0h, 0.28h, _HP_Look.z), _MidLevel, _HP_Look.y);
                half midLevel = _MidLevel * lerp(1.0h, 0.82h, _HP_Look.z);
                return lerp(shadowLevel, lerp(midLevel, 1.0h, full), mid);
            }

            half Band(half light)
            {
                half unused;
                return Band(light, unused);
            }

            // Tallow and wax in the Blender models' vertex colours (sRGB): fresh #E9DFBE, aged #D6C48A, dirty #A89468, Tally's
            // cream. Warm pale yellow (hue ~36..56 degrees) with a little saturation; paint, dust, rust and concrete fall outside.
            half WaxMask(half3 c)
            {
                half mx = max(c.r, max(c.g, c.b));
                half mn = min(c.r, min(c.g, c.b));
                half chroma = max(mx - mn, 0.0001h);
                half sat = chroma / max(mx, 0.0001h);
                half hue = c.r >= mx - 0.0001h && c.b <= c.g ? 60.0h * (c.g - c.b) / chroma : 999.0h;
                half h = smoothstep(32.0h, 38.0h, hue) * (1.0h - smoothstep(54.0h, 60.0h, hue));
                half s = smoothstep(0.125h, 0.17h, sat) * (1.0h - smoothstep(0.46h, 0.53h, sat));
                half v = smoothstep(0.3h, 0.52h, mx);
                return h * s * v;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                float3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                half print = _HP_Look.y;
                half noir = _HP_Look.z;

                // Screen-space ambient occlusion (URP SSAO renderer feature): contact shadows in corners and under things.
                #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);
                half aoDirect = ao.directAmbientOcclusion;
                half aoIndirect = ao.indirectAmbientOcclusion;
                #else
                half aoDirect = 1.0h;
                half aoIndirect = 1.0h;
                #endif

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndl = dot(n, mainLight.direction);
                half mainAmount = saturate(ndl) * mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                half shadowness;
                half band = Band(mainAmount, shadowness);
                half3 lighting = mainLight.color * band * aoDirect * lerp(1.0h, 1.3h, noir); // noir: a harder key light

                half3 extra = 0;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = n;
                inputData.normalizedScreenSpaceUV = screenUV;
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light light = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    half amount = saturate(dot(n, light.direction)) * light.shadowAttenuation;
                    half3 c = light.color * light.distanceAttenuation;
                    // Noir: lamps make warmer, stronger pools (still under the cap below).
                    c *= lerp(half3(1, 1, 1), half3(1.5h, 1.28h, 1.0h), noir);
                    // Cap what one lamp can add (inverse-square light right next to a lamp, e.g. your own weapon under
                    // the helmet lamp, would otherwise blow out to flat white, which kills the toon look).
                    c *= min(1.0h, 1.6h / max(max(c.r, c.g), max(c.b, 0.0001h)));
                    extra += c * Band(amount);
                LIGHT_LOOP_END
                #endif
                lighting += extra;

                // Ambient from the Trilight sky/horizon/ground (DayCycle). Noir drains it so shadows go near black.
                half3 ambient = SampleSH(n) * aoIndirect * lerp(1.0h, 0.42h, noir);

                // Blender models carry their colours (and baked ambient occlusion) in the vertex colours (sRGB);
                // faces with vertex alpha 0 glow (lamp lenses, molten metal, lit windows).
                half4 vc = lerp(half4(1, 1, 1, 1), i.colour, _VertexColour);
                half wax = _VertexColour > 0.5h ? WaxMask(vc.rgb) * vc.a : 0.0h;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                vc.rgb = SRGBToLinear(vc.rgb);
                #endif
                half3 detail = SurfaceDetail(i.positionWS, n, i.positionOS, i.normalOS);
                detail = lerp(detail, lerp(half3(1, 1, 1), detail, 0.4h), print); // print: flatter colour fields
                half3 albedo = _BaseColor.rgb * vc.rgb * detail;
                half mud = 0.0h; // wet ground: darker, with a sheen (added after the lighting)
                if (_GroundMaskOn > 0.5h)
                {
                    // Ground only: one mask for every road, stain, dust patch and track (junctions merge by construction).
                    half3 det = SurfaceDetail(i.positionWS, n, i.positionOS, i.normalOS);
                    float2 muv = (i.positionWS.xz - _MaskRect.xy) / _MaskRect.zw;
                    half4 m = SAMPLE_TEXTURE2D(_GroundMask, sampler_GroundMask, muv);
                    // Noise: fine grain from the detail map, plus two broad samples so edges and wear never look ruled.
                    half grain = det.g - 1.0h;
                    half broad = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, i.positionWS.xz * (_DetailScale * 0.31)).g * 2.0h - 1.0h;
                    half fine = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, i.positionWS.xz * (_DetailScale * 2.7) + 0.37).g * 2.0h - 1.0h;
                    half3 ground = albedo * i.groundTint.rgb;
                    mud = smoothstep(0.35h, 0.65h, i.groundTint.w + fine * 0.2h + broad * 0.15h);
                    ground *= lerp(half3(1, 1, 1), half3(0.5h, 0.42h, 0.36h), mud);
                    ground *= lerp(1.0h, 0.42h, smoothstep(0.25h, 0.6h, m.g + broad * 0.25h + fine * 0.15h));        // oil, nests
                    ground *= lerp(1.0h, 1.22h, 0.8h * smoothstep(0.25h, 0.6h, m.a + broad * 0.25h));                         // dusty patches
                    ground *= lerp(1.0h, 0.58h, smoothstep(0.2h, 0.55h, m.b + fine * 0.2h));                         // claw tracks
                    half road = smoothstep(0.38h, 0.62h, m.r + broad * 0.12h + fine * 0.14h);                        // worn, ragged edge
                    half3 packed = lerp(_RoadColor.rgb, _RoadWorn.rgb, saturate(0.5h + broad * 0.9h + grain * 0.4h)) * det * (0.92h + 0.16h * fine);
                    packed *= lerp(0.68h, 1.0h, smoothstep(0.45h, 0.95h, m.r));                                       // darker, dustier berm at the rim
                    albedo = lerp(ground, packed, road);
                    mud *= 1.0h - road;
                }

                // Wax glow: tallow is the one soft material in a hard-edged world. Light wraps round into its shadow side
                // (subsurface-like) and it gives off a warm glow of its own, strongest in the dark (_HP_Wax, DayCycle).
                lighting += mainLight.color * (1.0h - band) * 0.5h * wax;
                ambient *= 1.0h + 0.6h * wax;

                // Rim light: the sky catches silhouettes. Strong on small things (creatures, items, weapons: by the
                // renderer's bounds) and on creature hide (_RimStrength), never across big walls seen edge-on.
                half fres = 1.0h - saturate(dot(n, viewDir));
                float3 ext = unity_RendererBounds_Max.xyz - unity_RendererBounds_Min.xyz;
                half small = 1.0h - smoothstep(1.6h, 4.5h, max(ext.x, max(ext.y, ext.z)));
                half rimAmount = smoothstep(0.58h, 0.86h, fres) * saturate(_RimStrength * (0.35h + 1.3h * small)) * _HP_Rim.a;
                rimAmount *= 0.55h + 0.45h * saturate(n.y * 0.5h + 0.6h);

                half3 colour = albedo * (lighting + ambient) + rimAmount * _HP_Rim.rgb * lerp(albedo, half3(1, 1, 1), 0.4h);
                if (mud > 0.001h)
                {
                    // Slightly glossy: a patchy sun glint and a little sky at grazing angles.
                    half wet = smoothstep(-0.35h, 0.35h, SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, i.positionWS.xz * (_DetailScale * 0.9) + 0.61).g * 2.0h - 1.0h);
                    half glint = pow(saturate(dot(n, normalize(mainLight.direction + viewDir))), 24.0h) * mainLight.shadowAttenuation;
                    colour += mud * mainLight.color * glint * (0.12h + 0.25h * wet);
                    colour += mud * ambient * pow(fres, 3.0h) * (0.5h + wet);
                }
                #if defined(_EMISSION)
                colour += _EmissionColor.rgb;
                #endif
                colour += albedo * _HP_Wax.rgb * (_HP_Wax.a * wax);
                colour = lerp(colour, vc.rgb * _VertexGlow, (1.0h - vc.a) * _VertexColour);

                // Company Print: the darkest band is printed as a halftone dot screen in the shadow ink (umber by day,
                // violet-brown at dusk, near-black blue at night). Dot size follows how deep the shadow is.
                float2 px = HPPixel1080(i.positionCS.xy);
                if (print > 0.001h)
                {
                    half extraLum = dot(extra, half3(0.3h, 0.55h, 0.15h));
                    half deep = saturate(-ndl * 0.5h + 0.5h);
                    half coverage = shadowness * (0.42h + 0.4h * deep) + 0.6h * (1.0h - aoIndirect);
                    coverage *= saturate(1.0h - extraLum * 1.4h) * (1.0h - wax);
                    half ink = HPHalftone(px, coverage, _HP_ShadowInk.a);
                    colour *= lerp(half3(1, 1, 1), _HP_ShadowInk.rgb, ink * print);
                }

                // Height fog by true distance from the camera (the same amount whichever way you look).
                colour = HPApplyFog(colour, i.positionWS, _FogResist);

                // Print: paper grain over the whole surface (not text or UI: those use other shaders / draw later).
                if (print > 0.001h) colour *= 1.0h + HPPaper(px) * _HP_Look.w * print;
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
