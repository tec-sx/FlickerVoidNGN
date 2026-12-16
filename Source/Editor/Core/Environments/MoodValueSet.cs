using System;
using System.Numerics;

using Straylight.Framework.Presentation.Direction.Moods;

namespace Straylight.Editor.Core.Environments;

/// <summary>The world light's values at one hour, as the Day dock shows them: the mood's defaults under what the environment draws.</summary>
public sealed class MoodValueSet
{
    private static readonly MoodSample Defaults = MoodSample.CreateDefaults();

    private readonly float[] _numbers = new float[MoodValues.FloatCount];

    public MoodValueSet()
    {
        Reset();
    }

    /// <summary>Every value back to the mood's default.</summary>
    public void Reset()
    {
        Array.Copy(Defaults.Numbers, _numbers, _numbers.Length);
    }

    public float GetNumber(MoodValueInfo info)
    {
        return _numbers[info.Offset];
    }

    public Vector3 GetColor(MoodValueInfo info)
    {
        int offset = info.Offset;
        return new Vector3(_numbers[offset], _numbers[offset + 1], _numbers[offset + 2]);
    }

    public void SetNumber(MoodValueInfo info, float value)
    {
        _numbers[info.Offset] = value;
    }

    public void SetColor(MoodValueInfo info, Vector3 value)
    {
        int offset = info.Offset;
        _numbers[offset] = value.X;
        _numbers[offset + 1] = value.Y;
        _numbers[offset + 2] = value.Z;
    }

    public void SetNumber(string name, float value)
    {
        MoodValueInfo? info = MoodValueInfo.Find(name);
        if (info is not null)
        {
            SetNumber(info, value);
        }
    }

    public void SetColor(string name, Vector3 value)
    {
        MoodValueInfo? info = MoodValueInfo.Find(name);
        if (info is not null)
        {
            SetColor(info, value);
        }
    }
}
