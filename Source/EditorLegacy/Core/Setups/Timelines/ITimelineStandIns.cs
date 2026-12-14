namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>Keeps the entity each binding of a setup's timeline is previewed with, apart from the setup, which other levels share.</summary>
public interface ITimelineStandIns
{
    /// <summary>The entity kept for the binding, or null when none was chosen.</summary>
    TimelineChoice? Get(string setup, string timeline, string binding);

    void Set(string setup, string timeline, string binding, TimelineChoice choice);
}
