using FlickerVoid.EditorLegacy.Persistence.Layout;
using FlickerVoid.EditorLegacy.Setups;

namespace FlickerVoid.EditorLegacy.Tests.Setups;

/// <summary>The stand-ins kept in an editor layout written to a file of its own, which a second layout reads again.</summary>
internal sealed class LayoutTimelineStandInsTestsBuilder : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"StandIns{Guid.NewGuid():N}");

    public string File => Path.Combine(_folder, "Layout.json");

    public LayoutTimelineStandIns Build()
    {
        EditorLayout layout = new(File);
        return new LayoutTimelineStandIns(() => layout);
    }

    public LayoutTimelineStandIns BuildWithoutLayout() => new(static () => null);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }
}
