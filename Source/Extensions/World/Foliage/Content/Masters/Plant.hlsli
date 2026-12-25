// What a plant's bark and leaves share: each plant's own chance, its own tint, and its fading while it hides the view's focus.

#pragma once

// A number from 0 to 1 for a plant, by where it stands.
float PlantChance(float3 place)
{
    int2 cell = int2(floor(place.xz * 16));
    return HashToUnit(Hash(uint(cell.x) + Hash(uint(cell.y))));
}

// The same from 0 to 1 for a stretch of meadow some metres wide, so grass is told apart by the patch and not by the tuft.
float MeadowPatch(float2 place)
{
    float first = sin(place.x * 0.41 + 1.7 * sin(place.y * 0.23)) * sin(place.y * 0.37 + 1.3 * sin(place.x * 0.19));
    float second = sin(place.x * 1.13 + place.y * 0.71) * sin(place.y * 1.27 - place.x * 0.53);
    return saturate(0.5 + 0.4 * first + 0.18 * second);
}

// A plant a little warmer or cooler, lighter or darker than the next.
float3 VaryPlant(float3 color, float chance, float variation)
{
    float3 cast = lerp(float3(1.18, 1.0, 0.72), float3(0.84, 0.98, 1.22), frac(chance * 13.7));
    float3 varied = cast * lerp(0.82, 1.2, chance);
    return color * lerp(1, varied, saturate(variation * 3));
}

// Leaves out a share of the pixels, by interleaved gradient noise (Jimenez 2014), of what a plant has between the camera and the
// focus, as far across the picture as what the view is about reaches, and fewer and fewer over the 1.5 m round that.
void FadeBeforeFocus(FrameData frame, Draw draw, VertexOutput input)
{
    if (frame.Focus.w == 0 || draw.Sway.FadeTo >= 1)
    {
        return;
    }

    float3 gap = frame.Focus.xyz - input.WorldPosition;
    float3 view = -ToCamera(frame, input.WorldPosition);
    float nearer = dot(gap, view);
    float past = length(gap - view * nearer) - frame.Focus.w;
    float hides = (1 - smoothstep(0, 1.5, past)) * smoothstep(0, 0.5, nearer);
    float shown = lerp(1, draw.Sway.FadeTo, hides);
    float2 pixel = input.Position.xy;
    if (frame.NoiseFrame != None)
    {
        pixel += 5.588238 * (frame.NoiseFrame % 64);
    }

    if (frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))) >= shown)
    {
        discard;
    }
}
