using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Engine.Managers.Graphics.Rendering.Post;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Viewports;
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
    public void PicksColoursAndLimitsAsTheOldMoodsAttributesDidAndFogDensitysOwn()
    {
        ViewSettingsViewModel settings = _builder.Build();

        Find<FieldViewModel>(settings, "Tint").Should().BeOfType<ColorFieldViewModel>();
        Find<FieldViewModel>(settings, "Sun Color").Should().BeOfType<VectorFieldViewModel>("only the fog, beam, haze, vignette and tint were colour fields");
        Number(settings, "Exposure").Maximum.Should().Be(8);
        Number(settings, "Fog Anisotropy").Minimum.Should().Be(-1);
        Number(settings, "Fog Density").Maximum.Should().Be(0.2, "the owner asked for a range where fog still shows something");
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
