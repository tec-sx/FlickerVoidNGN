namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>A simulated joint chain: its joints, how it moves, how stiff and damped, its rate and the proxies it collides with.</summary>
public sealed class CharacterJiggle
{
    public List<string> Joints { get; set; } = [];

    public JiggleKind Kind { get; set; }

    /// <summary>The cone's or the hinge's half angle, in degrees.</summary>
    public float ConeAngle { get; set; } = 45;

    public float Damping { get; set; } = 2;

    public float Stiffness { get; set; } = 50;

    /// <summary>The pendulum's length in metres; zero takes each joint's own bone length.</summary>
    public float Length { get; set; }

    /// <summary>How many times a second the chain is simulated.</summary>
    public float Rate { get; set; } = 60;

    /// <summary>The proxy parts the chain collides with.</summary>
    public List<string> Collides { get; set; } = [];
}
