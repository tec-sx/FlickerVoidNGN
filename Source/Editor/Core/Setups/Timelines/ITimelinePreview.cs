using FlickerVoid.Engine.Animation.Timelines;

namespace FlickerVoid.Editor.Core.Setups.Timelines;

/// <summary>Plays a setup's timeline on a copy of the level for the Timelines view, on the entities its bindings are shown with.</summary>
public interface ITimelinePreview
{
    /// <summary>The level's entities a binding of the source may be shown with: the characters playing the setup for its player, named entities else.</summary>
    IReadOnlyList<string> FindChoices(string setup, TimelineBindingSource source);

    /// <summary>The places on the level's entity of the name a clip may name: the entities nested under it, by name.</summary>
    IReadOnlyList<string> FindPlaces(string entity);

    /// <summary>The timeline as it plays at the request's time; null when it can't be played, such as with no entity for its player.</summary>
    TimelineShot? Show(TimelinePreviewRequest request);

    /// <summary>Lets go of the copy of the level, as the view is left; the next request makes it again.</summary>
    void Close();
}
