using FlickerVoid.Editor.Core.Setups.Timelines;
using FlickerVoid.Engine.Animation.Timelines;

namespace FlickerVoid.Editor.Core.Tests.Setups.Timelines;

/// <summary>A level with the protagonist playing the setup, the cellar door, its handle and two other interactables; it keeps what it was asked.</summary>
internal sealed class FakeTimelinePreview : ITimelinePreview
{
    public List<TimelinePreviewRequest> Requests { get; } = [];

    public int Closes { get; private set; }

    public IReadOnlyList<string> FindChoices(string setup, TimelineBindingSource source) => source switch
    {
        TimelineBindingSource.Player => ["Protagonist"],
        TimelineBindingSource.Target => ["Ale", "Cellar Door", "Cellar Key"],
        _ => ["Ale", "Cellar Door", "Cellar Key", "Innkeeper", "Protagonist"],
    };

    public IReadOnlyList<string> FindPlaces(string entity) => entity == "Cellar Door" ? ["Handle"] : [];

    public TimelineShot? Show(TimelinePreviewRequest request)
    {
        Requests.Add(request);
        return new TimelineShot([], [], [], [], System.Numerics.Vector3.Zero, 1.5f);
    }

    public void Close() => Closes++;
}
