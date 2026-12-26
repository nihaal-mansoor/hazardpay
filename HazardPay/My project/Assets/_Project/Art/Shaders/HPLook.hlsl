// Hazard Pay look (docs/POLISH-PLAN.md, Pass 1): what every world shader shares.
//   - height fog with a distance tint and sun glow (replaces Unity's flat exponential fog in our shaders);
//   - the art style switch (_HP_Look: A "Rust Belt Dusk", B "Company Print", C "Tallow Noir");
//   - print helpers for B: a halftone dot screen and paper grain (world surfaces and the sky only, never text or UI);
//   - small noise helpers.
// All globals are set from code: Core/DayCycle.cs (fog, sky, rim, wax), Core/ArtStyle.cs (style).
#ifndef HP_LOOK_INCLUDED
#define HP_LOOK_INCLUDED

// x density at the base height, y height falloff (1/m), z base height (m), w uniform density (per m)
float4 _HP_FogP;
// rgb far / horizon colour, a overall strength (0 = no fog)
float4 _HP_Fog0;
// rgb near tint, a distance (m) over which the tint turns into the far colour
float4 _HP_Fog1;
// rgb glow in the fog toward the sun (or moon), a sharpness
float4 _HP_FogSun;
// xyz direction toward the sun / moon
float4 _HP_SunDir;
// x style index, y print amount (B), z noir amount (C), w paper grain strength
float4 _HP_Look;
// rgb halftone ink (the darkest band's colour in B), a dot cell size in pixels at 1080p
float4 _HP_ShadowInk;
// rgb rim colour (the sky behind silhouettes), a strength
float4 _HP_Rim;
// rgb wax glow tint, a strength
float4 _HP_Wax;

float HPHash12(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float2 HPHash22(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

float HPNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(HPHash12(i), HPHash12(i + float2(1, 0)), u.x),
                lerp(HPHash12(i + float2(0, 1)), HPHash12(i + float2(1, 1)), u.x), u.y);
}

float HPFbm(float2 p)
{
    float s = 0.0, a = 0.5;
    [unroll] for (int k = 0; k < 4; k++)
    {
        s += a * HPNoise(p);
        p = p * 2.03 + 17.1;
        a *= 0.5;
    }
    return s;
}

// ---------------------------------------------------------------------------------------------------------------
// Height fog. Density falls off with height (dense in hollows, thin up high), integrated exactly along the ray from
// the camera, plus a thin uniform part so the far distance always dissolves. By true distance, so turning your head
// never changes it.
// ---------------------------------------------------------------------------------------------------------------
float HPFogDepth(float3 cam, float3 p, float uniformDistance)
{
    float b = _HP_FogP.y;
    float h0 = _HP_FogP.z;
    float cy = max(cam.y, h0 - 6.0);
    float py = max(p.y, h0 - 6.0);
    float d = distance(p, cam);
    float k = b * (py - cy);
    float along = abs(k) > 0.001 ? (1.0 - exp(-k)) / k : 1.0 - 0.5 * k;
    return _HP_FogP.x * exp(-b * (cy - h0)) * d * along + _HP_FogP.w * uniformDistance;
}

half3 HPFogColour(float3 dir, float d)
{
    half3 c = lerp(_HP_Fog1.rgb, _HP_Fog0.rgb, saturate(d / max(_HP_Fog1.a, 1.0)));
    half s = pow(saturate(dot(dir, _HP_SunDir.xyz)), max(_HP_FogSun.a, 1.0));
    return c + _HP_FogSun.rgb * s;
}

// How much fog covers a point (0 clear .. 1 fully fogged). resist: 1 = shines through (creature eyes).
half HPFogAmount(float3 positionWS)
{
    float3 cam = GetCameraPositionWS();
    float d = distance(positionWS, cam);
    return (1.0 - exp(-HPFogDepth(cam, positionWS, d))) * _HP_Fog0.a;
}

half3 HPApplyFog(half3 colour, float3 positionWS, half resist)
{
    float3 cam = GetCameraPositionWS();
    float3 v = positionWS - cam;
    float d = max(length(v), 0.0001);
    half f = HPFogAmount(positionWS) * (1.0 - resist);
    return lerp(colour, HPFogColour(v / d, d), f);
}

// Additive things (sparks, lamp beams) fade to nothing in fog instead of turning fog-coloured.
half HPFogVisibility(float3 positionWS)
{
    return 1.0 - HPFogAmount(positionWS);
}

// ---------------------------------------------------------------------------------------------------------------
// Company Print (style B)
// ---------------------------------------------------------------------------------------------------------------

// Screen pixel position normalised to a 1080p screen, so dots and paper look the same at every resolution.
float2 HPPixel1080(float2 positionCSxy)
{
    return positionCSxy * (1080.0 / max(_ScreenParams.y, 1.0));
}

// A 45-degree dot screen. coverage 0..1 is the share of ink; returns 1 where the ink dot is.
half HPHalftone(float2 px1080, half coverage, float cell)
{
    float2 r = float2(px1080.x + px1080.y, px1080.x - px1080.y) * 0.70710678 / cell;
    float2 f = frac(r) - 0.5;
    float d = length(f) * cell;
    float rad = sqrt(saturate(coverage) * 0.3183) * cell;
    float aa = 0.75 * (1080.0 / max(_ScreenParams.y, 1.0)); // about one real pixel
    return saturate((rad - d) / aa + 0.5) * step(0.02, coverage);
}

// Paper: long fibres, a soft cloudy tooth and a fine speckle. -0.5..0.5 around 0.
half HPPaper(float2 px1080)
{
    float fibres = HPNoise(px1080 * float2(0.31, 0.055)) * 0.45 + HPNoise(px1080 * float2(0.06, 0.27) + 13.7) * 0.25;
    float tooth = HPNoise(px1080 * 0.012 + 3.1) * 0.15;
    float speck = HPHash12(floor(px1080 * 0.75)) * 0.15;
    return fibres + tooth + speck - 0.5;
}

#endif
