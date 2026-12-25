using System.Numerics;
using System.Text;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

using Straylight.Editor.Assets;
using Straylight.Editor.Controls;
using Straylight.Editor.Core.Flows;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Setups;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Documents;
using Straylight.Editor.Game;
using Straylight.Editor.Inspector;
using Straylight.Editor.Tests.Documents;

namespace Straylight.Editor.Tests;

[Collection(GameCollection.Name)]
public sealed class MainWindowViewModelUndoTests : IDisposable
{
    private readonly MainWindowViewModelTestsBuilder _builder = new MainWindowViewModelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public async Task ALinkedScaleScrubCancelsOrUndoesAllThreeAxesAsOneSceneEdit()
    {
        await HeadlessEditor.Session.Dispatch(CheckScaleGesture, CancellationToken.None);
    }

    private static void CheckScaleGesture()
    {
        using MainWindowViewModelTestsBuilder builder = new MainWindowViewModelTestsBuilder();
        MainWindowViewModel main = builder.ViewModel;
        SceneEntity box = main.Viewport.AddShape(main.Viewport.Tools.Entries[0], Vector3.Zero)!;
        EditorScene scene = main.Viewport.Scene;
        scene.History.Clear();
        InspectorView inspector = new InspectorView { DataContext = main.Inspector };
        Window window = new Window { Content = inspector, Width = 320, Height = 800 };
        UndoShortcuts.Attach(window, main.GetHistory);
        window.Show();
        try
        {
            window.UpdateLayout();
            PanelRow row = FindScale(inspector);
            ToggleButton link = row.FindDescendantOfType<ToggleButton>()!;
            Point center = new Point(link.Bounds.Width / 2, link.Bounds.Height / 2);
            Point click = link.TranslatePoint(center, window)!.Value;
            window.MouseDown(click, MouseButton.Left);
            window.MouseUp(click, MouseButton.Left);
            row.IsLinked.Should().BeTrue();
            scene.History.CanUndo.Should().BeFalse();
            Scrub(row, true);
            scene.GetWorldTransform(box).Scale.Should().Be(Vector3.One);
            scene.History.CanUndo.Should().BeFalse();
            window.UpdateLayout();
            row = FindScale(inspector);
            row.IsLinked.Should().BeTrue();
            Scrub(row, false);
            Vector3 scaled = scene.GetWorldTransform(box).Scale;
            scaled.X.Should().BeGreaterThan(1);
            scaled.Y.Should().Be(scaled.X);
            scaled.Z.Should().Be(scaled.X);
            window.KeyPressQwerty(PhysicalKey.Z, RawInputModifiers.Control);
            window.KeyReleaseQwerty(PhysicalKey.Z, RawInputModifiers.Control);
            scene.GetWorldTransform(box).Scale.Should().Be(Vector3.One);
            scene.History.CanUndo.Should().BeFalse();
            scene.History.Redo().Should().BeTrue();
            scene.GetWorldTransform(box).Scale.Should().Be(scaled);
        }
        finally
        {
            window.Close();
        }

        void Scrub(PanelRow row, bool cancel)
        {
            DragNumberBox field = row.FindDescendantOfType<DragNumberBox>()!;
            Point grip = new Point(12, field.Bounds.Height / 2);
            Point start = field.TranslatePoint(grip, window)!.Value;
            Point end = new Point(start.X + 20, start.Y);
            window.MouseMove(start);
            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(new Point(start.X + 8, start.Y));
            window.MouseMove(end);
            scene.GetWorldTransform(box).Scale.Y.Should().BeGreaterThan(1);
            if (cancel)
            {
                window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            }

            window.MouseUp(end, MouseButton.Left);
        }
    }

    private static PanelRow FindScale(InspectorView inspector)
    {
        foreach (Visual child in inspector.GetVisualDescendants())
        {
            PanelRow? row = child as PanelRow;
            if (row is not null && row.HasLink)
            {
                return row;
            }
        }

        throw new InvalidOperationException("Missing Scale link.");
    }

    [Fact]
    public async Task FlowSideDragsKeyboardAndBackgroundDiscardUseTheSameDocument()
    {
        await HeadlessEditor.Session.Dispatch(CheckFlowWindow, CancellationToken.None);
    }

    private static void CheckFlowWindow()
    {
        const string path = "Bell.slflow";
        using MainWindowViewModelTestsBuilder builder = new MainWindowViewModelTestsBuilder();
        MainWindowViewModel main = builder.WithFile(path, "{}").WithFile("Other.slflow", "{}").ViewModel;
        MainWindow window = new MainWindow();
        window.DataContext = main;
        builder.OpenInBrowser(path, AssetTypes.Flow);
        EditorDocument tab = main.Documents.Selected!;
        Control side = (Control)tab.Side!;
        FlowGraphViewModel graph = (FlowGraphViewModel)side.DataContext!;
        window.Show();
        try
        {
            RoutedEventArgs start = new RoutedEventArgs(DragNumberBox.DragStartedEvent);
            side.RaiseEvent(start);
            graph.AddNode("start", 20, 30);
            graph.AddNode("end", 50, 70);
            RoutedEventArgs stop = new RoutedEventArgs(DragNumberBox.DragCompletedEvent);
            side.RaiseEvent(stop);
            main.UndoTip.Should().Contain("Drag value");
            TextBox text = new TextBox();
            Border panel = new Border { Child = text };
            UndoShortcuts.Attach(panel, main.GetHistory);
            KeyEventArgs typing = new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.Z,
                KeyModifiers = KeyModifiers.Control
            };
            text.RaiseEvent(typing);
            main.HasUnsaved.Should().BeTrue();
            KeyEventArgs undo = new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.Z,
                KeyModifiers = KeyModifiers.Control
            };
            side.RaiseEvent(undo);
            undo.Handled.Should().BeTrue();
            main.HasUnsaved.Should().BeFalse();
            main.RedoCommand.Execute(null);
            graph = (FlowGraphViewModel)side.DataContext!;
            graph.Nodes.Should().HaveCount(2);
            graph.View.Pan(123, 45);
            builder.OpenInBrowser("Other.slflow", AssetTypes.Flow);
            EditorDocument other = main.Documents.Selected!;
            main.DiscardAssets();
            main.Documents.Selected.Should().BeSameAs(other);
            FlowGraphViewModel restored = (FlowGraphViewModel)side.DataContext!;
            restored.Nodes.Should().BeEmpty();
            restored.View.OffsetX.Should().Be(graph.View.OffsetX);
            main.Documents.Show(tab);
            restored.AddNode("start", 10, 20);
            main.UndoCommand.Execute(null);
            main.HasUnsaved.Should().BeFalse();
        }
        finally
        {
            main.DiscardAssets();
            window.Close();
        }
    }

    [Fact]
    public async Task SetupAndMusicUseTheirOwnFilesAndRestoreWithoutSelectingHiddenTabs()
    {
        await HeadlessEditor.Session.Dispatch(CheckSetupAndMusic, CancellationToken.None);
    }

    private static void CheckSetupAndMusic()
    {
        const string setup = "Walk.slanim";
        const string map = "Moves.slmotions";
        const string first = "First.slmusic";
        const string second = "Second.slmusic";
        using MainWindowViewModelTestsBuilder builder = new MainWindowViewModelTestsBuilder();
        builder.WithFile(map, "{}");
        builder.WithFile(setup, "{ \"previewMotions\": [\"Moves.slmotions\"] }");
        builder.WithFile(first, "{ \"tempo\": 96 }");
        builder.WithFile(second, "{ \"tempo\": 100 }");
        MainWindowViewModel main = builder.ViewModel;
        MainWindow window = new MainWindow();
        window.DataContext = main;
        try
        {
            builder.OpenInBrowser(setup, AssetTypes.AnimationSetup);
            EditorDocument animation = main.Documents.Selected!;
            Control view = (Control)animation.Content;
            SetupEditorViewModel editor = (SetupEditorViewModel)view.DataContext!;
            main.GetHistory().Should().BeSameAs(builder.Content.GetHistory(setup));
            editor.IsMotionMap = true;
            editor.MotionMap.AddMotion("Run");
            builder.Content.IsUnsaved(map).Should().BeTrue();
            main.UndoCommand.Execute(null);
            builder.Content.IsUnsaved(map).Should().BeFalse();
            main.RedoCommand.Execute(null);
            builder.Content.IsUnsaved(map).Should().BeTrue();

            builder.OpenInBrowser(first, AssetTypes.Music);
            main.GetHistory().Should().BeSameAs(builder.Content.GetHistory(first));
            byte[] changed = Encoding.UTF8.GetBytes("{ \"tempo\": 120 }");
            builder.Content.Edit(first, changed);
            builder.OpenInBrowser(second, AssetTypes.Music);
            main.DiscardAssets();
            main.Music!.Path.Should().Be(second);
            main.Documents.Selected!.Key.Should().Be(second);
            main.GetHistory().Should().BeSameAs(builder.Content.GetHistory(second));
            SetupEditorViewModel restored = (SetupEditorViewModel)view.DataContext!;
            restored.IsMotionMap.Should().BeTrue();
            restored.MotionMap.Motions.Should().BeEmpty();
            main.Documents.ShowLevel();
            main.Music.DockOpen = true;
            main.Focus = EditorFocus.Music;
            main.GetHistory().Should().BeSameAs(builder.Content.GetHistory(second));
            main.Music.DockOpen = false;
            main.GetHistory().Should().BeSameAs(main.Viewport.Scene.History);
            main.Assets.Reveal(map);
            main.Assets.Rename("NewMoves");
            main.Documents.Find(setup).Should().BeNull();
            main.Documents.Find(second).Should().NotBeNull();
        }
        finally
        {
            main.DiscardAssets();
            window.Close();
        }
    }

    [Fact]
    public void CommandsFollowTheSelectedHistoryAndNeverUndoBehindAReadOnlyTab()
    {
        const string flow = "Bell.slflow";
        const string setup = "Idle.slanim";
        MainWindowViewModel main = _builder.WithFile(flow, "{}").WithFile(setup, "{}").ViewModel;
        EditorScene scene = main.Viewport.Scene;
        scene.RenameEntity(scene.Entities[0], "Changed");
        EditorDocument graph = DocumentTabsTestsBuilder.Document(flow);
        graph.History = main.GetFlowHistory(flow);
        EditorDocument animation = DocumentTabsTestsBuilder.Document(setup);
        animation.History = main.GetSetupHistory(setup);
        main.Documents.Show(graph);
        main.UndoCommand.CanExecute(null).Should().BeFalse();
        byte[] edited = Encoding.UTF8.GetBytes("{ \"nodes\": [] }");
        _builder.Content.Edit(flow, edited);
        main.UndoTip.Should().Contain("Bell");
        main.Documents.Show(animation);
        main.UndoCommand.CanExecute(null).Should().BeFalse();
        _builder.Content.Edit(setup, edited);
        main.UndoCommand.Execute(null);
        _builder.Content.IsUnsaved(setup).Should().BeFalse();
        main.RedoTip.Should().Contain("Idle");
        main.Documents.Show(graph);
        foreach (MenuChoice choice in main.PaletteChoices)
        {
            if (choice.Name == "Undo")
            {
                choice.Run();
            }
        }

        _builder.Content.IsUnsaved(flow).Should().BeFalse();
        main.RedoCommand.CanExecute(null).Should().BeTrue();
        EditorDocument readOnly = DocumentTabsTestsBuilder.Document("References");
        main.Documents.Show(readOnly);
        main.GetHistory().Should().BeNull();
        main.UndoCommand.CanExecute(null).Should().BeFalse();
        main.RedoCommand.CanExecute(null).Should().BeFalse();
        main.UndoCommand.Execute(null);
        scene.Entities[0].Name.Should().Be("Changed");
        main.Documents.ShowLevel();
        main.UndoCommand.CanExecute(null).Should().BeTrue();
        main.UndoCommand.Execute(null);
        scene.Entities[0].Name.Should().Be("Lamp");
    }

    [Fact]
    public void SwitchingFilesInOneTabRebindsUndoNotifications()
    {
        MainWindowViewModel main = _builder.ViewModel;
        EditorDocument document = DocumentTabsTestsBuilder.Document("Materials");
        UndoHistory first = _builder.Content.GetHistory("A.slmat");
        document.History = first;
        main.Documents.Show(document);
        int notifications = 0;
        main.UndoCommand.CanExecuteChanged += Count;
        document.History = _builder.Content.GetHistory("B.slmat");
        notifications.Should().BeGreaterThan(0);
        notifications = 0;
        byte[] edited = Encoding.UTF8.GetBytes("{}");
        _builder.Content.Edit("A.slmat", edited);
        notifications.Should().Be(0);
        _builder.Content.Edit("B.slmat", edited);
        notifications.Should().BeGreaterThan(0);
        main.UndoTip.Should().Contain("Edit B");
        main.Undo();
        first.CanUndo.Should().BeTrue();

        void Count(object? sender, EventArgs args)
        {
            notifications++;
        }
    }
}