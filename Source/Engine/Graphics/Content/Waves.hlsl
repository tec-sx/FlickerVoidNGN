// The surface of a lake, the sea and a river as sums of waves: the same as the Water extension's WaveFunction.cs and RiverRipple.cs,
// which whoever floats on it asks.

#pragma once

static const float TwoPi = 6.28318531;

// Mirrors WaterWaves: eight waves, four to a row.
struct Waves
{
    float4 DirectionX[2];
    float4 DirectionZ[2];
    float4 Number[2];
    float4 Frequency[2];
    float4 Amplitude[2];
    float4 Steepness[2];
    float4 Phase[2];
    float4 Geometric[2];
};

// The share of each wave that stands.
struct WaveShares
{
    float4 Of[2];
};

// Where water that rests at a place is moved to, which way it faces there (not a unit yet), and the share of its area it keeps.
struct WavePoint
{
    float3 Offset;
    float3 Normal;
    float Area;
};

// The highest a river's ripples stand, in metres.
static const float MostRipple = 0.15;

Waves LoadWaves(ByteAddressBuffer buffer, uint offset)
{
    Waves waves;
    for (uint half = 0; half < 2; half++)
    {
        uint at = offset + half * 16;
        waves.DirectionX[half] = buffer.Load<float4>(at);
        waves.DirectionZ[half] = buffer.Load<float4>(at + 32);
        waves.Number[half] = buffer.Load<float4>(at + 64);
        waves.Frequency[half] = buffer.Load<float4>(at + 96);
        waves.Amplitude[half] = buffer.Load<float4>(at + 128);
        waves.Steepness[half] = buffer.Load<float4>(at + 160);
        waves.Phase[half] = buffer.Load<float4>(at + 192);
        waves.Geometric[half] = buffer.Load<float4>(at + 224);
    }

    return waves;
}

// The share of the waves that stands over a depth.
float DepthShare(float depth, float dampDepth)
{
    return smoothstep(0, dampDepth, depth);
}

// The waves that move vertices so far apart: all of a mesh whose waves were chosen for it (0), and on a grid that grows coarser
// with the distance those longer than eight of its cells there, fading to none at four.
WaveShares MovingShares(Waves waves, float share, float cell)
{
    WaveShares shares;
    for (uint half = 0; half < 2; half++)
    {
        float4 felt = 1;
        if (cell > 0)
        {
            felt = saturate(TwoPi / (waves.Number[half] * cell * 4) - 1);
        }

        shares.Of[half] = share * waves.Geometric[half] * felt;
    }

    return shares;
}

// The waves a pixel can show: a wave that turns too far from one pixel to the next fades, and what its tilt would have spread
// comes back in `lost` (the mean square of a tilt), which widens the highlights instead.
WaveShares SeenShares(Waves waves, float share, float2 acrossX, float2 acrossY, out float lost)
{
    WaveShares shares;
    lost = 0;
    for (uint half = 0; half < 2; half++)
    {
        float4 turnX = abs(waves.DirectionX[half] * acrossX.x + waves.DirectionZ[half] * acrossX.y);
        float4 turnY = abs(waves.DirectionX[half] * acrossY.x + waves.DirectionZ[half] * acrossY.y);
        float4 turn = waves.Number[half] * max(turnX, turnY);
        float4 seen = 1 - smoothstep(0.6, 2.4, turn);
        float4 tilt = share * waves.Number[half] * waves.Amplitude[half];
        lost += dot(1 - seen * seen, tilt * tilt) * 0.5;
        shares.Of[half] = share * seen;
    }

    return shares;
}

WavePoint MoveWaves(Waves waves, WaveShares shares, float2 rest, float time)
{
    WavePoint result;
    result.Offset = 0;
    result.Normal = float3(0, 1, 0);
    float3 gatheredSum = 0;
    for (uint half = 0; half < 2; half++)
    {
        float4 directionX = waves.DirectionX[half];
        float4 directionZ = waves.DirectionZ[half];
        float4 number = waves.Number[half];
        float4 angle = number * (directionX * rest.x + directionZ * rest.y) - waves.Frequency[half] * time + waves.Phase[half];
        float4 sine;
        float4 cosine;
        sincos(angle, sine, cosine);
        float4 amplitude = waves.Amplitude[half] * shares.Of[half];
        float4 drawn = waves.Steepness[half] * amplitude;
        float4 slope = number * amplitude * sine;
        float4 gathered = number * drawn * cosine;
        result.Offset += float3(-dot(directionX * drawn, sine), dot(amplitude, cosine), -dot(directionZ * drawn, sine));
        result.Normal += float3(dot(slope, directionX), -dot(gathered, 1), dot(slope, directionZ));
        gatheredSum += float3(dot(gathered, directionX * directionX), dot(gathered, directionZ * directionZ), dot(gathered, directionX * directionZ));
    }

    result.Area = (1 - gatheredSum.x) * (1 - gatheredSum.y) - gatheredSum.z * gatheredSum.z;
    return result;
}

// How far over its course a river's water stands at a distance along it and a share across it, where it runs at the speed.
float RiverRipple(Waves waves, float ripple, float along, float across, float speed, float time)
{
    float sum = 0;
    for (uint half = 0; half < 2; half++)
    {
        float4 angle = waves.Number[half] * along - waves.Frequency[half] * time + waves.Phase[half];
        sum += dot(waves.Amplitude[half], sin(angle));
    }

    float height = min(ripple * speed * speed, MostRipple);
    return height * max(1 - across * across, 0) * sum;
}
