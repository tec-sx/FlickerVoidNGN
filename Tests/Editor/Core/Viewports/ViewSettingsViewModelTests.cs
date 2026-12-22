using System.Collections.Generic;
using System.ComponentModel;
using System.Numerics;
using System.Text.Json.Nodes;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Viewports;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Engine.Managers.Graphics.Rendering.Post;
using Straylight.Framework.Presentation.Direction.Moods;

namespace Straylight.Editor.Core.Tests.Viewports;

public sealed class ViewSettingsViewModelTests
{
    private readonly ViewSettingsViewModelTestsBuilder _builder = new ViewSettingsViewModelTestsBuilder();
    private readonly List<float> _exposures = new List<float>();

    [Fact]
    public void ShowsAFieldForEveryValueOfTheMood()
    {
        ViewSettingsViewModel settings = _builder.Build();

        List<string> labels = new List<string>();
        foreach (FieldViewModel field in settings.Fields)
        {
            labels.Add(field.Label);
        }

        labels.Should().HaveCount(MoodValues.Count);
        labels.Should().Contain(new string[] { "Sun Direction", "Exposure", "Tonemapper", "White Point" });
        labels[0].Should().Be("Sun Direction", "the fields keep the mood's own order");
    }

    [Fact]
    public void ShowsTheValuesTheMoodNamesAndTheEnginesDefaultsForTheRest()
    {
        ViewSettingsViewModel settings = _builder.WithValue("exposure", 1.5f).Build();

        Number(settings, "Exposure").Value.Should().Be(1.5);
        Number(settings, "Ambient").Value.Should().BeApproximately(new LightingMood().Ambient, 1e-6);
    }

    [Fact]
    public void PicksTheTonemapperFromItsValuesWithUncharted2First()
    {
        ViewSettingsViewModel settings = _builder.Build();

        EnumFieldViewModel tonemapper = Find<EnumFieldViewModel>(settings, "Tonemapper");

        tonemapper.Value.Should().Be(Tonemapper.Uncharted2);
        tonemapper.Options.Should().Contain(new object[] { Tonemapper.None, Tonemapper.Uncharted2, Tonemapper.Aces });
    }

    [Fact]
    public void EditsTheMoodInPlaceAsAMoodFileWritesIt()
    {
        ViewSettingsViewModel settings = _builder.Build();

        Number(settings, "Exposure").Value = 2;
        Find<EnumFieldViewModel>(settings, "Tonemapper").Value = Tonemapper.Aces;
        Find<ColorFieldViewModel>(settings, "Tint").Color = new Vector3(1, 0, 0);

        _builder.Mood["exposure"]!.GetValue<float>().Should().Be(2);
        _builder.Mood["tonemapper"]!.GetValue<string>().Should().Be("aces");
        _builder.Mood["tint"]!.ToJsonString().Should().Be("[1,0,0]", "a colour is written as three numbers, as the game reads it");
    }

    [Fact]
    public void RaisesEditedAfterEachChangeToTheMood()
    {
        ViewSettingsViewModel settings = _builder.Build();
        settings.Edited += KeepExposure;

        NumberFieldViewModel exposure = Number(settings, "Exposure");
        exposure.Value = 2;
        exposure.Value = 3;

        _exposures.Should().Equal(2, 3);
    }

    [Fact]
    public void AFileKeepsAnEditedValueWhenItGoesBackToItsDefault()
    {
        ViewSettingsViewModel settings = _builder.Build();

        Number(settings, "Fog Density").Value = 0.3;
        Number(settings, "Fog Density").Value = 0;

        _builder.Mood.ContainsKey("fogDensity").Should().BeTrue("a value set here overrides what lies under it, even at its default");
        _builder.Mood.ContainsKey("bloom").Should().BeFalse("a value never named or edited stays out, so what lies under the mood shows");
    }

    [Fact]
    public void TheDefaultMoodKeepsOnlyTheValuesThatDifferFromTheDefaults()
    {
        ViewSettingsViewModel settings = _builder.AsDefaultMood().Build();

        Number(settings, "Fog Density").Value = 0.3;
        bool named = _builder.Mood.ContainsKey("fogDensity");
        Number(settings, "Fog Density").Value = 0;

        named.Should().BeTrue();
        _builder.Mood.ContainsKey("fogDensity").Should().BeFalse();
    }

    [Fact]
    public void PicksColoursAndDirectionsByKindAndKeepsTheMoodsLimits()
    {
        ViewSettingsViewModel settings = _builder.Build();

        for (int value = 0; value < MoodValues.Count; value++)
        {
            MoodValueKindType kind = MoodValues.GetKind(value);
            if (kind == MoodValueKindType.Color)
            {
                settings.Fields[value].Should().BeOfType<ColorFieldViewModel>();
            }
            else if (kind == MoodValueKindType.Direction)
            {
                settings.Fields[value].Should().BeOfType<VectorFieldViewModel>();
            }
        }

        Number(settings, "Exposure").Maximum.Should().Be(8);
        Number(settings, "Fog Anisotropy").Minimum.Should().Be(-1);
        Number(settings, "Fog Density").Maximum.Should().Be(0.2, "the owner asked for a range where fog still shows something");
    }

    [Fact]
    public void GroupsEveryFieldOnceWithoutReorderingTheUnderlyingMood()
    {
        ViewSettingsViewModel settings = _builder.Build();
        List<FieldViewModel> grouped = new List<FieldViewModel>();
        foreach (ViewSettingsGroup group in settings.Groups)
        {
            Collect(group, grouped);
        }

        grouped.Should().OnlyHaveUniqueItems();
        grouped.Should().HaveCount(MoodValues.Count);
        foreach (FieldViewModel field in settings.Fields)
        {
            grouped.Should().Contain(field);
        }

        settings.Fields[MoodValues.SunShadowDistance].Unit.Should().Be("m");
        settings.Fields[MoodValues.SunDiscSize].Unit.Should().Be("°");
    }

    [Fact]
    public void SearchUsesFullNamesAndRestoresFoldsAcrossSuccessiveFilters()
    {
        ViewSettingsViewModel settings = _builder.Build();
        ViewSettingsGroup moon = FindGroup(settings, "Moon");
        ViewSettingsGroup sun = FindGroup(settings, "Sun");
        moon.IsExpanded = false;
        sun.IsExpanded = true;

        settings.SearchText = "  mOON   intensity ";
        moon.IsExpanded.Should().BeTrue();
        sun.IsVisible.Should().BeFalse();
        List<FieldViewModel> matches = new List<FieldViewModel>();
        Collect(moon, matches);
        matches.Should().Contain(settings.Fields[MoodValues.MoonIntensity]);
        matches.Should().NotContain(settings.Fields[MoodValues.MoonDirection]);
        settings.SearchText = "nothing here";
        settings.HasMatches.Should().BeFalse();
        settings.SearchText = "show canvas";
        FindGroup(settings, "General").ShowsCanvas.Should().BeTrue();
        settings.SearchText = "";
        moon.IsExpanded.Should().BeFalse();
        sun.IsExpanded.Should().BeTrue();
        sun.IsVisible.Should().BeTrue();
        _builder.Mood.Count.Should().Be(0);
    }

    [Fact]
    public void ChannelSearchOpensTheMatchingSwatchWithoutReplacingItsBrowsingState()
    {
        ViewSettingsViewModel settings = _builder.Build();
        ViewSettingsGroup moon = FindGroup(settings, "Moon");
        ViewSettingsRow color = moon.Rows[1];
        color.Field.Should().BeSameAs(settings.Fields[MoodValues.MoonColor]);
        settings.SearchText = "moon green";
        color.IsVisible.Should().BeTrue();
        color.IsRgbExpanded.Should().BeTrue();
        settings.SearchText = "";
        color.IsRgbExpanded.Should().BeFalse();

        color.IsRgbExpanded = true;
        settings.SearchText = "sky rgb";
        color.IsVisible.Should().BeFalse();
        settings.SearchText = "moon colour";
        color.IsRgbExpanded.Should().BeTrue();
        settings.SearchText = "";
        color.IsRgbExpanded.Should().BeTrue();
        _builder.Mood.Count.Should().Be(0);
    }

    [Fact]
    public void LinearChannelsSurvivePickerEchoAndRefreshWithoutClippingUntouchedChannels()
    {
        JsonArray source = new JsonArray(2.3456788f, 0.12345679f, -0.03125f);
        ViewSettingsViewModel settings = _builder.WithValue("moonColor", source).Build();
        ColorFieldViewModel moon = Find<ColorFieldViewModel>(settings, "Moon Color");
        int writes = 0;
        List<string?> changed = new List<string?>();
        void CountWrite()
        {
            writes++;
        }

        void Changed(object? sender, PropertyChangedEventArgs args)
        {
            changed.Add(args.PropertyName);
        }

        settings.Edited += CountWrite;
        moon.PropertyChanged += Changed;
        moon.Color = moon.Color;
        moon.R = moon.R;
        writes.Should().Be(0);
        moon.G = 0.12345678;
        writes.Should().Be(1);
        JsonArray written = _builder.Mood["moonColor"]!.AsArray();
        written[0]!.GetValue<float>().Should().Be(2.3456788f);
        written[1]!.GetValue<float>().Should().Be(0.12345678f);
        written[2]!.GetValue<float>().Should().Be(-0.03125f);
        changed.Should().Contain("G");

        changed.Clear();
        written[0] = 0.25f;
        written[2] = 4f;
        moon.Refresh();
        writes.Should().Be(1);
        changed.Should().Contain(new string[] { "R", "B", "Color" });
        moon.R.Should().Be(0.25);
        moon.B.Should().Be(4);
        moon.Color.Z.Should().Be(1);
        Vector3 picked = moon.Color;
        picked.X = 1;
        moon.Color = picked;
        moon.R.Should().Be(1);
        moon.B.Should().Be(4, "changing just red in the picker keeps the original high-range blue");
        writes.Should().Be(2);
    }

    private static ViewSettingsGroup FindGroup(ViewSettingsViewModel settings, string title)
    {
        foreach (ViewSettingsGroup group in settings.Groups)
        {
            if (group.Title == title)
            {
                return group;
            }
        }

        throw new KeyNotFoundException(title);
    }

    private static void Collect(ViewSettingsGroup group, List<FieldViewModel> fields)
    {
        foreach (ViewSettingsRow row in group.Rows)
        {
            if (row.IsVisible)
            {
                fields.Add(row.Field);
            }
        }

        foreach (ViewSettingsGroup child in group.Children)
        {
            Collect(child, fields);
        }
    }

    [Fact]
    public void PicksTheCanvasAmongTheTexturesAndTheFlareAmongTheFlares()
    {
        ViewSettingsViewModel settings = _builder.WithFiles("Paper.png", "Flares/Sun.slflare", "Moods/Day.slmood").Build();

        AssetFieldViewModel canvas = Find<AssetFieldViewModel>(settings, "Canvas");
        AssetFieldViewModel flare = Find<AssetFieldViewModel>(settings, "Flare");
        canvas.Picker.IsOpen = true;
        flare.Picker.IsOpen = true;

        canvas.Picker.Matches.Should().BeEquivalentTo(new string[] { "Paper.png" });
        flare.Picker.Matches.Should().BeEquivalentTo(new string[] { "Flares/Sun.slflare" });
    }

    private void KeepExposure()
    {
        float exposure = _builder.Mood["exposure"]!.GetValue<float>();
        _exposures.Add(exposure);
    }

    private static NumberFieldViewModel Number(ViewSettingsViewModel settings, string label)
    {
        return Find<NumberFieldViewModel>(settings, label);
    }

    private static T Find<T>(ViewSettingsViewModel settings, string label)
        where T : FieldViewModel
    {
        foreach (FieldViewModel field in settings.Fields)
        {
            if (field.Label == label)
            {
                return (T)field;
            }
        }

        throw new KeyNotFoundException(label);
    }
}
