// Linear light and a display's own values (sRGB), each from 0 to 1.

#pragma once

float3 SrgbToLinear(float3 color)
{
    float3 low = color / 12.92;
    float3 high = pow((color + 0.055) / 1.055, 2.4);
    return lerp(low, high, step(0.04045, color));
}

float3 LinearToSrgb(float3 color)
{
    float3 low = color * 12.92;
    float3 high = (1.055 * pow(color, 1 / 2.4)) - 0.055;
    return lerp(low, high, step(0.0031308, color));
}
