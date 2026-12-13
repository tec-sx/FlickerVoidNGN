namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>A state machine of a setup: the scope it plays into, the state it starts in, its states, groups of them, the transitions between them and notes on them.</summary>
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

    /// <summary>Notes on the machine's canvas in the setup editor.</summary>
    public List<SetupComment> Comments { get; set; } = [];
}
