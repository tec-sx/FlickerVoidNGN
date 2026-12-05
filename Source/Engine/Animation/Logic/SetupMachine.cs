namespace FlickerVoid.Engine.Animation.Logic;

/// <summary>A state machine of a setup: the scope it plays into, the state it starts in, its states, groups of them and the transitions between them.</summary>
public sealed class SetupMachine
{
    /// <summary>The scope the machine plays into; empty is the scope of the machine's own name.</summary>
    public string Scope { get; set; } = "";

    /// <summary>The state it starts in; empty is the first.</summary>
    public string Entry { get; set; } = "";

    public Dictionary<string, SetupState> States { get; set; } = [];

    /// <summary>Named groups of states, which transitions leave as one (<c>Ground</c>: Idle and Move).</summary>
    public Dictionary<string, List<string>> Groups { get; set; } = [];

    public List<SetupTransition> Transitions { get; set; } = [];
}
