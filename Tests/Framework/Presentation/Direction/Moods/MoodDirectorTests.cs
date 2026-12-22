using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Engine.Managers.Graphics.Rendering.Post;
using Straylight.Framework.Presentation.Direction.Moods;

namespace Straylight.Framework.Presentation.Direction.Tests.Moods;

public sealed class MoodDirectorTests
{
    private readonly MoodDirector _moods = new MoodDirector();

    [Fact]
    public void WithNothingLaidTheMoodIsTheEnginesDefaults()
    {
        _moods.Update(0.1f);

        _moods.Current.Ambient.Should().Be(new LightingMood().Ambient);
        _moods.Current.Exposure.Should().Be(1);
    }

    [Fact]
    public void ALayerMovesOnlyTheValuesItNamesItsWeightOfTheWay()
    {
        MoodFile dark = Mood(MoodValues.Exposure, 0.5f);

        _moods.AddLayer(dark, 0.5f, MoodDirector.StoryPriority, 0);
        _moods.Update(0.1f);

        _moods.Current.Exposure.Should().BeApproximately(0.75f, 1e-5f);
        _moods.Current.Ambient.Should().Be(new LightingMood().Ambient);
    }

    [Fact]
    public void ALayersWeightComesInOverItsSecondsAndARemovedLayerFadesOutFirst()
    {
        MoodFile dark = Mood(MoodValues.Exposure, 0);
        MoodLayerHandle layer = _moods.AddLayer(dark, 1, MoodDirector.StoryPriority, 1);

        _moods.Update(0.5f);
        _moods.Current.Exposure.Should().BeApproximately(0.5f, 1e-5f);
        _moods.Update(0.5f);
        _moods.Current.Exposure.Should().BeApproximately(0, 1e-5f);

        _moods.RemoveLayer(layer, 2);
        _moods.IsLayer(layer).Should().BeFalse("a removed layer's handle is stale at once");
        _moods.Update(1);
        _moods.Current.Exposure.Should().BeApproximately(0.5f, 1e-5f);
        _moods.LayerCount.Should().Be(1);
        _moods.Update(1);
        _moods.Current.Exposure.Should().BeApproximately(1, 1e-5f);
        _moods.LayerCount.Should().Be(0);
    }

    [Fact]
    public void LayersLieByPriorityAndOfTwoAtOneTheLaterLiesOver()
    {
        _moods.AddLayer(Mood(MoodValues.Exposure, 3), 1, MoodDirector.AreaPriority, 0);
        _moods.AddLayer(Mood(MoodValues.Exposure, 2), 1, MoodDirector.ScenePriority, 0);
        _moods.Update(0);
        _moods.Current.Exposure.Should().Be(3);

        _moods.AddLayer(Mood(MoodValues.Exposure, 4), 1, MoodDirector.AreaPriority, 0);
        _moods.Update(0);
        _moods.Current.Exposure.Should().Be(4);
    }

    [Fact]
    public void AWriterChangesItsOwnLayerAndMarksIt()
    {
        MoodFile light = Mood(MoodValues.Ambient, 0.2f);
        _moods.AddLayer(light, 1, MoodDirector.WorldPriority, 0);
        _moods.Update(0);
        long builds = _moods.Builds;

        light.Values.SetNumber(MoodValues.Ambient, 0.6f);
        _moods.Update(0.1f);
        float unmarked = _moods.Current.Ambient;
        _moods.MarkChanged();
        _moods.Update(0.1f);

        unmarked.Should().BeApproximately(0.2f, 1e-6f, "nothing is built in a frame where nothing was marked");
        _moods.Current.Ambient.Should().BeApproximately(0.6f, 1e-6f);
        _moods.Builds.Should().Be(builds + 1);
    }

    [Fact]
    public void TheLensFinishesThePictureOverEveryLayer()
    {
        _moods.AddLayer(Mood(MoodValues.Bloom, 0.2f), 1, MoodDirector.CameraPriority, 0);
        MoodFile lensValues = Mood(MoodValues.Bloom, 0.9f);
        lensValues.Values.SetNumber(MoodValues.VignetteIntensity, 0.4f);
        lensValues.Name(MoodValues.VignetteIntensity);

        _moods.SetLens(new Lens(lensValues), 0);
        _moods.Update(0);

        _moods.Current.Bloom.Should().Be(0.9f);
        _moods.Current.VignetteIntensity.Should().Be(0.4f);
    }

    [Fact]
    public void TheTopMoodLiesOverTheLensAndTakingItAwayShowsWhatLiesUnder()
    {
        _moods.SetLens(new Lens(Mood(MoodValues.Bloom, 0.9f)), 0);
        _moods.Update(0);

        _moods.Top = Mood(MoodValues.Bloom, 0.3f);
        _moods.Update(0);
        _moods.Current.Bloom.Should().BeApproximately(0.3f, 1e-6f);
        _moods.Current.Exposure.Should().Be(1, "it moves only the values it names");

        _moods.Top = null;
        _moods.Update(0);
        _moods.Current.Bloom.Should().Be(0.9f);
    }

    [Fact]
    public void AChangedLensBlendsFromWhatWasShown()
    {
        _moods.SetLens(new Lens(Mood(MoodValues.Bloom, 0)), 0);
        _moods.Update(0);

        _moods.SetLens(new Lens(Mood(MoodValues.Bloom, 1)), 2);
        _moods.Update(1);

        _moods.IsBlending.Should().BeTrue();
        _moods.Current.Bloom.Should().BeApproximately(0.5f, 1e-4f, "halfway, eased, is halfway");
        _moods.Update(1);
        _moods.Current.Bloom.Should().BeApproximately(1, 1e-5f);
        _moods.IsBlending.Should().BeFalse();
    }

    [Fact]
    public void NothingIsBuiltInAFrameWhereNothingCouldChange()
    {
        _moods.Update(0.1f);
        long builds = _moods.Builds;

        _moods.Update(0.1f);
        _moods.Update(0.1f);

        _moods.Builds.Should().Be(builds);
    }

    [Fact]
    public void ADirectionBlendedStaysAUnitLongAndAChoiceIsTakenFromHalfway()
    {
        MoodFile low = Mood(MoodValues.SunDirection, 0);
        low.Values.SetVector(MoodValues.SunDirection, new Vector3(1, 0, 0));
        low.Values.Tonemapper = Tonemapper.Aces;
        low.Name(MoodValues.Tonemapper);
        MoodLayerHandle layer = _moods.AddLayer(low, 0.4f, MoodDirector.StoryPriority, 0);

        _moods.Update(0);
        _moods.Current.SunDirection.Length().Should().BeApproximately(1, 1e-5f);
        _moods.Current.Tonemapper.Should().Be(Tonemapper.Uncharted2);

        _moods.SetWeight(layer, 0.6f, 0);
        _moods.Update(0);
        _moods.Current.Tonemapper.Should().Be(Tonemapper.Aces);
    }

    private static MoodFile Mood(int value, float number)
    {
        MoodFile mood = new MoodFile("test.slmood");
        if (MoodValues.GetWidth(value) == 1)
        {
            mood.Values.SetNumber(value, number);
        }

        mood.Name(value);
        return mood;
    }
}
