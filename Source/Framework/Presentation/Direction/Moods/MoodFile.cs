using System;
using System.Numerics;

namespace Straylight.Framework.Presentation.Direction.Moods;

/// <summary>
/// A mood, or a few values of one: read from a <c>.slmood</c> file (<c>{ "exposure": 1.2, "tint": [1, 0.9, 0.8], "tonemapper":
/// "aces" }</c>), read once and shared, or made in code by a writer that names its values (<see cref="Name"/>), sets them in
/// <see cref="Values"/> as often as it likes and tells the director. Laid over a mood with a weight, it moves only the values it
/// names that share of the way to its own. Pattern: Flyweight.
/// </summary>
public sealed class MoodFile
{
    public const string Extension = ".slmood";

    public readonly string Path;

    /// <summary>The values it names; the others are the Engine's defaults and are never laid.</summary>
    public readonly MoodSample Values;

    private int[] _numbers = new int[8];
    private int _numberCount;
    private int[] _directions = new int[4];
    private int _directionCount;
    private ulong _named0;
    private ulong _named1;

    public MoodFile(string path)
    {
        Path = path;
        Values = MoodSample.CreateDefaults();
    }

    /// <summary>How many values it names.</summary>
    public int Count
    {
        get
        {
            return BitOperations.PopCount(_named0) + BitOperations.PopCount(_named1);
        }
    }

    public bool Names(int value)
    {
        if (value < 64)
        {
            return (_named0 & (1UL << value)) != 0;
        }

        return (_named1 & (1UL << (value - 64))) != 0;
    }

    /// <summary>Marks the value as one the file sets, to what <see cref="Values"/> holds.</summary>
    public void Name(int value)
    {
        if (Names(value))
        {
            return;
        }

        if (value < 64)
        {
            _named0 |= 1UL << value;
        }
        else
        {
            _named1 |= 1UL << (value - 64);
        }

        int offset = MoodValues.GetOffset(value);
        int width = MoodValues.GetWidth(value);
        for (int i = 0; i < width; i++)
        {
            if (_numberCount == _numbers.Length)
            {
                Array.Resize(ref _numbers, _numbers.Length * 2);
            }

            _numbers[_numberCount] = offset + i;
            _numberCount++;
        }

        if (MoodValues.GetKind(value) == MoodValueKindType.Direction)
        {
            if (_directionCount == _directions.Length)
            {
                Array.Resize(ref _directions, _directions.Length * 2);
            }

            _directions[_directionCount] = value;
            _directionCount++;
        }
    }

    /// <summary>Moves the values it names the share of the way from the mood's to its own; a choice is taken from half on.</summary>
    public void Blend(MoodSample mood, float weight)
    {
        if (weight <= 0)
        {
            return;
        }

        float[] numbers = mood.Numbers;
        float[] own = Values.Numbers;
        for (int i = 0; i < _numberCount; i++)
        {
            int at = _numbers[i];
            numbers[at] += (own[at] - numbers[at]) * weight;
        }

        for (int i = 0; i < _directionCount; i++)
        {
            mood.Turn(_directions[i], Values);
        }

        if (weight < 0.5f)
        {
            return;
        }

        if (Names(MoodValues.Reflection))
        {
            mood.Reflection = Values.Reflection;
        }

        if (Names(MoodValues.Dirt))
        {
            mood.Dirt = Values.Dirt;
        }

        if (Names(MoodValues.Canvas))
        {
            mood.Canvas = Values.Canvas;
        }

        if (Names(MoodValues.Flare))
        {
            mood.Flare = Values.Flare;
        }

        if (Names(MoodValues.Tonemapper))
        {
            mood.Tonemapper = Values.Tonemapper;
        }
    }
}
