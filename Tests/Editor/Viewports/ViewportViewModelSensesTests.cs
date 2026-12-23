using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Senses;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Senses.Awareness;

namespace Straylight.Editor.Tests.Viewports;

[Collection(GameCollection.Name)]
public sealed class ViewportViewModelSensesTests : IDisposable
{
    private readonly ViewportViewModelSensesTestsBuilder _builder = new ViewportViewModelSensesTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ADraggedHandleWritesHowFarItSeesInOneStep()
    {
        ViewportViewModel viewport = _builder.Build();
        Vector2 from = _builder.Find(SightHandleType.Range);
        Vector2 to = _builder.Project(new Vector3(0, 0, 7));

        _builder.Drag(from, to);
        double range = _builder.Keeper.Entry["perceiver"]!["sightRange"]!.GetValue<double>();
        viewport.Scene.History.Undo();
        double undone = _builder.Keeper.Entry["perceiver"]!["sightRange"]!.GetValue<double>();

        range.Should().BeApproximately(7, 0.2);
        undone.Should().Be(10);
    }

    [Fact]
    public void TheHandleAtTheConesEdgeWritesHowWideItSees()
    {
        _builder.Build();
        Vector2 from = _builder.Find(SightHandleType.Angle);
        Vector2 to = _builder.Project(new Vector3(5, 0, 5));

        _builder.Drag(from, to);

        _builder.Keeper.Entry["perceiver"]!["sightAngle"]!.GetValue<double>().Should().BeApproximately(90, 2);
    }

    [Fact]
    public void WhatTheyNoticeIsKnownBeforeThemHeardBehindAndNothingBehindAWall()
    {
        ViewportViewModel viewport = _builder.Build();
        string before = _builder.Keeper.Entry.ToJsonString();

        NoticePreview notice = _builder.AskAll();

        notice.Field.Get(new Vector3(0.2f, 0, 5)).Should().Be(NoticeCellType.Known);
        notice.Field.Get(new Vector3(0.2f, 0, -2)).Should().Be(NoticeCellType.Heard);
        notice.Field.Get(new Vector3(0.2f, 0, -9)).Should().Be(NoticeCellType.None);
        notice.Field.Get(new Vector3(-6.6f, 0, 6.6f)).Should().Be(NoticeCellType.None, "the wall stands before it");
        _builder.Keeper.Entry.ToJsonString().Should().Be(before);
        viewport.Scene.History.CanUndo.Should().BeFalse();
    }

    [Fact]
    public void TheOneAtTheMouseIsToldInWords()
    {
        ViewportViewModel viewport = _builder.Build();
        NoticePreview notice = _builder.AskAll();

        viewport.PointerMoved(_builder.Project(new Vector3(0, 0, 4)), ViewportViewModelSensesTestsBuilder.Width, ViewportViewModelSensesTestsBuilder.Height);
        notice.Advance();
        string seen = notice.Verdict;
        AwarenessType stage = notice.Notice.Stage;
        viewport.PointerMoved(_builder.Project(new Vector3(0, 0, -2)), ViewportViewModelSensesTestsBuilder.Width, ViewportViewModelSensesTestsBuilder.Height);
        notice.Advance();

        notice.HasReadout.Should().BeTrue();
        seen.Should().StartWith("Known in ");
        stage.Should().Be(AwarenessType.Sure);
        notice.Verdict.Should().Be("Not seen");
        notice.Reason.Should().Be("Outside the view");
        notice.HeardText.Should().Contain("m to go");
    }

    [Fact]
    public void NAndEscapeLeaveAndWithNobodySelectedItOnlyWarns()
    {
        ViewportViewModel viewport = _builder.Build();
        viewport.KeyPressed(ViewportKey.N, ViewportButtons.None);
        bool wasOn = viewport.Notice.IsOn;
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);
        bool isLeft = !viewport.Notice.IsOn;
        viewport.Selection.Select(viewport.Scene.Find("Lamp")!);
        viewport.KeyPressed(ViewportKey.N, ViewportButtons.None);

        wasOn.Should().BeTrue();
        isLeft.Should().BeTrue();
        viewport.Notice.IsOn.Should().BeFalse();
    }
}
