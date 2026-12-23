// The Leaf master: painted clumps and blades in grey values, coloured by the part. The dark values of the paint lean cool and the light
// ones warm, each plant and each branch a little apart from the next; leaves turn and fall with the season; the inside of a crown lies
// in its own shade, and a tuft grows out of the ground's colour. The normal is the crown's, not the card's.

#include "Plant.hlsli"

// Seen against the sun, the rim of a crown and the tips of the grass are thin enough to let its light through: they turn their faces to
// it, and take the colour it has inside a leaf. Its shadow falls on them as on anything.
void GlowAgainstSun(FrameData frame, float3 scatter, VertexOutput input, inout Surface surface)
{
    float3 toSun = -frame.SunDirection;
    float3 toCamera = ToCamera(frame, input.WorldPosition);
    float against = saturate(dot(-toCamera, toSun) * 1.3 - 0.1);
    float rim = 1 - abs(dot(surface.Normal, toCamera));
    float through = against * against * rim * smoothstep(0.55, 1, input.Plant.x);
    surface.Normal = normalize(lerp(surface.Normal, toSun, 0.85 * through));
    surface.Albedo.rgb *= 1 + 2.2 * through * scatter;
}

Surface SurfaceOf(VertexOutput input, Draw draw, Material material, MasterParameters parameters)
{
    FrameData frame = LoadFrame(Scene.Frame);
    Surface surface = ReadSurface(input, draw, material);
    surface.KeepsNormal = true;
    FadeBeforeFocus(frame, draw, input);

    float chance = PlantChance(input.Center);
    if (parameters.RootBlend > 0)
    {
        chance = lerp(chance, MeadowPatch(input.Center.xz), 0.75);
    }

    float branch = frac(input.Plant.y * 7.13 + chance);
    if (branch < frame.LeafFall * parameters.Falls)
    {
        surface.Albedo.a = 0;
    }

    float3 luminance = float3(0.2126, 0.7152, 0.0722);
    float own = max(dot(draw.BaseColor.rgb * material.Tint, luminance), 1e-4);
    float value = dot(surface.Albedo.rgb, luminance) / own;
    float turned = saturate((frame.LeafTurn * (1 + parameters.Turns) - 0.6 * chance - 0.4 * branch) * 2.5) * step(1e-3, parameters.Turns * frame.LeafTurn);
    float3 autumn = parameters.Autumn * lerp(0.75, 1.25, branch);
    surface.Albedo.rgb = lerp(surface.Albedo.rgb, autumn * value, turned);
    surface.Albedo.rgb *= lerp(float3(0.82, 0.96, 1.16), float3(1.14, 1.03, 0.78), saturate(value * 1.4 - 0.4));
    surface.Albedo.rgb = VaryPlant(surface.Albedo.rgb, chance, parameters.Variation);
    surface.Albedo.rgb = VaryPlant(surface.Albedo.rgb, branch, parameters.Variation * 0.7);

    // The shade inside a crown is the sky's: cooler the deeper it is.
    surface.Albedo.rgb *= input.Plant.x * lerp(float3(0.7, 0.95, 1.25), 1, input.Plant.x);

    if (parameters.RootBlend > 0 && frame.GroundColor != None)
    {
        float2 place = (input.WorldPosition.xz - frame.GroundColorRect.xy) * frame.GroundColorRect.zw;
        float4 ground = Textures[frame.GroundColor].SampleLevel(Samplers[frame.ClampSampler], place, 0);
        float root = smoothstep(0, 1, (1 - input.Plant.x) / 0.45);
        float3 grown = ground.rgb * lerp(0.5 + 0.95 * value, 1, root);
        surface.Albedo.rgb = lerp(surface.Albedo.rgb, grown, lerp(0.45, 1, root) * parameters.RootBlend * ground.a);
    }

    GlowAgainstSun(frame, parameters.Scatter, input, surface);
    return surface;
}
