using System;
using System.Linq;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Acts;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Extensions.Acts;
using Straylight.Framework.Animation.Timelines;

namespace Straylight.Editor.Tests.Acts;

[Collection(GameCollection.Name)]
public sealed class ActEditorViewModelTests : IDisposable
{
    // One second in, two that go round and one out.
    private const string LastingAct = """
        { "roles": [ { "name": "Lead" }, { "name": "Other" } ], "versions": [ { "name": "Standing",
          "marks": { "Lead": { "at": [0, -0.45] }, "Other": { "at": [0, 0.45], "facing": 180 } },
          "enter": { "lanes": [ { "binding": "Lead", "kind": "look", "clips": [ { "type": "look", "target": { "binding": "Other", "place": "head" }, "length": 1 } ] } ] },
          "hold": { "lanes": [ { "binding": "Lead", "kind": "look", "clips": [ { "type": "look", "target": { "binding": "Other", "place": "head" }, "length": 2 } ] } ] },
          "leave": { "lanes": [ { "binding": "Lead", "kind": "look", "clips": [ { "type": "look", "target": { "binding": "Other", "place": "head" }, "length": 1 } ] } ] } } ] }
        """;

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
        editor.Lanes.Chosen.Should().Be("Mine");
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

    [Fact]
    public void ThePartsAreBandsOneAfterTheOtherAndEachIsKeptFromItsOwnStart()
    {
        ActEditorViewModel editor = _builder.BuildFrom(LastingAct);
        SetupTimelinesViewModel lanes = editor.Lanes;

        lanes.Timeline.Regions.Select(static band => band.Name).Should().Equal("Enter", "Hold", "Leave");
        lanes.Timeline.Regions.Select(static band => band.Start).Should().Equal(0, 1, 3);
        lanes.File!.Lanes.Should().ContainSingle("the same lane of all three parts is one");
        lanes.File.Lanes[0].Clips.Select(static clip => clip.Start).Should().Equal(0, 1, 3);

        lanes.AddAt(lanes.File.Lanes[0], 2.5);
        lanes.ClipLength = 1;

        JsonObject version = _builder.ReadVersion();
        ((JsonArray)version["hold"]!["lanes"]![0]!["clips"]!).Count.Should().Be(2);
        ((JsonArray)version["enter"]!["lanes"]![0]!["clips"]!).Count.Should().Be(1);
        version["hold"]!["lanes"]![0]!["clips"]![1]!["start"]!.GetValue<double>().Should().BeApproximately(1.5, 1e-3);
        double end = lanes.Timeline.Regions[2].Start;
        end.Should().BeGreaterThan(3, "the hold has grown, so the leave moves along");
        lanes.File.Lanes[0].Clips[2].Start.Should().BeApproximately((float)end, 1e-3f);
        ((JsonArray)version["leave"]!["lanes"]![0]!["clips"]!)[0]!["start"].Should().BeNull("it is where it was in its part");
    }

    [Fact]
    public void ThePartAndItsTimeAreThoseOfTheBandAtTheTimeShown()
    {
        ActEditorViewModel editor = _builder.BuildFrom(LastingAct);

        float time;
        editor.FindPart(0.5, out time).Should().Be(ActStateType.Enter);
        editor.FindPart(1.25, out time).Should().Be(ActStateType.Hold);
        time.Should().BeApproximately(0.25f, 1e-4f);
        editor.FindPart(3.5, out time).Should().Be(ActStateType.Leave);
        time.Should().BeApproximately(0.5f, 1e-4f);
    }

    [Fact]
    public void WhatAVersionNeedsIsAddedByItsKindWithTheActsRolesToPickFrom()
    {
        ActEditorViewModel editor = _builder.Build();

        editor.Needs!.AddKind("distance");
        RuleFieldViewModel need = (RuleFieldViewModel)editor.Needs.Items[0];
        ChoiceFieldViewModel of = (ChoiceFieldViewModel)need.Fields[0];
        of.Value = of.Options[1];

        editor.Problems.Should().BeEmpty();
        editor.File!.Versions[0].Needs[0].Role.Should().Be(1);
        _builder.ReadVersion()["needs"]!.ToJsonString().Should().Be("[{\"type\":\"distance\",\"of\":\"Other\"}]");
        editor.Needs.Remove(editor.Needs.Items[0]);
        _builder.ReadVersion().ContainsKey("needs").Should().BeFalse();
    }

    [Fact]
    public void WhatIsAskedOfARoleIsWrittenUnderTheRoleChosen()
    {
        ActEditorViewModel editor = _builder.Build();
        editor.ChooseRole(1);

        editor.When!.AddKind("hasTag");

        RuleFieldViewModel rule = (RuleFieldViewModel)editor.When.Items[0];
        AssetFieldViewModel tag = rule.Fields.OfType<AssetFieldViewModel>().Single();
        tag.Picker.Choose("Role.Porter");
        editor.When.Problem.Should().BeEmpty();
        _builder.ReadVersion()["when"]!["Other"]!.ToJsonString().Should().Be("[{\"type\":\"hasTag\",\"tag\":\"Role.Porter\"}]");
        editor.Asked = "Lead";
        editor.When!.Items.Should().BeEmpty();
        editor.AskedOfOthers.Should().Be("Other");
    }

    [Fact]
    public void SomebodyPutInTheRingGivesUpTheirMarkAndTheRingIsMadeWiderByThem()
    {
        ActEditorViewModel editor = _builder.Build();
        editor.ChooseRole(1);

        editor.OnRing = true;
        editor.MoveMark(1, new Vector2(0.6f, 0.8f), 0);

        editor.Problems.Should().BeEmpty();
        editor.RingRadius.Should().Be(100);
        JsonObject version = _builder.ReadVersion();
        ((JsonObject)version["marks"]!).ContainsKey("Other").Should().BeFalse();
        editor.OnRing = false;
        editor.Problems.Should().BeEmpty();
        editor.HasMark.Should().BeTrue();
        _builder.ReadVersion().ContainsKey("ring").Should().BeFalse();
    }

    [Fact]
    public void TheKeysOverTheStageStepTheLanesAndShowAGhost()
    {
        ActEditorViewModel editor = _builder.Build();
        editor.Lanes.Time = 1;

        Press(ViewportKey.Comma);
        editor.Lanes.Time.Should().BeApproximately(1 - (1 / SetupTimelinesViewModel.FramesPerSecond), 1e-6);
        Press(ViewportKey.Period);
        editor.Lanes.Time.Should().BeApproximately(1, 1e-6);
        Press(ViewportKey.End);
        editor.Lanes.Time.Should().BeApproximately(2.4, 1e-3);
        Press(ViewportKey.Home);
        editor.Lanes.Time.Should().Be(0);
        Press(ViewportKey.G);
        editor.GetGhost(1).Should().Be(0.85f, "with nobody chosen it is the last person's");
        Press(ViewportKey.G);
        editor.GetGhost(1).Should().Be(0);
        Press(ViewportKey.V, ChordModifiers.Shift);
        editor.ShowsLacks.Should().BeFalse();
    }

    private void Press(ViewportKey key, ChordModifiers modifiers = ChordModifiers.None)
    {
        _builder.Main.Viewport.KeyPressed(key, ViewportButtons.None, modifiers).Should().BeTrue();
    }
}
