using FlickerVoid.EditorLegacy.Core.Setups;

namespace FlickerVoid.EditorLegacy.Core.Tests.Setups;

public sealed class SetupEditorViewModelTests
{
    [Fact]
    public void TheTimelinesViewsSecondTabIsTheTimelinesOwn()
    {
        SetupEditorViewModelTestsBuilder builder = new();
        SetupEditorViewModel editor = builder.Build();
        editor.SideTab = 1;

        editor.IsTimelines = true;

        editor.SetupTab.Should().Be("Timeline");
        editor.ShowsTimeline.Should().BeTrue();
        editor.ShowsSetup.Should().BeFalse();

        editor.IsStates = true;

        editor.SetupTab.Should().Be("Setup");
        editor.ShowsSetup.Should().BeTrue();
        editor.ShowsTimeline.Should().BeFalse();
    }

    [Fact]
    public void TheClipTabShowsTheSelectedClipsKind()
    {
        SetupEditorViewModelTestsBuilder builder = new();
        SetupEditorViewModel editor = builder.Build();
        editor.IsTimelines = true;
        editor.SelectionIcon.Should().Be("Film");

        builder.SelectWarp(editor);

        editor.SelectionTab.Should().Be("Clip");
        editor.SelectionIcon.Should().Be("Target");
    }
}
