using System.Numerics;

using Straylight.Editor.Core.Environments;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Timelines;
using Straylight.Editor.Core.Curves;

namespace Straylight.Editor.Core.Tests.Environments;

public sealed class EnvironmentEditorViewModelTests
{
    private const float Precision = 1e-4f;

    private readonly EnvironmentEditorViewModelTestsBuilder _builder = new();

    [Fact]
    public void GroupsTheValuesAnEnvironmentDrawsUnderSunSkyFogWeatherAndGrade()
    {
        EnvironmentEditorViewModel editor = _builder.Build();

        editor.Groups.Select(group => group.Name).Should().Equal("Sun", "Sky", "Fog", "Weather", "Grade");
        IEnumerable<string> names = editor.Groups.SelectMany(group => group.Values).Select(value => value.Name);
        names.Should().Contain(["exposure", "fogColor", "rain", "sunAngle", "tint"]);
        names.Should().NotContain(["bloom", "sunDirection", "depthNearBurn"], "the lens's values and the sun's path are not the environment's to draw");
    }

    [Fact]
    public void ShowsEachValueAtTheCursorsHour()
    {
        EnvironmentEditorViewModel editor = _builder.Build();

        editor.Hour = 6;

        NumberFieldViewModel exposure = GetNumber(editor, "exposure");
        exposure.Value.Should().BeApproximately(0.6, Precision);

        editor.Hour = 12;

        exposure.Value.Should().BeApproximately(1, Precision);
    }

    [Fact]
    public void KeepsANumberWithinTheRangeOfItsValue()
    {
        EnvironmentEditorViewModel editor = _builder.Build();

        NumberFieldViewModel density = GetNumber(editor, "fogDensity");
        density.Value = 3;

        density.Should().BeOfType<RangedNumberFieldViewModel>();
        density.Maximum.Should().Be(0.2, "fog thicker than 0.2 a metre hides everything a few metres away");
        density.Value.Should().Be(0.2);
    }

    [Fact]
    public void MarksTheValuesTheEnvironmentDraws()
    {
        EnvironmentEditorViewModel editor = _builder.Build();

        editor.Find("exposure").IsDrawn.Should().BeTrue();
        editor.Find("fogColor").IsDrawn.Should().BeTrue();
        editor.Find("contrast").IsDrawn.Should().BeFalse();
    }

    [Fact]
    public void WritesAKeyAtTheSnappedHourWhenAValueIsEdited()
    {
        EnvironmentEditorViewModel editor = _builder.Build();
        editor.Hour = 6.1f;

        GetNumber(editor, "exposure").Value = 0.9;

        IReadOnlyList<CurveKey> keys = _builder.Environment.Numbers["exposure"].Keys;
        keys.Should().HaveCount(3);
        keys[1].Time.Should().Be(6);
        keys[1].Value.Should().BeApproximately(0.9f, Precision);
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void ReplacesTheKeyAlreadyAtThatHourKeepingItsMode()
    {
        EnvironmentEditorViewModel editor = _builder.Build();
        editor.Hour = 12;

        GetNumber(editor, "exposure").Value = 2;

        IReadOnlyList<CurveKey> keys = _builder.Environment.Numbers["exposure"].Keys;
        keys.Should().HaveCount(2);
        keys[1].Value.Should().Be(2);
        keys[1].Mode.Should().Be(CurveMode.Linear);
    }

    [Fact]
    public void StartsACurveForAValueTheEnvironmentDidNotDraw()
    {
        EnvironmentEditorViewModel editor = _builder.Build();
        editor.Hour = 18;

        GetNumber(editor, "contrast").Value = 1.4;

        _builder.Environment.Numbers["contrast"].Keys.Should().ContainSingle().Which.Time.Should().Be(18);
        editor.Find("contrast").IsDrawn.Should().BeTrue();
    }

    [Fact]
    public void WritesAColorKeyWhenAColorIsEdited()
    {
        EnvironmentEditorViewModel editor = _builder.Build();
        editor.Hour = 20;

        ColorFieldViewModel fog = (ColorFieldViewModel)editor.Find("fogColor").Field;
        fog.Color = new Vector3(0.1f, 0.1f, 0.2f);

        IReadOnlyList<ColorKey> keys = _builder.Environment.Colors["fogColor"].Keys;
        keys.Should().HaveCount(2);
        keys[1].Time.Should().Be(20);
        keys[1].Color.X.Should().BeApproximately(0.0103f, 1e-3f, "the field picks sRGB and the mood holds linear colors");
        keys[1].Color.Z.Should().BeApproximately(0.0331f, 1e-3f);
    }

    [Fact]
    public void ShowsTheSelectedNumbersAsCurvesAndColorsAsStrips()
    {
        EnvironmentEditorViewModel editor = _builder.Build();

        editor.Find("exposure").IsSelected = true;
        editor.Find("fogColor").IsSelected = true;

        editor.Curves.Tracks.Should().ContainSingle().Which.Name.Should().Be("exposure");
        editor.Curves.Active.Should().BeSameAs(editor.Curves.Tracks[0]);
        editor.ColorTracks.Should().ContainSingle().Which.Name.Should().Be("fogColor");

        editor.Find("exposure").IsSelected = false;

        editor.Curves.Tracks.Should().BeEmpty();
        editor.Curves.Active.Should().BeNull();
    }

    [Fact]
    public void TheLegendFollowsTheHourAndTheActiveTrackAcrossGroups()
    {
        EnvironmentEditorViewModel editor = _builder.Build();
        EnvironmentValueViewModel exposure = editor.Find("exposure");
        EnvironmentValueViewModel rain = editor.Find("rain");
        exposure.IsSelected = true;
        rain.IsSelected = true;
        editor.Find("fogColor").IsSelected = true;
        editor.SelectedGroup = editor.Groups[2];
        editor.Hour = 6;

        editor.ShownNumbers.Should().Equal(exposure, rain);
        exposure.Number.Value.Should().BeApproximately(0.6, Precision);
        exposure.IsActive.Should().BeFalse();
        rain.IsActive.Should().BeTrue();
        editor.ColorTracks[0].Label.Should().Be("Fog Color");

        editor.Curves.Active = editor.Curves.Tracks[0];
        exposure.IsActive.Should().BeTrue();
        rain.IsActive.Should().BeFalse();

        rain.IsSelected = false;
        editor.Hour = 12;

        editor.ShownNumbers.Should().ContainSingle().Which.Should().BeSameAs(exposure);
        exposure.Number.Value.Should().BeApproximately(1, Precision);
        exposure.IsActive.Should().BeTrue();
        rain.IsActive.Should().BeFalse();
        _builder.Edits.Should().Be(0);
    }

    [Fact]
    public void EachValueKnowsWhichShownCurveIsItsOwn()
    {
        EnvironmentEditorViewModel editor = _builder.Build();

        editor.Find("exposure").IsSelected = true;
        editor.Find("contrast").IsSelected = true;
        int second = editor.Find("contrast").TrackIndex;
        editor.Find("exposure").IsSelected = false;

        second.Should().Be(1);
        editor.Find("contrast").TrackIndex.Should().Be(0);
        editor.Find("exposure").TrackIndex.Should().Be(EnvironmentValueViewModel.NoTrack);
    }

    [Fact]
    public void StartsOnTheFirstGroupsTab()
    {
        EnvironmentEditorViewModel editor = _builder.Build();

        editor.SelectedGroup.Should().BeSameAs(editor.Groups[0]);
    }

    [Fact]
    public void WritesACurveEditedInTheViewToTheEnvironment()
    {
        EnvironmentEditorViewModel editor = _builder.Build();
        editor.Find("exposure").IsSelected = true;
        editor.Curves.Fit();

        editor.Curves.AddKey(180, 0);

        _builder.Environment.Numbers["exposure"].Keys.Should().HaveCount(3);
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void ShowsAFieldsEditOnTheShownCurve()
    {
        EnvironmentEditorViewModel editor = _builder.Build();
        editor.Find("exposure").IsSelected = true;
        editor.Hour = 18;

        GetNumber(editor, "exposure").Value = 0.5;

        editor.Curves.Tracks[0].Curve.Keys.Should().HaveCount(3);
    }

    [Fact]
    public void RemovesAValuesCurve()
    {
        EnvironmentEditorViewModel editor = _builder.Build();
        editor.Find("exposure").IsSelected = true;

        editor.RemoveCurve(editor.Find("exposure"));

        _builder.Environment.Numbers.Should().NotContainKey("exposure");
        editor.Find("exposure").IsDrawn.Should().BeFalse();
        editor.Find("exposure").IsSelected.Should().BeFalse();
        editor.Curves.Tracks.Should().BeEmpty();
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void PlaysTheHourOnAtItsSpeedAroundTheDay()
    {
        EnvironmentEditorViewModel editor = _builder.Build();
        editor.Hour = 22;
        editor.Speed = 2;
        editor.IsPlaying = true;

        editor.Advance(3);

        editor.Hour.Should().BeApproximately(4, Precision);
    }

    [Fact]
    public void HoldsTheHourWhileNotPlaying()
    {
        EnvironmentEditorViewModel editor = _builder.Build();
        editor.Hour = 22;

        editor.Advance(3);

        editor.Hour.Should().Be(22);
    }

    [Fact]
    public void ShowsTheHourAsAClock()
    {
        EnvironmentEditorViewModel editor = _builder.Build();

        editor.Hour = 6.5f;

        editor.HourText.Should().Be("06:30");
    }

    [Fact]
    public void ShowsTheHoursOfTheCurvesOnItsTimeline()
    {
        EnvironmentEditorViewModel editor = _builder.Build();

        editor.Timeline.Range.Should().BeSameAs(editor.Curves.Range.Time, "the ruler, the strips and the curves pan and zoom together");
        editor.Timeline.Scale.Should().BeOfType<HourScale>();
    }

    [Fact]
    public void KeepsTheHourAndTheTimelinesCursorTogether()
    {
        EnvironmentEditorViewModel editor = _builder.Build();

        editor.Hour = 6;
        editor.Timeline.Cursor.Should().Be(6);

        editor.Timeline.MoveCursor(26);
        editor.Hour.Should().Be(2, "the day goes round");
    }

    [Fact]
    public void PlaysAndStopsFromTheTransport()
    {
        EnvironmentEditorViewModel editor = _builder.Build();
        ITransport transport = editor;
        editor.Hour = 18;

        transport.TogglePlay();
        transport.IsPlaying.Should().BeTrue();
        transport.PositionText.Should().Be("18:00");
        transport.IsLooping.Should().BeTrue("the day always goes round");

        transport.Stop();
        transport.IsPlaying.Should().BeFalse();
    }

    private static NumberFieldViewModel GetNumber(EnvironmentEditorViewModel editor, string name)
    {
        return (NumberFieldViewModel)editor.Find(name).Field;
    }
}
