using System;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Acts;
using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Framework.Animation.Timelines;

namespace Straylight.Editor.Tests.Acts;

[Collection(GameCollection.Name)]
public sealed class ActEditorViewModelTests : IDisposable
{
    private readonly ActEditorViewModelTestsBuilder _builder = new ActEditorViewModelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void WhatNewMakesCanBePlayedAndShowsItsLanesUnderTheView()
    {
        ActEditorViewModel editor = _builder.Build();

        editor.Problems.Should().BeEmpty();
        editor.File!.People.Should().Be(2);
        editor.Shown.Should().Be(0);
        _builder.Main.Docks.Lanes.IsShown.Should().BeTrue();
        editor.Lanes.Chosen.Should().Be("Enter");
        editor.Lanes.File!.Lanes.Count.Should().Be(5);
    }

    [Fact]
    public void AMarkThatIsMovedIsKeptInCentimetresAndUndone()
    {
        ActEditorViewModel editor = _builder.Build();
        SetupTimelinesViewModel lanes = editor.Lanes;
        lanes.Time = 1;

        editor.MoveMark(1, new Vector2(0.2f, 0.55f), 170);
        editor.ChooseRole(1);

        editor.PlaceRight.Should().Be(20);
        editor.PlaceAhead.Should().Be(55);
        editor.Facing.Should().Be(170);
        editor.File!.Versions[0].Marks[1].At.Should().Be(new Vector2(0.2f, 0.55f));
        lanes.Time.Should().Be(1, "the lanes stay as they are while a mark is dragged");
        _builder.Undo();
        editor.PlaceAhead.Should().Be(45);
    }

    [Fact]
    public void ARoleThatIsAddedMayBeMissedAndStandsAwayFromTheOthers()
    {
        ActEditorViewModel editor = _builder.Build();

        editor.AddRoleCommand.Execute(null);

        editor.ChosenName.Should().Be("Helper");
        editor.IsOptional.Should().BeTrue();
        editor.File!.People.Should().Be(3);
        Vector2 at = editor.File.Versions[0].Marks[2].At;
        Vector2.Distance(at, editor.File.Versions[0].Marks[0].At).Should().BeGreaterThan(0.79f);
        Vector2.Distance(at, editor.File.Versions[0].Marks[1].At).Should().BeGreaterThan(0.79f);
        editor.Lanes.AddLane(TimelineLaneKind.Look);
        editor.Lanes.SelectedLane!.Binding.Should().Be("Helper", "a new lane goes to whoever is chosen");
    }

    [Fact]
    public void ARoleIsCalledOtherwiseWhereverTheActNamesIt()
    {
        ActEditorViewModel editor = _builder.Build();
        editor.ChooseRole(1);

        editor.ChosenName = "Guest";

        editor.Problems.Should().BeEmpty();
        editor.ChosenName.Should().Be("Guest");
        string text = _builder.Read().ToJsonString();
        text.Should().NotContain("\"Other\"");
    }

    [Fact]
    public void ARoleTakenOutTakesItsLanesAndWhatGoesToItAlong()
    {
        ActEditorViewModel editor = _builder.Build();
        editor.AddRoleCommand.Execute(null);
        editor.Lanes.AddLane(TimelineLaneKind.Look);

        editor.ChooseRole(2);
        editor.CanRemove.Should().BeTrue();
        editor.RemoveCommand.Execute(null);

        editor.Problems.Should().BeEmpty();
        editor.File!.People.Should().Be(2);
        editor.Lanes.File!.Lanes.Count.Should().Be(5);
        _builder.Undo();
        editor.File!.People.Should().Be(3);
        editor.Lanes.File!.Lanes.Count.Should().Be(6);
    }

    [Fact]
    public void WhatIsNotUnderstoodStaysAsItWas()
    {
        JsonObject act = (JsonObject)JsonNode.Parse(ActPresets.WriteNew(string.Empty))!;
        act["mood"] = "warm";
        JsonObject version = (JsonObject)act["versions"]![0]!;
        version["hold"] = JsonNode.Parse("{ \"lanes\": [ { \"binding\": \"Lead\", \"kind\": \"juggle\" } ] }");
        string hold = version["hold"]!.ToJsonString();
        ActEditorViewModel editor = _builder.BuildFrom(act.ToJsonString());
        editor.HasProblems.Should().BeTrue();

        editor.Patience = 12;

        _builder.Read()["mood"]!.ToString().Should().Be("warm");
        _builder.ReadVersion()["hold"]!.ToJsonString().Should().Be(hold);
        _builder.Read()["patience"]!.ToJsonString().Should().Be("12");
    }

    [Fact]
    public void AClipMovedOnTheLanesIsWrittenIntoItsPartWithoutWhatTheActGives()
    {
        ActEditorViewModel editor = _builder.Build();

        editor.Lanes.AddAt(editor.Lanes.File!.Lanes[0], 2.5);

        JsonObject enter = (JsonObject)_builder.ReadVersion()["enter"]!;
        enter.ContainsKey("bindings").Should().BeFalse();
        enter.ContainsKey("atEnd").Should().BeFalse();
        enter["cutUntil"]!.ToString().Should().Be("Use");
        ((JsonArray)enter["lanes"]![0]!["clips"]!).Count.Should().Be(2);
        _builder.Undo();
        editor.Lanes.File!.Lanes[0].Clips.Count.Should().Be(1);
    }
}
