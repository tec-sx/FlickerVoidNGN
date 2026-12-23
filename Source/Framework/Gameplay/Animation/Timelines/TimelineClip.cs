using System;
using System.Text.Json;
using Straylight.Framework.Animation.Graphs;

namespace Straylight.Framework.Animation.Timelines;

/// <summary>A clip on a timeline's lane: when it starts and how long it lasts, in seconds, and how it blends in and out.</summary>
public abstract class TimelineClip
{
    public float Start;

    public float Length = 1;

    public float BlendIn = 0.1f;

    public float BlendOut = 0.1f;

    public FadeCurve Curve = FadeCurve.Ease;

    public float End
    {
        get
        {
            return Start + Length;
        }
    }

    /// <summary>The place it warps to, looks at or reaches for; null for a clip of another kind.</summary>
    public virtual TimelinePlace? Place
    {
        get
        {
            return null;
        }
    }

    /// <summary>How much the clip counts at <paramref name="time"/>: rising over its blend in and falling over its blend out, 0 outside it.</summary>
    public float WeightAt(float time)
    {
        if (time < Start || time >= End)
        {
            return 0;
        }

        float weight = 1;
        if (BlendIn > 0)
        {
            weight = MathF.Min(weight, (time - Start) / BlendIn);
        }

        if (BlendOut > 0)
        {
            weight = MathF.Min(weight, (End - time) / BlendOut);
        }

        weight = Math.Clamp(weight, 0, 1);
        if (Curve == FadeCurve.Ease)
        {
            return Ease.InOut(weight);
        }

        return weight;
    }

    /// <summary>How much the clip counts at <paramref name="time"/> when it lasts on past its end: rising over its blend in and never falling.</summary>
    public float WeightHeldAt(float time)
    {
        if (time < Start)
        {
            return 0;
        }

        float weight = 1;
        if (BlendIn > 0)
        {
            weight = Math.Clamp((time - Start) / BlendIn, 0, 1);
        }

        if (Curve == FadeCurve.Ease)
        {
            return Ease.InOut(weight);
        }

        return weight;
    }

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Start = reader.ReadFloat(data, "start", Start);
        Length = reader.ReadFloat(data, "length", Length);
        BlendIn = reader.ReadFloat(data, "blendIn", BlendIn);
        BlendOut = reader.ReadFloat(data, "blendOut", BlendOut);
        Curve = reader.ReadEnum(data, "curve", Curve);
        ReadFields(data, reader);
    }

    /// <summary>Reads the fields a kind of timelineClip adds.</summary>
    protected virtual void ReadFields(JsonElement data, AnimationReader reader)
    {
    }
}
