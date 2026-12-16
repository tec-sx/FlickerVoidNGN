using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>A state machine of a setup: the scope it plays into, the state it starts in, its states, groups of them and the transitions between them.</summary>
public sealed class SetupMachine : IAnimationData
{
    /// <summary>The scope the machine plays into; empty is the scope of the machine's own name.</summary>
    public string Scope = "";

    /// <summary>The state it starts in; empty is the first.</summary>
    public string Entry = "";

    public Dictionary<string, SetupState> States = new Dictionary<string, SetupState>();

    /// <summary>Named groups of states, which transitions leave as one (<c>Ground</c>: Idle and Move).</summary>
    public Dictionary<string, List<string>> Groups = new Dictionary<string, List<string>>();

    public List<SetupTransition> Transitions = new List<SetupTransition>();

    /// <summary>Notes a tool shows on the machine's canvas; the game ignores them.</summary>
    public List<SetupComment> Comments = new List<SetupComment>();

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Scope = reader.ReadString(data, "scope", Scope);
        Entry = reader.ReadString(data, "entry", Entry);
        States = reader.ReadObjectMap(data, "states", States);
        Groups = reader.ReadStringListMap(data, "groups", Groups);
        Transitions = reader.ReadObjects(data, "transitions", Transitions);
        Comments = reader.ReadObjects(data, "comments", Comments);
    }
}
