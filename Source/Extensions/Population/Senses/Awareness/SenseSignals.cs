using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Awareness;

/// <summary>The tags state trees meet the senses by: the signals they are sent and the keys their values are written under.</summary>
internal sealed class SenseSignals
{
    public readonly Tag Subject;
    public readonly Tag Point;
    public readonly Tag Lost;
    public readonly Tag Calm;

    private readonly Tag _curious;
    private readonly Tag _suspicious;
    private readonly Tag _sure;

    public SenseSignals(TagRegistry tags)
    {
        Subject = tags.Declare("Senses.Subject");
        Point = tags.Declare("Senses.Point");
        Lost = tags.Declare("Senses.Lost");
        Calm = tags.Declare("Senses.Calm");
        _curious = tags.Declare("Senses.Curious");
        _suspicious = tags.Declare("Senses.Suspicious");
        _sure = tags.Declare("Senses.Sure");
    }

    public Tag Get(AwarenessType stage)
    {
        switch (stage)
        {
            case AwarenessType.Curious:
                return _curious;
            case AwarenessType.Suspicious:
                return _suspicious;
            case AwarenessType.Sure:
                return _sure;
            default:
                return Tag.None;
        }
    }
}
