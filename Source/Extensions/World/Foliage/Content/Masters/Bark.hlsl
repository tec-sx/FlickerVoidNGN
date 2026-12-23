// The Bark master: painted bark in grey values, coloured by the part, a little lighter or darker from plant to plant.

#include "Plant.hlsli"

Surface SurfaceOf(VertexOutput input, Draw draw, Material material, MasterParameters parameters)
{
    FrameData frame = LoadFrame(Scene.Frame);
    FadeBeforeFocus(frame, draw, input);
    Surface surface = ReadSurface(input, draw, material);
    float chance = PlantChance(input.Center);
    surface.Albedo.rgb = VaryPlant(surface.Albedo.rgb, chance, parameters.Variation) * input.Plant.x;
    return surface;
}
