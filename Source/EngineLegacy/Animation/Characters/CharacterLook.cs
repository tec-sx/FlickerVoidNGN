namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>How the character looks and aims: the turning limits, each joint's share of the turn, the eyes and optional look poses.</summary>
public sealed class CharacterLook
{
    /// <summary>The most the look turns left or right, in degrees.</summary>
    public float Yaw { get; set; } = 80;

    /// <summary>The most the look turns up or down, in degrees.</summary>
    public float Pitch { get; set; } = 45;

    /// <summary>The joints that turn and each one's share of the turn.</summary>
    public Dictionary<string, float> Joints { get; set; } = [];

    /// <summary>The eye joints, which turn last; none when empty.</summary>
    public List<string> Eyes { get; set; } = [];

    /// <summary>A blend space of authored look poses used instead of turning joints; empty for none.</summary>
    public string Poses { get; set; } = "";
}
