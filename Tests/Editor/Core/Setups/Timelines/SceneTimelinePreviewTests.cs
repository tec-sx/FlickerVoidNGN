using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Editor.Core.Tests.Setups.Timelines;

[Collection(Straylight.Editor.Tests.GameCollection.Name)]
public sealed class SceneTimelinePreviewTests : IDisposable
{
    private readonly SceneTimelinePreviewTestsBuilder _builder = new SceneTimelinePreviewTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void OffersTheEntityANamedBindingNames()
    {
        using SceneTimelinePreview preview = _builder.Build();
        TimelineBinding bell = SceneTimelinePreviewTestsBuilder.MakeFile().Timelines[SceneTimelinePreviewTestsBuilder.Timeline].Bindings[1];

        IReadOnlyList<TimelineChoice> choices = preview.FindChoices(SceneTimelinePreviewTestsBuilder.Setup, bell);

        choices.Should().ContainSingle().Which.Entity.Should().Be("Bell");
    }

    [Fact]
    public void OffersNoPlayerWhereNothingPlaysTheSetup()
    {
        using SceneTimelinePreview preview = _builder.Build();
        TimelineBinding keeper = SceneTimelinePreviewTestsBuilder.MakeFile().Timelines[SceneTimelinePreviewTestsBuilder.Timeline].Bindings[0];

        IReadOnlyList<TimelineChoice> choices = preview.FindChoices(SceneTimelinePreviewTestsBuilder.Setup, keeper);

        choices.Should().BeEmpty();
    }

    [Fact]
    public void ShowsNothingWhenThePlayerChosenIsNotAnimated()
    {
        using SceneTimelinePreview preview = _builder.Build();
        TimelinePreviewRequest request = SceneTimelinePreviewTestsBuilder.MakeRequest("Crate");

        TimelineShot? shot = preview.Show(request);

        shot.Should().BeNull();
        preview.Played.Should().BeNull("a copy that can't play the timeline is let go");
    }

    [Fact]
    public void ShowsNothingForATimelineTheSetupLacks()
    {
        using SceneTimelinePreview preview = _builder.Build();
        TimelinePreviewRequest request = SceneTimelinePreviewTestsBuilder.MakeRequest("Crate") with { Timeline = "Wave" };

        TimelineShot? shot = preview.Show(request);

        shot.Should().BeNull();
    }
}
