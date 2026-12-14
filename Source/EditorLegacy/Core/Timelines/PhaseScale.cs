using System.Globalization;

namespace FlickerVoid.EditorLegacy.Core.Timelines;

/// <summary>A blend space's phase, from 0 to 1 and round again, labelled at round steps as seconds are.</summary>
public sealed class PhaseScale : ITimeScale
{
    private readonly SecondScale _steps = new();

    public string Unit => "phase";

    public double? Period => 1;

    public void GetTicks(TimeRange range, List<TimeTick> ticks)
    {
        _steps.GetTicks(range, ticks);
        for (int tick = 0; tick < ticks.Count; tick++)
        {
            if (ticks[tick].Label is not null)
            {
                ticks[tick] = ticks[tick] with { Label = Format(ticks[tick].Time) };
            }
        }
    }

    public double GetSnapStep(TimeRange range) => _steps.GetSnapStep(range);

    public string Format(double time) => time.ToString("0.0#", CultureInfo.InvariantCulture);
}
