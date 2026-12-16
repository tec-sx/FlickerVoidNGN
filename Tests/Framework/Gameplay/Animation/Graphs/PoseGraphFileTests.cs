using System.Collections.Generic;
using System.Text.Json;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Framework.Gameplay.Animation.Tests.Graphs;

public class PoseGraphFileTests
{
    [Fact]
    public void KeepsWhereAToolDrewItsNodesStatesAndNotesWhichTheGameIgnores()
    {
        string json = "{ \"nodes\": [ { \"type\": \"output\", \"id\": \"Output\", \"x\": 120, \"y\": -40 } ],"
            + " \"comments\": [ { \"x\": 5, \"y\": 6, \"text\": \"Feet last\" } ],"
            + " \"previewMotions\": [ \"Characters/Hero.slmotions\" ],"
            + " \"machines\": { \"FullBody\": { \"states\": { \"Idle\": { \"x\": 30, \"y\": 70 } },"
            + " \"comments\": [ { \"x\": 1, \"y\": 2, \"text\": \"Ground\" } ] } } }";

        PoseGraphFile file = AnimationTestFiles.ReadGraph(json);

        file.Nodes[0].X.Should().Be(120);
        file.Nodes[0].Y.Should().Be(-40);
        file.Comments.Should().ContainSingle();
        file.Comments[0].Text.Should().Be("Feet last");
        file.Comments[0].X.Should().Be(5);
        file.PreviewMotions.Should().Equal("Characters/Hero.slmotions");
        SetupMachine machine = file.Machines["FullBody"];
        machine.States["Idle"].X.Should().Be(30);
        machine.States["Idle"].Y.Should().Be(70);
        machine.Comments[0].Text.Should().Be("Ground");
        machine.Comments[0].Y.Should().Be(2);
    }

    [Fact]
    public void ToolsListTheKindsOfNodeConditionTimelineClipAndBlockByName()
    {
        AnimationTypes types = new AnimationTypes();
        types.RegisterTimelineBlock("note", CreateNote);

        List<string> nodes = new List<string>(types.NodeNames);
        List<string> conditions = new List<string>(types.ConditionNames);
        List<string> clips = new List<string>(types.TimelineClipNames);
        List<string> blocks = new List<string>(types.TimelineBlockNames);

        nodes.Should().Contain("output").And.Contain("clip").And.Contain("twist");
        conditions.Should().Equal("parameter", "animationTag", "stateDone");
        clips.Should().Contain("play").And.Contain("sound");
        blocks.Should().Equal("note");
        types.CreateTimelineBlock("note").Should().BeOfType<NoteBlock>();
        types.CreateTimelineBlock("none").Should().BeNull();
    }

    private static TimelineBlock CreateNote()
    {
        return new NoteBlock();
    }

    private sealed class NoteBlock : TimelineBlock
    {
        public override void Read(JsonElement data, AnimationReader reader)
        {
        }
    }
}
