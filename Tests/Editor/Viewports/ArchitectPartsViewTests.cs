using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Lists;
using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Lists;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests.Viewports;

[Collection(GameCollection.Name)]
public sealed class ArchitectPartsViewTests : IDisposable
{
    private readonly ArchitectPartsViewTestsBuilder _builder = new ArchitectPartsViewTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public async Task SearchingAndClearingKeepTheSameRoomAndFollowViewportPicks()
    {
        await HeadlessEditor.Session.Dispatch(CheckRoom, CancellationToken.None);
    }

    private void CheckRoom()
    {
        Window window = _builder.Build();
        try
        {
            ViewportViewModel viewport = (ViewportViewModel)window.DataContext!;
            ArchitectMode mode = viewport.Architect!;
            ArchitectPartsView view = (ArchitectPartsView)window.Content!;
            SearchBox search = view.GetControl<SearchBox>("PartSearch");
            PillFilter filters = view.GetControl<PillFilter>("PartFilters");
            ListBox list = view.GetControl<ListBox>("PartList");
            search.Focus();
            window.KeyTextInput("room 4");
            Dispatcher.UIThread.RunJobs();
            list.ItemCount.Should().Be(1);
            FilterPill rooms = (FilterPill)filters.Items[1]!;
            rooms.Count.Should().Be(1);
            Press(window, PhysicalKey.Enter);
            mode.SelectedRoom.Should().BeSameAs(mode.Storey.Rooms[1]);
            list.IsKeyboardFocusWithin.Should().BeTrue();
            Control result = list.ContainerFromIndex(0)!;
            AutomationProperties.GetName(result).Should().Be("Room 4");

            search.Focus();
            Press(window, PhysicalKey.Escape);
            list.ItemCount.Should().Be(9);
            list.SelectedIndex.Should().Be(2);
            mode.SelectedRoom!.Name.Should().Be("Room 4");
            filters.ContainerFromIndex(0)!.Focus();
            Press(window, PhysicalKey.ArrowRight);
            list.ItemCount.Should().Be(2);
            list.SelectedIndex.Should().Be(1);
            Control roomFilter = filters.ContainerFromIndex(1)!;
            AutomationProperties.GetName(roomFilter).Should().Be("Rooms");
            search.Focus();
            window.KeyTextInput("pillar");
            Dispatcher.UIThread.RunJobs();
            list.ItemCount.Should().Be(0);
            mode.SelectedRoom!.Name.Should().Be("Room 4");
            Press(window, PhysicalKey.Escape);
            list.ItemCount.Should().Be(2);
            list.SelectedIndex.Should().Be(1);
            mode.Select(PlanPartType.Pillar, 19);
            list.SelectedItem.Should().BeNull();
            filters.SelectedIndex = 0;
            ArchitectPart picked = (ArchitectPart)list.SelectedItem!;
            picked.Type.Should().Be(PlanPartType.Pillar);
            picked.Id.Should().Be(19);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public async Task AMenuOpenedOnOneResultCannotDeleteANewViewportPick()
    {
        await HeadlessEditor.Session.Dispatch(CheckMenu, CancellationToken.None);
    }

    private void CheckMenu()
    {
        Window window = _builder.Build();
        try
        {
            ViewportViewModel viewport = (ViewportViewModel)window.DataContext!;
            ArchitectMode mode = viewport.Architect!;
            ArchitectPartsView view = (ArchitectPartsView)window.Content!;
            SearchBox search = view.GetControl<SearchBox>("PartSearch");
            ListBox list = view.GetControl<ListBox>("PartList");
            search.Focus();
            window.KeyTextInput("wall 6");
            Dispatcher.UIThread.RunJobs();
            Control row = list.ContainerFromIndex(0)!;
            Point centre = new Point(row.Bounds.Width / 2, row.Bounds.Height / 2);
            Point point = row.TranslatePoint(centre, window)!.Value;
            window.MouseDown(point, MouseButton.Right);
            window.MouseUp(point, MouseButton.Right);
            Dispatcher.UIThread.RunJobs();
            ContextMenu menu = list.ContextMenu!;
            menu.IsOpen.Should().BeTrue();
            MenuItem delete = (MenuItem)menu.Items[0]!;
            mode.SelectedWall!.Id.Should().Be(6);
            delete.Command!.CanExecute(delete.CommandParameter).Should().BeTrue();

            search.Text = string.Empty;
            mode.Select(PlanPartType.Pillar, 19);
            delete.Command.CanExecute(delete.CommandParameter).Should().BeFalse();
            delete.Command.Execute(delete.CommandParameter);
            mode.Storey.Pillars.Count.Should().Be(1);
            mode.Storey.Walls.Count.Should().Be(4);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public async Task DeleteNeverSwitchesRowsOrDeletesHiddenPicks()
    {
        await HeadlessEditor.Session.Dispatch(CheckDelete, CancellationToken.None);
    }

    private void CheckDelete()
    {
        Window window = _builder.Build();
        try
        {
            ViewportViewModel viewport = (ViewportViewModel)window.DataContext!;
            ArchitectMode mode = viewport.Architect!;
            ArchitectPartsView view = (ArchitectPartsView)window.Content!;
            SearchBox search = view.GetControl<SearchBox>("PartSearch");
            PillFilter filters = view.GetControl<PillFilter>("PartFilters");
            ListBox list = view.GetControl<ListBox>("PartList");
            mode.PickWall(5, false);
            mode.PickWall(8, true);
            search.Focus();
            window.KeyTextInput("Wall 8");
            Dispatcher.UIThread.RunJobs();
            list.SelectedIndex.Should().Be(0);
            list.ContainerFromIndex(0)!.Focus();
            Press(window, PhysicalKey.Delete);
            mode.Storey.Walls.Count.Should().Be(4, "one picked wall is hidden");
            mode.PickedWallIds.Should().Equal(5, 8);
            search.Focus();
            Press(window, PhysicalKey.Escape);
            filters.SelectedIndex = 3;
            list.ItemCount.Should().Be(1);
            list.SelectedItem.Should().BeNull();
            list.Focus();
            Press(window, PhysicalKey.Delete);
            mode.Storey.Walls.Count.Should().Be(4);
            mode.Storey.Openings.Count.Should().Be(1);

            list.SelectedIndex = 0;
            mode.SelectedOpening!.Id.Should().Be(11);
            filters.SelectedIndex = 0;
            list.SelectedIndex.Should().Be(7);
            window.UpdateLayout();
            list.ContainerFromIndex(7)!.Focus();
            Press(window, PhysicalKey.Delete);
            mode.Storey.Openings.Should().BeEmpty();
            mode.Storey.Walls.Count.Should().Be(4);
            mode.Storey.Pillars.Count.Should().Be(1);
            FilterPill openings = (FilterPill)filters.Items[3]!;
            openings.Count.Should().Be(0);

            filters.SelectedIndex = 4;
            list.SelectedIndex = 0;
            window.UpdateLayout();
            list.ContainerFromIndex(0)!.Focus();
            Press(window, PhysicalKey.Delete);
            mode.Storey.Pillars.Should().BeEmpty();
            list.ItemCount.Should().Be(0);
            mode.Storey.Rooms.Count.Should().Be(2);
        }
        finally
        {
            window.Close();
        }
    }

    private static void Press(Window window, PhysicalKey key)
    {
        window.KeyPressQwerty(key, RawInputModifiers.None);
        window.KeyReleaseQwerty(key, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }
}
