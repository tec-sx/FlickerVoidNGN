using System.Numerics;

using Straylight.Editor.Core.Meshes;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Tests.Meshes;

public sealed class MeshSelectionTests
{
    private static MeshSelection Select(SolidMesh mesh) => new(mesh);

    [Fact]
    public void StartsWithNothingSelectedInPointMode()
    {
        MeshSelection selection = Select(MeshTestsBuilder.Box());

        selection.Element.Should().Be(MeshElement.Point);
        selection.Points.Should().BeEmpty();
        selection.Edges.Should().BeEmpty();
        selection.Faces.Should().BeEmpty();
    }

    [Fact]
    public void AClickSelectsOnePointAndReplacesTheLastOne()
    {
        MeshSelection selection = Select(MeshTestsBuilder.Box());

        selection.Select(MeshHit.OfPoint(2), additive: false);
        selection.Select(MeshHit.OfPoint(5), additive: false);

        selection.Points.Should().BeEquivalentTo([5]);
    }

    [Fact]
    public void ShiftClickAddsAndTakesAwayAPoint()
    {
        MeshSelection selection = Select(MeshTestsBuilder.Box());

        selection.Select(MeshHit.OfPoint(2), additive: false);
        selection.Select(MeshHit.OfPoint(5), additive: true);
        selection.Select(MeshHit.OfPoint(2), additive: true);

        selection.Points.Should().BeEquivalentTo([5]);
    }

    [Fact]
    public void ClickingNothingClearsTheSelection()
    {
        MeshSelection selection = Select(MeshTestsBuilder.Box());
        selection.Select(MeshHit.OfPoint(2), additive: false);

        selection.Select(null, additive: false);

        selection.Points.Should().BeEmpty();
    }

    [Fact]
    public void ShiftClickingNothingKeepsTheSelection()
    {
        MeshSelection selection = Select(MeshTestsBuilder.Box());
        selection.Select(MeshHit.OfPoint(2), additive: false);

        selection.Select(null, additive: true);

        selection.Points.Should().BeEquivalentTo([2]);
    }

    [Fact]
    public void SelectingEveryPointOfAFaceSelectsItsEdgesAndTheFace()
    {
        SolidMesh box = MeshTestsBuilder.Box();
        MeshSelection selection = Select(box);

        foreach (int point in box.Faces[4])
        {
            selection.Select(MeshHit.OfPoint(point), additive: true);
        }

        selection.Faces.Should().BeEquivalentTo([4]);
        selection.Edges.Should().HaveCount(4);
    }

    [Fact]
    public void AnEdgeSelectsItsTwoPoints()
    {
        MeshSelection selection = Select(MeshTestsBuilder.Box());
        selection.SetElement(MeshElement.Edge);

        selection.Select(MeshHit.OfEdge(SolidEdge.Of(6, 7)), additive: false);

        selection.Edges.Should().BeEquivalentTo([SolidEdge.Of(6, 7)]);
        selection.Points.Should().BeEquivalentTo([6, 7]);
    }

    [Fact]
    public void AFaceSelectsItsEdgesAndPoints()
    {
        SolidMesh box = MeshTestsBuilder.Box();
        MeshSelection selection = Select(box);
        selection.SetElement(MeshElement.Face);

        selection.Select(MeshHit.OfFace(4, SolidEdge.Of(4, 5)), additive: false);

        selection.Faces.Should().BeEquivalentTo([4]);
        selection.Edges.Should().HaveCount(4);
        selection.Points.Should().BeEquivalentTo(box.Faces[4]);
    }

    [Fact]
    public void ChangingFromPointsToEdgesKeepsTheEdgesBetweenSelectedPoints()
    {
        MeshSelection selection = Select(MeshTestsBuilder.Box());
        selection.Select(MeshHit.OfPoint(6), additive: false);
        selection.Select(MeshHit.OfPoint(7), additive: true);
        selection.Select(MeshHit.OfPoint(0), additive: true);

        selection.SetElement(MeshElement.Edge);

        selection.Edges.Should().BeEquivalentTo([SolidEdge.Of(6, 7)]);
    }

    [Fact]
    public void ChangingFromFacesToPointsKeepsTheFacesPoints()
    {
        SolidMesh box = MeshTestsBuilder.Box();
        MeshSelection selection = Select(box);
        selection.SetElement(MeshElement.Face);
        selection.Select(MeshHit.OfFace(4, SolidEdge.Of(4, 5)), additive: false);

        selection.SetElement(MeshElement.Point);

        selection.Points.Should().BeEquivalentTo(box.Faces[4]);
        selection.Faces.Should().BeEquivalentTo([4]);
    }

    [Fact]
    public void ChangingFromEdgesToFacesKeepsOnlyFacesWhoseEdgesAreAllSelected()
    {
        SolidMesh box = MeshTestsBuilder.Box();
        MeshSelection selection = Select(box);
        selection.SetElement(MeshElement.Edge);
        foreach (SolidEdge edge in new MeshTopology(box).GetFaceEdges(4))
        {
            selection.Select(MeshHit.OfEdge(edge), additive: true);
        }

        selection.Select(MeshHit.OfEdge(SolidEdge.Of(0, 1)), additive: true);
        selection.SetElement(MeshElement.Face);

        selection.Faces.Should().BeEquivalentTo([4]);
    }

    [Fact]
    public void SelectAllSelectsEveryElementOfTheModeAndClearTakesThemAway()
    {
        SolidMesh box = MeshTestsBuilder.Box();
        MeshSelection selection = Select(box);

        selection.SelectAll();

        selection.Points.Should().HaveCount(8);
        selection.Edges.Should().HaveCount(12);
        selection.Faces.Should().HaveCount(6);

        selection.Clear();

        selection.Points.Should().BeEmpty();
        selection.Faces.Should().BeEmpty();
    }

    [Fact]
    public void AltClickingAnEdgeSelectsItsLoop()
    {
        SolidMesh bar = MeshTestsBuilder.Bar(3);
        MeshSelection selection = Select(bar);
        selection.SetElement(MeshElement.Edge);

        selection.SelectLoop(MeshHit.OfEdge(SolidEdge.Of(4, 5)), additive: false);

        selection.Edges.Should().BeEquivalentTo([SolidEdge.Of(4, 5), SolidEdge.Of(5, 6), SolidEdge.Of(6, 7), SolidEdge.Of(4, 7)]);
    }

    [Fact]
    public void AltShiftClickingALoopAddsItToTheSelection()
    {
        MeshSelection selection = Select(MeshTestsBuilder.Bar(3));
        selection.SetElement(MeshElement.Edge);
        selection.Select(MeshHit.OfEdge(SolidEdge.Of(0, 1)), additive: false);

        selection.SelectLoop(MeshHit.OfEdge(SolidEdge.Of(4, 5)), additive: true);

        selection.Edges.Should().Contain(SolidEdge.Of(0, 1)).And.HaveCount(5);
    }

    [Fact]
    public void AltClickingAFaceSelectsTheStripAcrossTheEdgeNearestTheMouse()
    {
        SolidMesh bar = MeshTestsBuilder.Bar(4);
        MeshSelection selection = Select(bar);
        selection.SetElement(MeshElement.Face);

        selection.SelectLoop(MeshHit.OfFace(4, SolidEdge.Of(4, 8)), additive: false);

        selection.Faces.Should().BeEquivalentTo([4, 5, 6, 7]);
    }

    [Fact]
    public void AltClickingAnEdgeInPointModeSelectsTheLoopsPoints()
    {
        MeshSelection selection = new MeshSelection(MeshTestsBuilder.Bar(3));

        selection.SelectLoop(MeshHit.OfEdge(SolidEdge.Of(4, 5)), additive: false);

        selection.Points.Should().BeEquivalentTo(new int[] { 4, 5, 6, 7 });
    }

    [Fact]
    public void AltClickingTheRimOfAHoleSelectsTheWholeRim()
    {
        SolidMesh open = MeshFillTestsBuilder.OpenTop();
        MeshSelection selection = new MeshSelection(open);
        selection.SetElement(MeshElement.Edge);

        selection.SelectLoop(MeshHit.OfEdge(SolidEdge.Of(2, 3)), additive: false);

        SolidEdge[] rim = new SolidEdge[] { SolidEdge.Of(2, 3), SolidEdge.Of(3, 7), SolidEdge.Of(6, 7), SolidEdge.Of(2, 6) };
        selection.Edges.Should().BeEquivalentTo(rim);
    }

    [Fact]
    public void ShiftAltClickingASelectedLoopTakesItOut()
    {
        MeshSelection selection = new MeshSelection(MeshTestsBuilder.Bar(3));
        selection.SetElement(MeshElement.Edge);
        selection.SelectLoop(MeshHit.OfEdge(SolidEdge.Of(4, 5)), additive: false);
        selection.Select(MeshHit.OfEdge(SolidEdge.Of(0, 1)), additive: true);

        selection.SelectLoop(MeshHit.OfEdge(SolidEdge.Of(5, 6)), additive: true);

        selection.Edges.Should().BeEquivalentTo(new SolidEdge[] { SolidEdge.Of(0, 1) });
    }

    [Fact]
    public void CtrlAltClickingAnEdgeSelectsItsRing()
    {
        MeshSelection selection = new MeshSelection(MeshTestsBuilder.Bar(3));
        selection.SetElement(MeshElement.Edge);

        selection.SelectRing(MeshHit.OfEdge(SolidEdge.Of(0, 4)), additive: false);

        SolidEdge[] ring = new SolidEdge[] { SolidEdge.Of(0, 4), SolidEdge.Of(1, 5), SolidEdge.Of(2, 6), SolidEdge.Of(3, 7) };
        selection.Edges.Should().BeEquivalentTo(ring);
    }

    [Fact]
    public void CtrlAltClickingInFaceModeSelectsTheFaceLoopAsBlender()
    {
        MeshSelection selection = new MeshSelection(MeshTestsBuilder.Bar(4));
        selection.SetElement(MeshElement.Face);

        selection.SelectRing(MeshHit.OfFace(4, SolidEdge.Of(4, 8)), additive: false);

        selection.Faces.Should().BeEquivalentTo(new int[] { 4, 5, 6, 7 });
    }

    [Fact]
    public void CtrlClickingAPointSelectsTheShortestPathFromTheActiveOne()
    {
        MeshSelection selection = new MeshSelection(MeshTestsBuilder.Bar(4));
        selection.Select(MeshHit.OfPoint(0), additive: false);

        selection.SelectPath(MeshHit.OfPoint(12));

        selection.Points.Should().BeEquivalentTo(new int[] { 0, 4, 8, 12 });
        selection.LastPicked.Should().Be(12, "the point clicked becomes the active one");
    }

    [Fact]
    public void CtrlClickingAlongASelectedPathTakesItOut()
    {
        MeshSelection selection = new MeshSelection(MeshTestsBuilder.Bar(4));
        selection.Select(MeshHit.OfPoint(0), additive: false);
        selection.SelectPath(MeshHit.OfPoint(12));

        selection.SelectPath(MeshHit.OfPoint(0));

        selection.Points.Should().BeEmpty();
    }

    [Fact]
    public void CtrlClickingWithNothingSelectedSelectsTheElementClicked()
    {
        MeshSelection selection = new MeshSelection(MeshTestsBuilder.Bar(4));

        selection.SelectPath(MeshHit.OfPoint(8));

        selection.Points.Should().BeEquivalentTo(new int[] { 8 });
    }

    [Fact]
    public void CtrlClickingAFaceSelectsTheFacesBetween()
    {
        MeshSelection selection = new MeshSelection(MeshTestsBuilder.Bar(4));
        selection.SetElement(MeshElement.Face);
        selection.Select(MeshHit.OfFace(0, SolidEdge.Of(0, 1)), additive: false);

        selection.SelectPath(MeshHit.OfFace(8, SolidEdge.Of(8, 9)));

        selection.Faces.Should().BeEquivalentTo(new int[] { 0, 4, 8 });
    }

    [Fact]
    public void CtrlClickingAnEdgeSelectsTheEdgesBetween()
    {
        MeshSelection selection = new MeshSelection(MeshTestsBuilder.Bar(4));
        selection.SetElement(MeshElement.Edge);
        selection.Select(MeshHit.OfEdge(SolidEdge.Of(0, 4)), additive: false);

        selection.SelectPath(MeshHit.OfEdge(SolidEdge.Of(8, 12)));

        SolidEdge[] path = new SolidEdge[] { SolidEdge.Of(0, 4), SolidEdge.Of(4, 8), SolidEdge.Of(8, 12) };
        selection.Edges.Should().BeEquivalentTo(path);
    }

    [Fact]
    public void LSelectsTheBoxUnderTheMouseAndShiftLTakesItOut()
    {
        SolidMesh boxes = MeshPathTestsBuilder.TwoBoxes();
        MeshSelection selection = new MeshSelection(boxes);
        selection.Select(MeshHit.OfPoint(0), additive: false);

        selection.SelectLinked(MeshHit.OfPoint(9), deselect: false);

        selection.Points.Should().HaveCount(9);
        selection.SelectLinked(MeshHit.OfPoint(9), deselect: true);
        selection.Points.Should().BeEquivalentTo(new int[] { 0 });
    }

    [Fact]
    public void CtrlLSelectsEverythingJoinedToTheSelection()
    {
        SolidMesh boxes = MeshPathTestsBuilder.TwoBoxes();
        MeshSelection selection = new MeshSelection(boxes);
        selection.SetElement(MeshElement.Face);
        selection.Select(MeshHit.OfFace(6, SolidEdge.Of(8, 9)), additive: false);

        selection.SelectLinkedToSelection();

        HashSet<int> second = MeshPathTestsBuilder.Range(6, 6);
        selection.Faces.Should().BeEquivalentTo(second);
    }

    [Fact]
    public void FollowsAMovedCopyOfTheSolidButNotOneWithOtherFaces()
    {
        SolidMesh box = MeshTestsBuilder.Box();
        MeshSelection selection = new(box);
        selection.Select(MeshHit.OfPoint(1), additive: false);
        SolidMesh moved = MeshEdit.Move(box, new HashSet<int> { 1 }, Vector3.UnitX);
        SolidMesh bar = MeshTestsBuilder.Bar(3);

        bool followsMoved = selection.TryFollow(moved);
        bool followsBar = selection.TryFollow(bar);

        followsMoved.Should().BeTrue();
        followsBar.Should().BeFalse();
        selection.Points.Should().Equal(1);
    }

    [Fact]
    public void HidingASelectedFaceHidesOnlyItAndLeavesTheEdgesAndPointsOtherFacesShow()
    {
        MeshSelection selection = Select(MeshTestsBuilder.Box());
        selection.SetElement(MeshElement.Face);
        selection.Select(MeshHit.OfFace(0, default(SolidEdge)), additive: false);

        bool hid = selection.Hide(false);

        hid.Should().BeTrue();
        selection.HiddenFaces.Should().Equal(0);
        selection.HiddenEdges.Should().BeEmpty();
        selection.HiddenPoints.Should().BeEmpty();
        selection.Faces.Should().BeEmpty("what is hidden is no longer selected");
    }

    [Fact]
    public void HidingTheThreeFacesOfACornerHidesTheCornerAndTheEdgesBetweenThem()
    {
        SolidMesh box = MeshTestsBuilder.Box();
        MeshSelection selection = Select(box);
        selection.SetElement(MeshElement.Face);
        List<int> faces = MeshSelectionTestsBuilder.GetFacesOf(box, 0);
        selection.SelectFaces(faces);

        selection.Hide(false);

        selection.HiddenFaces.Should().BeEquivalentTo(faces);
        selection.HiddenPoints.Should().Equal(0);
        selection.HiddenEdges.Should().HaveCount(3);
    }

    [Fact]
    public void HidingAPointHidesItsEdgesAndFaces()
    {
        SolidMesh box = MeshTestsBuilder.Box();
        MeshSelection selection = Select(box);
        selection.Select(MeshHit.OfPoint(0), additive: false);

        selection.Hide(false);

        List<int> faces = MeshSelectionTestsBuilder.GetFacesOf(box, 0);
        selection.HiddenPoints.Should().Equal(0);
        selection.HiddenEdges.Should().HaveCount(3);
        selection.HiddenFaces.Should().BeEquivalentTo(faces);
        selection.Points.Should().BeEmpty();
    }

    [Fact]
    public void HidingTheUnselectedHidesEverythingButTheSelection()
    {
        MeshSelection selection = Select(MeshTestsBuilder.Box());
        selection.SetElement(MeshElement.Face);
        selection.Select(MeshHit.OfFace(0, default(SolidEdge)), additive: false);

        selection.Hide(true);

        selection.HiddenFaces.Should().HaveCount(5);
        selection.HiddenEdges.Should().HaveCount(8, "only the selected face's four edges still touch a shown face");
        selection.HiddenPoints.Should().HaveCount(4);
        selection.Faces.Should().Equal(0);
    }

    [Fact]
    public void SelectAllAndInvertLeaveOutWhatIsHidden()
    {
        MeshSelection selection = Select(MeshTestsBuilder.Box());
        selection.SetElement(MeshElement.Face);
        selection.Select(MeshHit.OfFace(0, default(SolidEdge)), additive: false);
        selection.Hide(false);

        selection.SelectAll();
        int all = selection.Faces.Count;
        selection.Select(MeshHit.OfFace(1, default(SolidEdge)), additive: false);
        selection.InvertSelection();

        all.Should().Be(5);
        selection.Faces.Should().HaveCount(4);
        selection.Faces.Should().NotContain(0);
        selection.Faces.Should().NotContain(1);
    }

    [Fact]
    public void RevealShowsEverythingAndSelectsWhatWasHiddenBesideTheSelection()
    {
        MeshSelection selection = Select(MeshTestsBuilder.Box());
        selection.SetElement(MeshElement.Face);
        selection.Select(MeshHit.OfFace(0, default(SolidEdge)), additive: false);
        selection.Hide(false);
        selection.Select(MeshHit.OfFace(1, default(SolidEdge)), additive: false);

        bool revealed = selection.Reveal();

        revealed.Should().BeTrue();
        selection.HiddenFaces.Should().BeEmpty();
        selection.Faces.Should().BeEquivalentTo(new int[] { 0, 1 });
        selection.Reveal().Should().BeFalse("nothing is hidden any more");
    }

    [Fact]
    public void WhatIsHiddenStaysHiddenInAnEditedSolidWhereItStillIs()
    {
        SolidMesh box = MeshTestsBuilder.Box();
        MeshSelection selection = Select(box);
        selection.SetElement(MeshElement.Face);
        selection.Select(MeshHit.OfFace(0, default(SolidEdge)), additive: false);
        selection.Hide(false);
        int far = MeshSelectionTestsBuilder.GetFarFace(box, 0);
        HashSet<int> pushed = new HashSet<int>();
        pushed.Add(far);
        MeshResult extruded = MeshExtrude.Faces(box, pushed, 0.5f)!;
        MeshSelection next = new MeshSelection(extruded.Solid);

        next.KeepHidden(selection);

        next.HiddenFaces.Should().ContainSingle();
        int kept = -1;
        foreach (int face in next.HiddenFaces)
        {
            kept = face;
        }

        MeshSelectionTestsBuilder.GetMiddle(extruded.Solid, kept).Should().Be(MeshSelectionTestsBuilder.GetMiddle(box, 0));
    }

    [Fact]
    public void ClickedPointsAreRememberedInTheOrderTheyWerePicked()
    {
        MeshSelection selection = Select(MeshTestsBuilder.Box());
        selection.Select(MeshHit.OfPoint(3), additive: false);
        selection.Select(MeshHit.OfPoint(5), additive: true);
        selection.Select(MeshHit.OfPoint(6), additive: true);
        int first = selection.FirstPicked;
        int last = selection.LastPicked;

        selection.Select(MeshHit.OfPoint(6), additive: true);
        int lastAfterToggle = selection.LastPicked;
        selection.Select(MeshHit.OfPoint(1), additive: false);

        first.Should().Be(3);
        last.Should().Be(6);
        lastAfterToggle.Should().Be(5, "a point clicked off leaves the order");
        selection.FirstPicked.Should().Be(1, "a plain click starts the order again");
        selection.LastPicked.Should().Be(1);
    }

    [Fact]
    public void PointsSelectedOtherwiseThanByAClickHaveNoOrder()
    {
        MeshSelection selection = Select(MeshTestsBuilder.Box());
        selection.Select(MeshHit.OfPoint(3), additive: false);

        selection.SelectAll();
        int kept = selection.FirstPicked;
        selection.Clear();

        kept.Should().Be(3, "selecting all keeps the clicked order, as Blender's");
        selection.FirstPicked.Should().Be(-1);
        selection.LastPicked.Should().Be(-1);
    }
}
