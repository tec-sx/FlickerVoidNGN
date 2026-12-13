namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>An IK handle: a chain of joints from a root to an end and how it is solved.</summary>
public sealed class CharacterLimb
{
    public string Root { get; set; } = "";

    public string End { get; set; } = "";

    public IkSolver Solver { get; set; } = IkSolver.TwoBone;
}
