using System;
using System.Numerics;

namespace Straylight.Extensions.Terrain.Ground;

/// <summary>
/// The colours a ground's layers have at the time of the year: from their own over autumn's to winter's, as the mood's leaves turn and
/// fall. The year is followed in steps, so a slow autumn seldom makes a tile again.
/// </summary>
internal sealed class TerrainSeason
{
    /// <summary>How much of a layer's own light a colour may give back, as the ground's master unpacks it.</summary>
    public const float MostShare = 16;

    private const float Steps = 32;

    // A jump of so many steps is another day, not the year going on, and is shown at once.
    private const float JumpSteps = 4;

    private static readonly Vector3 _luminance = new Vector3(0.2126f, 0.7152f, 0.0722f);

    private readonly Vector3[] _colors = new Vector3[TerrainHead.MostLayers];
    private readonly uint[] _texels = new uint[TerrainHead.MostLayers];
    private int _count;
    private float _turned;
    private float _fallen;

    /// <summary>Each layer's mean colour now, linear.</summary>
    public ReadOnlySpan<Vector3> Colors
    {
        get
        {
            return new ReadOnlySpan<Vector3>(_colors, 0, _count);
        }
    }

    /// <summary>
    /// What the master colours each layer's paint with: the season's colour for a paint of light 1, its square root over
    /// <see cref="MostShare"/>, and how much of the paint's own colour has gone.
    /// </summary>
    public ReadOnlySpan<uint> Texels
    {
        get
        {
            return _texels;
        }
    }

    /// <summary>Goes to a time of the year, both from 0 to 1; whether a layer's colour changed, and whether by a jump.</summary>
    public bool Follow(ReadOnlySpan<TerrainLayer> layers, float leafTurn, float leafFall, out bool isJump)
    {
        float turned = MathF.Round(leafTurn * Steps);
        float fallen = MathF.Round(leafFall * Steps);
        isJump = MathF.Abs(turned - _turned) + MathF.Abs(fallen - _fallen) >= JumpSteps;
        if (turned == _turned && fallen == _fallen)
        {
            return false;
        }

        _turned = turned;
        _fallen = fallen;
        bool changes = false;
        for (int i = 0; i < layers.Length; i++)
        {
            changes = changes || layers[i].Autumn != layers[i].Color || layers[i].Winter != layers[i].Color;
        }

        if (changes)
        {
            Color(layers);
        }

        return changes;
    }

    /// <summary>Takes the layers' colours at the time of the year it is.</summary>
    public void Color(ReadOnlySpan<TerrainLayer> layers)
    {
        _count = layers.Length;
        float turned = _turned / Steps;
        float fallen = _fallen / Steps;
        for (int i = 0; i < layers.Length; i++)
        {
            ref readonly TerrainLayer layer = ref layers[i];
            float autumn = turned * (1 - fallen);
            if (layer.Autumn == layer.Color)
            {
                autumn = 0;
            }

            float winter = fallen;
            if (layer.Winter == layer.Color)
            {
                winter = 0;
            }

            float gone = autumn + winter;
            Vector3 season = (layer.Autumn * autumn) + (layer.Winter * winter);
            _colors[i] = (layer.Color * (1 - gone)) + season;
            _texels[i] = 0;
            if (gone > 0)
            {
                float light = MathF.Max(Vector3.Dot(layer.Color, _luminance), 0.001f);
                Vector3 share = Vector3.SquareRoot(Vector3.Clamp(season / (gone * light * MostShare), Vector3.Zero, Vector3.One));
                Vector4 bytes = (new Vector4(share, gone) * 255) + new Vector4(0.5f);
                _texels[i] = (uint)bytes.X | ((uint)bytes.Y << 8) | ((uint)bytes.Z << 16) | ((uint)bytes.W << 24);
            }
        }
    }
}
