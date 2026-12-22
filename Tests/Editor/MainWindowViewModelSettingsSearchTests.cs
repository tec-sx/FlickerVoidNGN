using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Straylight.Editor.Assets;
using Straylight.Editor.Controls;
using Straylight.Editor.Core.Environments;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Documents;
using Straylight.Editor.Inspector;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests;

[Collection(GameCollection.Name)]
public sealed class MainWindowViewModelSettingsSearchTests : IDisposable
{
    private const string EnvironmentFile = "Light/Yard.slenv";
    private readonly MainWindowViewModelTestsBuilder _builder = new MainWindowViewModelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void SearchDistinguishesTheCurrentHourFromTheOpenMoodWithoutOpeningDay()
    {
        MainWindowViewModel main = _builder.WithFile(EnvironmentFile, "{}").ViewModel;
        main.Viewport.Scene.EnvironmentOverride = EnvironmentFile;
        main.Viewport.Scene.SetHour(17.5f);
        _builder.OpenInBrowser(MainWindowViewModelTestsBuilder.Night, AssetTypes.Mood);
        SearchMenuViewModel palette = new SearchMenuViewModel(main.PaletteChoices, MenuGrouping.Sections);
        foreach (MenuRow row in palette.Rows)
        {
            row.Choice?.Group.Should().NotBe("Settings");
        }

        palette.SearchText = "fog density";
        palette.Rows.Should().HaveCount(3);
        MenuChoice day = palette.Rows[1].Choice!;
        MenuChoice mood = palette.Rows[2].Choice!;
        day.Detail.Should().Contain("Environment key").And.Contain("17:30").And.Contain(EnvironmentFile);
        mood.Detail.Should().Contain("Base mood").And.Contain(MainWindowViewModelTestsBuilder.Night);
        main.IsDayDockOpen.Should().BeFalse();
        day.Run();
        main.DayDock!.Hour.Should().Be(17.5f);
        main.DayDock.SelectedGroup!.Name.Should().Be("Fog");
        main.HasUnsaved.Should().BeFalse();
    }

    [Fact]
    public async Task SearchingAndInspectingLinearValuesDoesNotEditTheMood()
    {
        await HeadlessEditor.Session.Dispatch(CheckChannelSearch, CancellationToken.None);
    }

    private void CheckChannelSearch()
    {
        const string file = "Light/Dawn.slmood";
        MainWindowViewModel main = _builder.WithFile(file, "{\"moonColor\":[2.3456788,0.12345679,0.025]}").ViewModel;
        _builder.OpenInBrowser(file, AssetTypes.Mood);
        ViewSettingsView panel = new ViewSettingsView();
        panel.DataContext = main;
        Window window = new Window { Content = panel, Width = 320, Height = 840 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            ViewSettingsSky sky = panel.FindDescendantOfType<ViewSettingsSky>()!;
            sky.Bounds.Height.Should().BeGreaterThan(0);
            SearchBox search = panel.FindDescendantOfType<SearchBox>()!;
            search.Text = "moon rgb";
            Dispatcher.UIThread.RunJobs();
            ColorFieldViewModel moon = _builder.Field<ColorFieldViewModel>("Moon Color");
            ColorFieldView? swatch = null;
            foreach (Visual visual in panel.GetVisualDescendants())
            {
                ColorFieldView? color = visual as ColorFieldView;
                if (color is not null && color.DataContext == moon && color.IsEffectivelyVisible)
                {
                    swatch = color;
                    break;
                }
            }

            swatch.Should().NotBeNull();
            swatch!.IsExpanded.Should().BeTrue();
            DragNumberBox red = swatch.FindDescendantOfType<DragNumberBox>()!;
            red.Focus(NavigationMethod.Tab).Should().BeTrue();
            search.Focus();
            search.Text = "";
            Dispatcher.UIThread.RunJobs();
            swatch.IsExpanded.Should().BeFalse();
            moon.R.Should().Be(2.3456788f);
            main.HasUnsaved.Should().BeFalse();
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public async Task PaletteFocusKeepsBothFilesEditsAndUsesTheMatchingUndoHistory()
    {
        await HeadlessEditor.Session.Dispatch(CheckSettingFocus, CancellationToken.None);
    }

    private void CheckSettingFocus()
    {
        MainWindowViewModel main = _builder.WithFile(EnvironmentFile, "{}").ViewModel;
        MainWindow window = new MainWindow();
        window.DataContext = main;
        window.Show();
        try
        {
            _builder.OpenInBrowser(MainWindowViewModelTestsBuilder.Night, AssetTypes.Mood);
            NumberFieldViewModel mood = _builder.Field<NumberFieldViewModel>("Fog Density");
            mood.Value = 0.01234;
            main.OutlinerTab = MainWindowViewModel.SceneTab;
            _builder.OpenInBrowser(EnvironmentFile, AssetTypes.Environment);
            EnvironmentEditorViewModel day = main.DayDock!;
            day.Hour = 16;
            day.Find("exposure").IsSelected = true;
            main.ToggleContent();
            Dispatcher.UIThread.RunJobs();

            window.KeyPressQwerty(PhysicalKey.K, RawInputModifiers.Control);
            window.KeyReleaseQwerty(PhysicalKey.K, RawInputModifiers.Control);
            Dispatcher.UIThread.RunJobs();
            window.KeyTextInput("fog density");
            Dispatcher.UIThread.RunJobs();
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();

            main.DayDock.Should().BeSameAs(day);
            day.Hour.Should().Be(16);
            day.Find("exposure").IsSelected.Should().BeTrue();
            main.IsContentOpen.Should().BeFalse();
            DragNumberBox input = (DragNumberBox)window.FocusManager!.GetFocusedElement()!;
            input.DataContext.Should().BeSameAs(day.Find("fogDensity").Field);
            main.GetHistory().Should().BeSameAs(_builder.Content.GetHistory(EnvironmentFile));
            window.KeyTextInput("0.02345");
            _builder.Choice("Fog Density · View").Run();
            Dispatcher.UIThread.RunJobs();
            input = (DragNumberBox)window.FocusManager.GetFocusedElement()!;
            input.DataContext.Should().BeSameAs(mood);
            day.Find("fogDensity").Number.Value.Should().BeApproximately(0.02345, 1e-6);
            main.GetHistory().Should().BeSameAs(_builder.Content.GetHistory(MainWindowViewModelTestsBuilder.Night));
            _builder.Choice("Fog Density · Day").Run();
            Dispatcher.UIThread.RunJobs();
            mood.Value.Should().BeApproximately(0.01234, 1e-6);
            main.Undo();
            _builder.Content.IsUnsaved(EnvironmentFile).Should().BeFalse();
            _builder.Content.IsUnsaved(MainWindowViewModelTestsBuilder.Night).Should().BeTrue();
        }
        finally
        {
            main.DiscardAssets();
            window.Close();
        }
    }

    [Fact]
    public async Task AReplacedRequestCannotStealFocusAfterTheDestinationCloses()
    {
        await HeadlessEditor.Session.Dispatch(CheckSupersededFocus, CancellationToken.None);
    }

    private void CheckSupersededFocus()
    {
        MainWindowViewModel main = _builder.WithFile(EnvironmentFile, "{}").ViewModel;
        MainWindow window = new MainWindow();
        window.DataContext = main;
        window.Show();
        try
        {
            _builder.OpenInBrowser(EnvironmentFile, AssetTypes.Environment);
            _builder.Choice("Fog Density · Day").Run();
            _builder.Choice("Fog Density · View").Run();
            main.OutlinerTab = MainWindowViewModel.SceneTab;
            Dispatcher.UIThread.RunJobs();
            main.Focus.Should().NotBe(EditorFocus.Day);

            _builder.Choice("Fog Color · Day").Run();
            Dispatcher.UIThread.RunJobs();
            Control focused = (Control)window.FocusManager!.GetFocusedElement()!;
            focused.DataContext.Should().BeSameAs(main.DayDock!.Find("fogColor").Field);
            main.Focus.Should().Be(EditorFocus.Day);

            main.OutlinerTab = MainWindowViewModel.ViewTab;
            Dispatcher.UIThread.RunJobs();
            TabControl outliner = window.GetControl<TabControl>("Outliner");
            PanelCard card = outliner.FindDescendantOfType<PanelCard>()!;
            card.IsExpanded = false;
            main.ViewSettings.SearchText = "sun";
            Dispatcher.UIThread.RunJobs();
            _builder.Choice("Canvas · View").Run();
            Dispatcher.UIThread.RunJobs();
            focused = (Control)window.FocusManager.GetFocusedElement()!;
            card.IsExpanded.Should().BeFalse("revealing the lens texture should not unfold General");
            main.ViewSettings.SearchText.Should().BeEmpty();
            AssetFieldViewModel canvas = _builder.Field<AssetFieldViewModel>("Canvas");
            focused.DataContext.Should().BeSameAs(canvas.Picker);
            _builder.Choice("Moon Color · View").Run();
            Dispatcher.UIThread.RunJobs();
            focused = (Control)window.FocusManager.GetFocusedElement()!;
            focused.Should().BeOfType<DragNumberBox>();
            focused.DataContext.Should().BeSameAs(_builder.Field<ColorFieldViewModel>("Moon Color"));
            main.GetHistory().Should().BeNull();
            main.HasUnsaved.Should().BeFalse();
        }
        finally
        {
            window.Close();
        }
    }
}
