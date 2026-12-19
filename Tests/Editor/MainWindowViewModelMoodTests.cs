using System;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Tests;

[Collection(GameCollection.Name)]
public sealed class MainWindowViewModelMoodTests : IDisposable
{
    private readonly MainWindowViewModelTestsBuilder _builder = new MainWindowViewModelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ShowsTheDefaultMoodUntilAMoodFileIsOpened()
    {
        MainWindowViewModel main = _builder.ViewModel;

        main.MoodHeading.Should().Be(MainWindowViewModel.DefaultMoodHeading);
        _builder.Field<NumberFieldViewModel>("Exposure").Value.Should().Be(1);
        main.Viewport.Scene.View.MoodPath.Should().BeNull();
    }

    [Fact]
    public void OpeningAMoodShowsItInTheViewportAndTheViewTab()
    {
        MainWindowViewModel main = _builder.ViewModel;

        _builder.OpenInBrowser(MainWindowViewModelTestsBuilder.Night, AssetTypes.Mood);

        main.MoodHeading.Should().Be(MainWindowViewModelTestsBuilder.Night);
        main.OutlinerTab.Should().Be(MainWindowViewModel.ViewTab);
        _builder.Field<NumberFieldViewModel>("Exposure").Value.Should().Be(0.5);
        _builder.RenderedExposure().Should().BeApproximately(0.5f, 1e-5f);
    }

    [Fact]
    public void HoldsTheViewTabsEditsOfAMoodUntilTheyAreSavedAndTheViewportDrawsThem()
    {
        MainWindowViewModel main = _builder.ViewModel;
        _builder.OpenInBrowser(MainWindowViewModelTestsBuilder.Night, AssetTypes.Mood);

        _builder.Field<NumberFieldViewModel>("Exposure").Value = 2;

        main.MoodHeading.Should().Be(MainWindowViewModelTestsBuilder.Night + " *");
        _builder.RenderedExposure().Should().BeApproximately(2, 1e-5f, "the viewport draws the unsaved edit");
        _builder.Content.Save(MainWindowViewModelTestsBuilder.Night);
        main.MoodHeading.Should().Be(MainWindowViewModelTestsBuilder.Night);
    }

    [Fact]
    public void ShowsTheSavedMoodAgainWhenItsEditsAreDiscarded()
    {
        _ = _builder.ViewModel;
        _builder.OpenInBrowser(MainWindowViewModelTestsBuilder.Night, AssetTypes.Mood);
        _builder.Field<NumberFieldViewModel>("Exposure").Value = 2;

        _builder.Content.Discard(MainWindowViewModelTestsBuilder.Night);

        _builder.Field<NumberFieldViewModel>("Exposure").Value.Should().Be(0.5);
        _builder.RenderedExposure().Should().BeApproximately(0.5f, 1e-5f);
    }

    [Fact]
    public void UndoInTheViewTabUndoesTheMoodsEdit()
    {
        MainWindowViewModel main = _builder.ViewModel;
        _builder.OpenInBrowser(MainWindowViewModelTestsBuilder.Night, AssetTypes.Mood);
        _builder.Field<NumberFieldViewModel>("Exposure").Value = 2;

        main.OutlinerFocused = true;
        main.UndoCommand.Execute(null);

        _builder.Field<NumberFieldViewModel>("Exposure").Value.Should().Be(0.5, "the View tab shows the mood again after the undo");
        main.GetHistory().Should().BeSameAs(_builder.Content.GetHistory(MainWindowViewModelTestsBuilder.Night));
    }

    [Fact]
    public void KeepsTheViewportsMoodWhenAMoodFileCannotBeRead()
    {
        MainWindowViewModel main = _builder.WithFile("Moods/Broken.slmood", "not a mood").ViewModel;

        _builder.OpenInBrowser("Moods/Broken.slmood", AssetTypes.Mood);

        main.MoodHeading.Should().Be(MainWindowViewModel.DefaultMoodHeading);
        main.Viewport.Scene.View.MoodPath.Should().BeNull();
        main.Viewport.Status.Should().Contain("Can't open Moods/Broken.slmood");
    }

    [Fact]
    public void TheDefaultMoodLaysOnlyItsEditsAndStartsAgainWithEachScene()
    {
        MainWindowViewModel main = _builder.ViewModel;

        _builder.Field<NumberFieldViewModel>("Exposure").Value = 3;
        float edited = _builder.RenderedExposure();
        _builder.OpenInBrowser(MainWindowViewModelTestsBuilder.Hall, AssetTypes.Scene);
        float hall = _builder.RenderedExposure();

        edited.Should().BeApproximately(3, 1e-5f);
        hall.Should().Be(1);
        main.MoodHeading.Should().Be(MainWindowViewModel.DefaultMoodHeading);
        _builder.Field<NumberFieldViewModel>("Exposure").Value.Should().Be(1);
    }

    [Fact]
    public void PlaysInTheGamesOwnLightUntilTheViewTabChangesIt()
    {
        MainWindowViewModel main = _builder.ViewModel;

        main.Play();
        string? untouched = main.Viewport.Scene.View.PlayMood;
        main.Play();
        _builder.Field<NumberFieldViewModel>("Exposure").Value = 3;
        main.Play();
        string? edited = main.Viewport.Scene.View.PlayMood;
        main.Play();
        _builder.OpenInBrowser(MainWindowViewModelTestsBuilder.Night, AssetTypes.Mood);
        main.Play();
        string? opened = main.Viewport.Scene.View.PlayMood;
        main.Play();

        untouched.Should().BeNull();
        edited.Should().Be(MainWindowViewModel.DefaultMoodPath);
        opened.Should().Be(MainWindowViewModelTestsBuilder.Night);
    }
}
