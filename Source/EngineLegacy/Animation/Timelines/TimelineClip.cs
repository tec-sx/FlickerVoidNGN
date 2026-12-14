using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Animation.Graphs;

namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>A clip on a timeline's lane: when it starts and how long it lasts, in seconds, and how it blends in and out.</summary>
public abstract class TimelineClip
{
    public float Start { get; set; }

    public float Length { get; set; } = 1;

    public float BlendIn { get; set; } = 0.1f;

    public float BlendOut { get; set; } = 0.1f;

    public FadeCurve Curve { get; set; } = FadeCurve.Ease;

    [JsonIgnore]
    public float End => Start + Length;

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
}
