using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Timelines;
using Straylight.Editor.Core.Architect;
using Straylight.Editor.Inspector;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Architect.Plans;

namespace Straylight.Editor.Tests.Viewports;

[Collection(GameCollection.Name)]
public sealed class ArchitectToolsViewTests : IDisposable
{
    private readonly ArchitectToolsViewTestsBuilder _builder = new ArchitectToolsViewTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void LinkingDoesNotEditAndTheNextChangeUndoesBothSidesInOneStep()
    {
        ViewportViewModel viewport = _builder.Build();
        ArchitectToolsViewModel tools = viewport.ArchitectTools;
        viewport.Architect!.Select(PlanPartType.Opening, 11);
        tools.LinksTop = false;
        tools.LinksBottom = false;
        tools.LinksBottom = true;
        tools.BottomLeft.Should().Be(0);
        tools.BottomRight.Should().Be(0.75);
        viewport.Scene.History.CanUndo.Should().BeFalse();

        tools.BottomLeft = 0.5;
        tools.BottomRight.Should().Be(0.5);
        viewport.Scene.History.Undo().Should().BeTrue();
        tools.BottomLeft.Should().Be(0);
        tools.BottomRight.Should().Be(0.75);
        viewport.Scene.History.CanUndo.Should().BeFalse();
        viewport.Scene.History.Redo().Should().BeTrue();
        tools.BottomLeft.Should().Be(0.5);
        tools.BottomRight.Should().Be(0.5);
        tools.TopRight = 1;
        tools.TopLeft.Should().Be(0.25);
    }

    [Fact]
    public void TheGroundUnderAHouseIsLevelledPaintedAndPutBackAStepAtATime()
    {
        ViewportViewModel viewport = _builder.Build();
        ArchitectToolsViewModel tools = viewport.ArchitectTools;
        bool before = tools.LevelsGround;

        tools.LevelsGround = true;
        tools.SiteMargin = 40;
        PlanSite site = viewport.Architect!.Plan.Site;
        string row = viewport.Architect.Building.Entry[ArchitectMode.BuildingKind]!.ToJsonString();

        before.Should().BeFalse();
        site.Margin.Should().Be(10, "a level ground reaches ten metres at most");
        row.Should().Contain("\"site\"");
        tools.HasGround.Should().BeFalse("the scene has none, so the card says so");
        tools.HasCellar.Should().BeFalse();
        tools.SiteLayers.Should().Equal("None");
        viewport.Scene.History.Undo().Should().BeTrue();
        tools.LevelsGround.Should().BeTrue();
        tools.SiteMargin.Should().Be(PlanSite.DefaultMargin);
        viewport.Scene.History.Undo().Should().BeTrue();
        tools.LevelsGround.Should().BeFalse();
        viewport.Scene.History.CanUndo.Should().BeFalse();
    }

    [Fact]
    public async Task EscapeRestoresAnUnequalLinkedPairInADraftAndInThePlan()
    {
        await HeadlessEditor.Session.Dispatch(CheckCancel, CancellationToken.None);
    }

    [Fact]
    public async Task APanelStaysWhereItIsWhenAnotherPartIsShownInIt()
    {
        await HeadlessEditor.Session.Dispatch(CheckScroll, CancellationToken.None);
    }

    private void CheckScroll()
    {
        ViewportViewModel viewport = _builder.Build();
        ArchitectToolsViewModel tools = viewport.ArchitectTools;
        tools.Choose(ArchitectToolType.Opening);
        Window window = _builder.Show(tools);
        try
        {
            window.Height = 260;
            tools.KindIndex = ArchitectToolsViewModel.DoorKind;
            window.UpdateLayout();
            HeadlessWindowExtensions.CaptureRenderedFrame(window)?.Dispose();
            ArchitectToolsView view = (ArchitectToolsView)window.Content!;
            ScrollViewer scroll = view.GetControl<ButtonGroup>("OpeningKinds").FindAncestorOfType<ScrollViewer>()!;
            scroll.Extent.Height.Should().BeGreaterThan(scroll.Viewport.Height + 100);
            scroll.Offset.Y.Should().Be(0);
        }
        finally
        {
            window.Close();
        }
    }

    private void CheckCancel()
    {
        ViewportViewModel viewport = _builder.Build();
        ArchitectToolsViewModel tools = viewport.ArchitectTools;
        tools.Choose(ArchitectToolType.Opening);
        tools.LinksBottom = false;
        tools.BottomRight = 0.75;
        Window window = _builder.Show(tools);
        try
        {
            ArchitectToolsView view = (ArchitectToolsView)window.Content!;
            ButtonGroup kinds = view.GetControl<ButtonGroup>("OpeningKinds");
            kinds.SelectedIndex = 0;
            tools.ShowsWindowGlass.Should().BeTrue();
            DragNumberBox field = view.GetControl<DragNumberBox>("BottomLeftSize");
            PanelRow row = field.FindAncestorOfType<PanelRow>()!;
            ToggleButton link = row.FindDescendantOfType<ToggleButton>()!;
            link.IsChecked.Should().BeFalse();
            link.Focus();
            window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
            tools.LinksBottom.Should().BeTrue();
            tools.BottomLeft.Should().Be(0);
            tools.BottomRight.Should().Be(0.75);
            CancelDrag(window, field, tools);
            window.Width = 240;
            tools.Choose(ArchitectToolType.Select);
            viewport.Architect!.Select(PlanPartType.Opening, 11);
            kinds.SelectedIndex.Should().Be(2);
            CancelDrag(window, field, tools);
            viewport.Scene.History.CanUndo.Should().BeFalse();
        }
        finally
        {
            window.Close();
        }
    }

    private static void CancelDrag(Window window, DragNumberBox field, ArchitectToolsViewModel tools)
    {
        window.UpdateLayout();
        Point local = new Point(9, field.Bounds.Height / 2);
        Point start = field.TranslatePoint(local, window)!.Value;
        Point end = new Point(start.X + 10, start.Y);
        window.MouseMove(start);
        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(end);
        tools.BottomLeft.Should().BeGreaterThan(0);
        tools.BottomRight.Should().Be(tools.BottomLeft);
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        window.MouseUp(end, MouseButton.Left);
        tools.BottomLeft.Should().Be(0);
        tools.BottomRight.Should().Be(0.75);
    }

    [Fact]
    public void PointedCornersAndDoubleLeavesChangeTheActualDraftGeometry()
    {
        ViewportViewModel viewport = _builder.Build();
        ArchitectToolsViewModel tools = viewport.ArchitectTools;
        tools.Choose(ArchitectToolType.Opening);
        tools.TopLeft = 1;
        tools.ProfileIndex = (int)CornerProfileType.Pointed;
        PlanOpening draft = viewport.Architect!.Draft;
        draft.Corners[1].Amount.Should().BeGreaterThan(0);

        tools.KindIndex = ArchitectToolsViewModel.DoorKind;
        tools.HingeIndex = (int)DoorHingeType.Top;
        tools.MotionIndex = (int)DoorMotionType.Slide;
        tools.SlideIndex = (int)DoorSlideType.Up;
        tools.LeavesIndex = 1;
        draft.Door!.HasTwoLeaves.Should().BeTrue();
        tools.ShowsSlide.Should().BeFalse();
        tools.MotionIndex = (int)DoorMotionType.Swing;
        draft.Door.HasTwoLeaves.Should().BeTrue();
        tools.ShowsHinge.Should().BeFalse();
        tools.LeavesIndex = 0;
        tools.ShowsHinge.Should().BeTrue();
        tools.KindIndex = ArchitectToolsViewModel.DoorwayKind;
        draft.Door.Should().BeNull();
        draft.Glass.Should().BeFalse();
        tools.FrameWidth = 0.08;
        tools.HasFrame = false;
        draft.Frame.Should().Be(0);
        tools.HasFrame = true;
        draft.Frame.Should().Be(0.08f);
        viewport.Scene.History.CanUndo.Should().BeFalse();
    }

    [Fact]
    public void AnArcUsesItsSegmentedLengthAndKeepsItsChordWhenReversedOrStraightened()
    {
        ViewportViewModel viewport = _builder.Build();
        ArchitectToolsViewModel tools = viewport.ArchitectTools;
        tools.Choose(ArchitectToolType.Arc);
        viewport.Architect!.PickWall(5, false);
        tools.ArcSegments = 12;
        tools.ArcBulge = 1.2;
        tools.ArcChord.Should().Be("4.8 m");
        tools.WallLength.Should().Be("5.558 m");
        tools.ArcSideIndex = ArchitectToolsViewModel.InSide;
        viewport.Architect.SelectedWall!.Bulge.Should().BePositive();
        tools.WallLength.Should().Be("5.558 m");
        // As in the viewport, retire any room removed by bending inward before straightening the wall.
        viewport.Scene.Game.RunFrame();
        tools.MakeStraight();
        tools.WallLength.Should().Be(tools.ArcChord);
    }
}
