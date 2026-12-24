using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;

using Straylight.Editor.Assets;
using Straylight.Editor.Controls.Timelines;
using Straylight.Editor.Core.Environments;
using Straylight.Editor.Environments;
using Straylight.Editor.Props;
using Straylight.Editor.Tests.Documents;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests;

[Collection(GameCollection.Name)]
public sealed class MainWindowViewModelDockTests : IDisposable
{
    private const string DayFile = "Light/Yard.slenv";
    private readonly MainWindowViewModelTestsBuilder _builder = new MainWindowViewModelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void QuickLookupClearsSearchThenReturnsToTheSameDayWithoutPersistingTheDrawer()
    {
        _builder.WithFile(DayFile, "{}");
        _builder.WithLayout();
        MainWindowViewModel main = _builder.ViewModel;
        main.Docks.AvailableHeight = 1026;
        _builder.OpenInBrowser(DayFile, AssetTypes.Environment);
        EnvironmentEditorViewModel day = main.DayDock!;
        day.Hour = 18;
        day.Find("exposure").IsSelected = true;

        main.ToggleContent();
        main.Assets.SearchText = "Yard";
        main.Docks.Day.IsShown.Should().BeFalse();
        main.Docks.Content.IsShown.Should().BeTrue();
        _builder.Layout!.ContentOpen.Should().BeFalse();
        main.EscapeContent().Should().BeTrue();
        main.Assets.SearchText.Should().BeEmpty();
        main.IsContentOpen.Should().BeTrue();
        main.EscapeContent().Should().BeTrue();

        main.Docks.Day.IsShown.Should().BeTrue();
        main.DayDock.Should().BeSameAs(day);
        day.Hour.Should().Be(18);
        day.Find("exposure").IsSelected.Should().BeTrue();
        main.EscapeContent().Should().BeFalse();
        main.ToggleContent();
        main.ToggleDayDock();
        main.Docks.Day.IsShown.Should().BeTrue();
        main.DayDock.Should().BeSameAs(day);
        main.IsContentOpen.Should().BeFalse();
    }

    [Fact]
    public void PinnedTabsRestoreTheirPreferredHeightsAndDoNotCloseWhenSelected()
    {
        _builder.WithFile(DayFile, "{}");
        _builder.WithLayout();
        MainWindowViewModel main = _builder.ViewModel;
        main.Docks.AvailableHeight = 666;
        _builder.OpenInBrowser(DayFile, AssetTypes.Environment);
        main.ToggleContent();
        main.IsContentPinned = true;
        _builder.Layout!.ContentOpen.Should().BeTrue();
        main.Docks.IsTabbed.Should().BeTrue();
        main.Docks.Content.IsShown.Should().BeTrue();
        main.EscapeContent().Should().BeFalse();
        main.ToggleDayDock();
        main.Docks.Day.IsShown.Should().BeTrue();
        main.Docks.Content.IsShown.Should().BeFalse();
        main.IsContentOpen.Should().BeTrue();
        main.DayDockHeight = 540;
        main.Docks.Day.Height.Should().Be(340);
        _builder.Layout.DayDockHeight.Should().Be(540);

        main.Docks.AvailableHeight = 1200;
        main.Docks.IsTabbed.Should().BeFalse();
        main.Docks.Day.Height.Should().Be(540);
        main.Docks.Content.Height.Should().Be(318);
        main.Docks.AvailableHeight = 666;
        main.Docks.Day.IsShown.Should().BeTrue();
        main.ToggleContent();
        main.Docks.Content.IsShown.Should().BeTrue();
        main.IsDayDockOpen.Should().BeTrue();
    }

    [Fact]
    public void ACreatorTakesTheWholeViewButLeavesAPinnedDrawer()
    {
        _builder.WithFile("Box.slprop", PropPresets.WriteNew(string.Empty));
        MainWindowViewModel main = _builder.ViewModel;
        main.ToggleContent();
        _builder.OpenInBrowser("Box.slprop", AssetTypes.Prop);
        main.Creation.Should().NotBeNull();
        main.IsContentOpen.Should().BeFalse();

        main.ToggleContent();
        main.IsContentPinned = true;
        _builder.OpenInBrowser("Box.slprop", AssetTypes.Prop);
        main.IsContentOpen.Should().BeTrue();
    }

    [Fact]
    public void OnlyASuccessfulDropDismissesTemporaryContent()
    {
        MainWindowViewModel main = _builder.ViewModel;
        main.ToggleContent();
        main.Assets.IsInteracting = true;
        main.DismissTemporaryContent();
        main.EscapeContent().Should().BeFalse();
        main.IsContentOpen.Should().BeTrue();
        main.Assets.EndDrag(false);
        main.IsContentOpen.Should().BeTrue();
        main.Assets.IsInteracting = true;
        main.Assets.EndDrag(true);
        main.IsContentOpen.Should().BeFalse();

        main.ToggleContent();
        main.IsContentPinned = true;
        main.Assets.IsInteracting = true;
        main.Assets.EndDrag(true);
        main.IsContentOpen.Should().BeTrue();
    }

    [Fact]
    public async Task NarrowBarsKeepTheSelectedDocumentFilterAndFolderAccessible()
    {
        await HeadlessEditor.Session.Dispatch(CheckNarrowBars, CancellationToken.None);
    }

    private void CheckNarrowBars()
    {
        const string path = "Stories/The long road to the castle/First crossing of the river/Bell.slflow";
        MainWindowViewModel main = _builder.WithFile(path, "{}").ViewModel;
        MainWindow window = new MainWindow();
        window.Width = 900;
        window.Height = 720;
        window.DataContext = main;
        window.Show();
        try
        {
            main.Documents.Show(DocumentTabsTestsBuilder.Document("A/Quest.slflow"));
            main.Documents.Show(DocumentTabsTestsBuilder.Document("B/Quest.slflow"));
            main.Documents.Show(DocumentTabsTestsBuilder.Document(path));
            main.ToggleContent();
            main.Assets.Reveal(path);
            main.Assets.SelectedFilter = main.Assets.Filters[6];
            main.Assets.Status = "A long message about the file in " + path;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            ComboBox tabs = window.GetControl<ComboBox>("DocumentOverflow");
            tabs.IsEffectivelyVisible.Should().BeTrue();
            tabs.SelectedItem.Should().BeSameAs(main.Documents.Selected);
            tabs.Focus().Should().BeTrue();
            tabs.SelectedIndex = 1;
            main.Documents.Selected!.Key.Should().Be("B/Quest.slflow");
            AssetBrowserView drawer = window.GetControl<AssetBrowserView>("ContentDrawer");
            ComboBox filter = drawer.GetControl<ComboBox>("MoreFilters");
            filter.IsEffectivelyVisible.Should().BeTrue();
            filter.SelectedItem.Should().BeSameAs(main.Assets.Filters[6]);
            filter.Focus().Should().BeTrue();
            filter.SelectedIndex = 0;
            main.Assets.SelectedFilter.IsAll.Should().BeTrue();
            drawer.GetControl<TextBlock>("CurrentFolder").Bounds.Width.Should().BeGreaterThan(60);
            drawer.GetControl<Button>("CloseDrawer").Focus().Should().BeTrue();
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public async Task ScrollingRecyclesTilesWithoutRetargetingTheSelection()
    {
        await HeadlessEditor.Session.Dispatch(CheckTiles, CancellationToken.None);
    }

    private void CheckTiles()
    {
        for (int i = 0; i < 180; i++)
        {
            _builder.WithFile("Tile" + i + ".sldata", "{}");
        }

        MainWindowViewModel main = _builder.ViewModel;
        MainWindow window = new MainWindow();
        window.Width = 1280;
        window.Height = 720;
        window.DataContext = main;
        window.Show();
        try
        {
            main.ToggleContent();
            Dispatcher.UIThread.RunJobs();
            AssetBrowserView drawer = window.GetControl<AssetBrowserView>("ContentDrawer");
            ListBox list = drawer.GetControl<ListBox>("AssetList");
            AssetEntry selected = main.Assets.Assets[0];
            main.Assets.SelectedAsset = selected;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            int last = list.ItemCount - 1;
            list.ScrollIntoView(last);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            list.GetRealizedContainers().Should().HaveCountLessThan(60);
            Control? end = list.ContainerFromIndex(last);
            end.Should().NotBeNull();
            end!.DataContext.Should().BeSameAs(main.Assets.Items[last]);
            list.ContainerFromIndex(0).Should().BeNull();
            main.Assets.SelectedAsset.Should().Be(selected);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public async Task DayAndContentShareTheWindowAndEscapeReturnsToTheSelectedGroup()
    {
        await HeadlessEditor.Session.Dispatch(CheckWindow, CancellationToken.None);
    }

    private void CheckWindow()
    {
        _builder.WithFile(DayFile, "{}");
        MainWindowViewModel main = _builder.ViewModel;
        MainWindow window = new MainWindow();
        window.Width = 1280;
        window.Height = 720;
        window.DataContext = main;
        window.Show();
        try
        {
            _builder.OpenInBrowser(DayFile, AssetTypes.Environment);
            Dispatcher.UIThread.RunJobs();
            EnvironmentEditorView day = window.GetControl<EnvironmentEditorView>("DayDock");
            ButtonGroup groups = day.GetControl<ButtonGroup>("DayGroups");
            Grid grid = (Grid)day.Content!;
            grid.ColumnDefinitions[0].Width = new GridLength(228);
            window.UpdateLayout();
            Control last = groups.ContainerFromIndex(4)!;
            groups.SelectedIndex = 4;
            last.Focus();
            Press(window, PhysicalKey.ArrowLeft);
            main.DayDock!.SelectedGroup!.Name.Should().Be("Weather");
            last.Bounds.Right.Should().BeLessThanOrEqualTo(228);
            ViewportControl viewport = window.GetControl<ViewportControl>("Viewport");
            double sceneHeight = viewport.Bounds.Height;
            Press(window, PhysicalKey.Space, RawInputModifiers.Control);
            viewport.Bounds.Height.Should().Be(sceneHeight);
            window.KeyTextInput("Yard");
            Dispatcher.UIThread.RunJobs();
            main.Assets.SearchText.Should().Be("Yard");
            Press(window, PhysicalKey.Escape);
            main.Assets.SearchText.Should().BeEmpty();
            main.IsContentOpen.Should().BeTrue();
            Press(window, PhysicalKey.Escape);
            day.IsEffectivelyVisible.Should().BeTrue();
            main.DayDock.SelectedGroup.Name.Should().Be("Weather");

            main.IsContentPinned = true;
            main.ContentHeight = 900;
            Press(window, PhysicalKey.Space, RawInputModifiers.Control);
            window.UpdateLayout();
            viewport.Bounds.Height.Should().BeGreaterThanOrEqualTo(300);
            main.ContentHeight.Should().Be(900);
        }
        finally
        {
            window.Close();
        }
    }

    private static void Press(Window window, PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPressQwerty(key, modifiers);
        window.KeyReleaseQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public void RestoringAnOversizedPinnedDrawerDoesNotOverwriteItsSizeOrInterruptCreation()
    {
        _builder.WithLayout();
        _builder.Layout!.ContentOpen = true;
        _builder.Layout.ContentHeight = 900;
        MainWindowViewModel main = _builder.ViewModel;
        main.Docks.AvailableHeight = 666;
        main.IsContentPinned.Should().BeTrue();
        main.Docks.Content.Height.Should().Be(366);
        main.ContentHeight.Should().Be(900);
        main.IsContentPinned = false;
        main.Assets.OpenNewCharacter();
        main.EscapeContent().Should().BeFalse();
        main.DismissTemporaryContent();
        main.ToggleContent();
        main.IsContentOpen.Should().BeTrue();
    }
}
