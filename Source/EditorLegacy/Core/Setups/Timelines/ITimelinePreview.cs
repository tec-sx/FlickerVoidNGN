using FlickerVoid.EngineLegacy.Animation.Timelines;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>Plays a setup's timeline on a copy of the level for the Timelines view, on the entities its bindings are shown with.</summary>
public interface ITimelinePreview
{
    /// <summary>
    /// The level's entities and spawned parts that fit the binding: the characters playing the setup for its player, those of the
    /// kind it accepts for its target (any kind when it names none), and the one it names for a named one.
    /// </summary>
    IReadOnlyList<TimelineChoice> FindChoices(string setup, TimelineBinding binding);

    /// <summary>The names a clip may give as places on the chosen entity besides its roles and joints: the entities nested under it.</summary>
    IReadOnlyList<string> FindPlaces(TimelineChoice entity);

    /// <summary>The timeline as it plays at the request's time; null when it can't be played, such as with no entity for its player.</summary>
    TimelineShot? Show(TimelinePreviewRequest request);

    /// <summary>Lets go of the copy of the level, as the view is left; the next request makes it again.</summary>
    void Close();
}
