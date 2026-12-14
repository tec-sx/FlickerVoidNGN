using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Gameplay.Facts;

/// <summary>
/// The facts about the running game rather than its story, under <c>App</c>: what holds it paused (<c>App.Pause.Hub</c>), the input
/// contexts it holds, what blocks saving and which screen shows. They are written as the game runs, never saved, and kept through
/// loads and resets, so the debug panel shows the game's state beside the story's, and conditions can read it.
/// </summary>
public static class AppFacts
{
    public static readonly Tag Root = new("App");

    /// <summary>Whether a fact is an app fact.</summary>
    public static bool Contains(Tag fact) => fact.MatchesTag(Root);

    /// <summary>The app fact that shows a tag is held, such as <c>App.Pause.Hub</c> for the pause reason <c>Pause.Hub</c>.</summary>
    public static Tag Of(Tag tag) => new(Root.Name + "." + tag.Name);

    /// <summary>Sets the app fact of a tag to 1 while it is held, and removes it when it is let go.</summary>
    public static void Hold(IFactDatabase? facts, Tag tag, bool held)
    {
        if (facts is null || !tag.IsValid)
        {
            return;
        }

        Tag fact = Of(tag);
        if (held)
        {
            facts.SetFact(fact, 1);
        }
        else
        {
            facts.RemoveFact(fact);
        }
    }
}
