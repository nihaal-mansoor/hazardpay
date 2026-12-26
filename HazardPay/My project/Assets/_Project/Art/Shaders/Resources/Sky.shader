// Hazard Pay sky dome (docs/POLISH-PLAN.md, Pass 1): a gradient from the haze at the horizon to a deeper zenith, the
// sun as a dull coin behind the dust, layered dust bands in flat cel tones, and at night faint stars and a cold moon.
// Drawn on a sphere that sits on the camera at the far plane, after the opaque world (like a skybox, but any camera's
// clear colour still works). The same height fog as the world shaders covers it, so distant silhouettes melt into the
// horizon. Every colour comes from Core/DayCycle.cs (globals).
Shader "HazardPay/Sky"
{
    Properties { }

    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "AlphaTest+49" "RenderPipeline" = "UniversalPipeline" "PreviewType" = "Skybox" }
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "Sky"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../HPLook.hlsl"

            float4 _HP_SkyTop;      // rgb zenith
            float4 _HP_SkyHorizon;  // rgb horizon (the haze)
            float4 _HP_SunDisc;     // rgb disc colour, a angular radius (radians)
            float4 _HP_MoonDir;     // xyz direction to the moon, w how visible
            float4 _HP_SkyNight;    // x stars, y moon, z dust-band coverage, w band contrast
            float4 _HP_CloudLit;    // rgb lit side of the dust bands
            float4 _HP_CloudDark;   // rgb body of the dust bands

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 dir = normalize(v.positionOS.xyz);
                float4 cs = mul(UNITY_MATRIX_VP, float4(GetCameraPositionWS() + dir * 50.0, 1.0));
                #if UNITY_REVERSED_Z
                cs.z = cs.w * 1e-6;
                #else
                cs.z = cs.w * (1.0 - 1e-6);
                #endif
                o.positionCS = cs;
                o.dir = dir;
                return o;
            }

            // Two flat tones with a soft (antialiased) edge: cel-shaded clouds that match the toon world.
            half Step2(half x, half edge, half soft) { return smoothstep(edge - soft, edge + soft, x); }

            half3 Stars(float3 dir)
            {
                float3 a = abs(dir);
                float2 st;
                float face;
                if (a.x > a.y && a.x > a.z) { st = dir.yz / a.x; face = dir.x > 0 ? 0 : 1; }
                else if (a.y > a.z) { st = dir.xz / a.y; face = dir.y > 0 ? 2 : 3; }
                else { st = dir.xy / a.z; face = dir.z > 0 ? 4 : 5; }
                float2 g = st * 140.0;
                float2 id = floor(g);
                float r = HPHash12(id + face * 517.0);
                float2 c = HPHash22(id + face * 91.0) * 0.6 + 0.2;
                float d = length(frac(g) - c);
                half star = step(0.986, r) * saturate(1.0 - d * 9.0);
                half twinkle = 0.65 + 0.35 * sin(_Time.y * (1.5 + r * 3.0) + r * 60.0);
                half warm = HPHash12(id + 7.7);
                return star * twinkle * lerp(half3(0.75, 0.82, 1.0), half3(1.0, 0.85, 0.7), warm) * (0.6 + 1.6 * (r - 0.986) / 0.014);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float y = dir.y;
                float up = saturate(y);

                // Gradient: haze at the horizon, a deeper zenith; below the horizon the haze darkens a little.
                half3 sky = lerp(_HP_SkyHorizon.rgb, _HP_SkyTop.rgb, pow(up, 0.55));
                sky *= 1.0 - 0.25 * saturate(-y * 4.0);

                // The sun: a dull coin with a soft glow round it.
                float cs = dot(dir, _HP_SunDir.xyz);
                float ang = acos(clamp(cs, -1.0, 1.0));
                float r = max(_HP_SunDisc.a, 0.001);
                half disc = 1.0 - smoothstep(r * 0.82, r, ang);
                half glow = pow(saturate(cs), 14.0) * 0.45 + pow(saturate(cs), 3.0) * 0.12;

                // Dust bands: long streaks blown along the wind, in two layers, projected on a high plane so they bunch
                // up toward the horizon. Two flat tones each (body, lit edge toward the sun).
                float2 plane = dir.xz / (max(y, 0.0) + 0.09);
                float t = _Time.y * 0.006;
                float n1 = HPFbm(plane * float2(0.22, 0.9) + float2(t, 0.0));
                float n2 = HPFbm(plane * float2(0.6, 2.6) + float2(t * 2.3, 4.1));
                half cover = _HP_SkyNight.z;
                half low = Step2(n1, 1.0 - cover * 0.62, 0.025) * smoothstep(0.0, 0.05, y + 0.02) * (1.0 - smoothstep(0.25, 0.7, y));
                half high = Step2(n2, 1.0 - cover * 0.42, 0.02) * smoothstep(0.08, 0.2, y);
                half lit = Step2(n1 + saturate(cs) * 0.25, 1.0 - cover * 0.62 + 0.12, 0.02);
                half3 band = lerp(_HP_CloudDark.rgb, _HP_CloudLit.rgb, lit * saturate(cs * 0.7 + 0.45));
                half clouds = saturate(low + high * 0.6) * _HP_SkyNight.w;

                // Stars and the moon at night, behind the dust.
                half3 night = Stars(dir) * _HP_SkyNight.x * smoothstep(0.02, 0.25, y);
                float mc = dot(dir, _HP_MoonDir.xyz);
                float mang = acos(clamp(mc, -1.0, 1.0));
                half moon = 1.0 - smoothstep(0.034, 0.04, mang);
                float3 mx = normalize(cross(_HP_MoonDir.xyz, float3(0, 1, 0.001)));
                float3 my = cross(mx, _HP_MoonDir.xyz);
                float2 muv = float2(dot(dir, mx), dot(dir, my)) / 0.04;
                half mare = mang < 0.05 ? HPFbm(muv * 2.3 + 5.0) : 0.5;
                half3 moonCol = half3(0.78, 0.82, 0.9) * (0.75 + 0.35 * Step2(mare, 0.52, 0.04));
                half moonGlow = pow(saturate(mc), 60.0) * 0.25 + pow(saturate(mc), 8.0) * 0.06;
                night += (moonCol * moon + half3(0.5, 0.6, 0.85) * moonGlow) * _HP_SkyNight.y * _HP_MoonDir.w;

                sky += _HP_SunDisc.rgb * glow;
                sky += night * (1.0 - clouds);
                sky = lerp(sky, band, clouds);
                sky = lerp(sky, _HP_SunDisc.rgb * 1.15, disc * (1.0 - clouds * 0.75));

                // The world's height fog over the sky: full at the horizon, thin overhead.
                float3 cam = GetCameraPositionWS();
                float horizonRun = 260.0 * (1.0 - saturate(y * 3.0));
                half f = (1.0 - exp(-HPFogDepth(cam, cam + dir * 1500.0, horizonRun))) * _HP_Fog0.a;
                sky = lerp(sky, HPFogColour(dir, 1500.0), f * 0.85);

                // Company Print: the sky is printed on the same paper.
                float2 px = HPPixel1080(i.positionCS.xy);
                if (_HP_Look.y > 0.001) sky *= 1.0 + HPPaper(px) * _HP_Look.w * _HP_Look.y;
                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
