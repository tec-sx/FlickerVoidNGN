using Straylight.Framework.Reading;

namespace Straylight.Framework.Rules;

/// <summary>
/// The condition "hour": the world's clock stands from one hour up to another, over midnight when the first is the later:
/// <c>{ "type": "hour", "from": 20, "to": 6 }</c>. It is asked again as the clock passes a whole hour.
/// </summary>
public sealed class HourIs : Condition
{
    public float From;
    public float To;

    private readonly WorldClock _clock;

    public HourIs(WorldClock clock)
    {
        _clock = clock;
    }

    public override bool Evaluate(in RuleContext context)
    {
        float hour = _clock.Hour;
        if (From <= To)
        {
            return hour >= From && hour < To;
        }

        return hour >= From || hour < To;
    }

    public static HourIs Read(FieldReader fields, WorldClock clock)
    {
        HourIs condition = new HourIs(clock);
        condition.From = fields.Number("from"u8, 0, 0, 24);
        condition.To = fields.Number("to"u8, 24, 0, 24);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }
}
