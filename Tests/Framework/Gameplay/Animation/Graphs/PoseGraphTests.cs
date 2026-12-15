using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Straylight.Framework.Rules;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Playables;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using static Straylight.Framework.Gameplay.Animation.Tests.Graphs.PoseGraphTestsBuilder;

namespace Straylight.Framework.Gameplay.Animation.Tests.Graphs;

public class PoseGraphTests
{
    private readonly PoseGraphTestsBuilder _builder = new();

    [Fact]
    public void AScopeWiredToTheOutputGivesWhatPlaysInIt()
    {
        _builder.With(new ScopeNode { Id = "body", Scope = "FullBody" }).WithOutput("body");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.Play("FullBody", new ClipPlayable(_builder.Bind(Wave)));
        instance.Update(0.25f);
        PoseBuffer pose = instance.Evaluate();

        ShouldMatch(pose, _builder.Sample(Wave, 0.25f));
    }

    [Fact]
    public void AScopesClipIsHeldAtATimeSetAndPlaysOnFromThere()
    {
        _builder.With(new ScopeNode { Id = "body", Scope = "FullBody" }).WithOutput("body");
        PoseGraphInstance instance = _builder.BuildInstance();
        instance.Play("FullBody", new ClipPlayable(_builder.Bind(Wave)));
        instance.Update(0.5f);

        instance.SetTime("FullBody", 0.2f);
        instance.Update(0);
        PoseBuffer held = _builder.Copy(instance.Evaluate());
        instance.SetTime("FullBody", 0.2f);
        instance.Update(0.05f);
        PoseBuffer played = instance.Evaluate();

        ShouldMatch(held, _builder.Sample(Wave, 0.2f));
        ShouldMatch(played, _builder.Sample(Wave, 0.25f));
        instance.GetTime("FullBody").Should().BeApproximately(0.25f, 1e-6f);
        instance.Cuts.Should().Be(2, "each set time is a cut");
    }

    [Fact]
    public void AnUnlinkedOutputAndAScopeWithNothingInItGiveTheRestPose()
    {
        PoseGraphTestsBuilder unlinked = new();
        unlinked.With(new OutputNode { Id = "output" });
        PoseGraphInstance first = unlinked.BuildInstance();
        _builder.With(new ScopeNode { Id = "body", Scope = "FullBody" }).WithOutput("body");
        PoseGraphInstance second = _builder.BuildInstance();

        first.Update(0.1f);
        second.Update(0.1f);

        ShouldMatch(first.Evaluate(), unlinked.Body.RestPose);
        ShouldMatch(second.Evaluate(), _builder.Body.RestPose);
    }

    [Fact]
    public void ABlendWeighsItsInputs()
    {
        _builder.WithClipNode("wave", Wave)
            .WithClipNode("nod", Nod)
            .With(new BlendNode { Id = "blend", Weight = 0.3f })
            .Link("wave", "blend", "A")
            .Link("nod", "blend", "B")
            .WithOutput("blend");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.Update(0.4f);
        PoseBuffer pose = instance.Evaluate();

        PoseBuffer expected = _builder.Blend(_builder.Sample(Wave, 0.4f), _builder.Sample(Nod, 0.4f), 0.3f);
        ShouldMatch(pose, expected);
    }

    [Fact]
    public void AParameterDrivesABlendsWeight()
    {
        _builder.WithParameter("lean", "Lean").WithBlendBy("lean");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.SetParameter("Lean", 0.8f);
        instance.Update(0.4f);
        PoseBuffer pose = instance.Evaluate();

        PoseBuffer expected = _builder.Blend(_builder.Sample(Wave, 0.4f), _builder.Sample(Nod, 0.4f), 0.8f);
        ShouldMatch(pose, expected);
    }

    [Fact]
    public void ABlendByMaskLayersPartOfTheBody()
    {
        _builder.WithClipNode("nod", Nod)
            .WithClipNode("wave", Wave)
            .With(new BlendByMaskNode { Id = "layer", Mask = "Upper", Weight = 0.6f })
            .Link("nod", "layer", "Base")
            .Link("wave", "layer", "Layer")
            .WithOutput("layer");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.Update(0.3f);
        PoseBuffer pose = instance.Evaluate();

        PoseBuffer expected = _builder.Body.CreatePose();
        PoseMath.BlendMasked(_builder.Sample(Nod, 0.3f), _builder.Sample(Wave, 0.3f), 0.6f, _builder.Skeleton.FindMask("Upper")!.Weights, expected);
        ShouldMatch(pose, expected);
    }

    [Fact]
    public void TheInputsOfABlendByMaskSampleOnlyTheJointsTheyShow()
    {
        _builder.WithClipNode("nod", Nod)
            .WithClipNode("wave", Wave)
            .With(new BlendByMaskNode { Id = "layer", Mask = "Arms" })
            .Link("nod", "layer", "Base")
            .Link("wave", "layer", "Layer")
            .WithOutput("layer");

        PoseGraph graph = _builder.Build();

        string[] arms = ["arm_l", "hand_l", "arm_r", "hand_r"];
        float[] layer = graph.GetNeed("wave", 0).ToArray();
        float[] under = graph.GetNeed("nod", 0).ToArray();
        for (int joint = 0; joint < _builder.Skeleton.JointCount; joint++)
        {
            bool arm = arms.Contains(_builder.Skeleton.Names[joint]);
            layer[joint].Should().Be(arm ? 1 : 0, _builder.Skeleton.Names[joint]);
            under[joint].Should().Be(arm ? 0 : 1, _builder.Skeleton.Names[joint]);
        }
    }

    [Fact]
    public void TheTalksExampleGraphNeedsTwoBuffers()
    {
        _builder.With(new ScopeNode { Id = "locomotion", Scope = "FullBody" })
            .With(new ScopeNode { Id = "actions", Scope = "UpperBody" })
            .With(new BlendByMaskNode { Id = "upper", Mask = "Upper" })
            .WithClipNode("look", Sway)
            .WithParameter("looking", "Look")
            .With(new BlendByMaskNode { Id = "lookLayer", Mask = "Spine" })
            .WithClipNode("breathe", Nod)
            .With(new AdditiveNode { Id = "detail", Weight = 0.5f })
            .WithClipNode("hit", Kick)
            .WithParameter("hitting", "Hit")
            .With(new SmoothBlendNode { Id = "reaction" })
            .Link("locomotion", "upper", "Base")
            .Link("actions", "upper", "Layer")
            .Link("upper", "lookLayer", "Base")
            .Link("look", "lookLayer", "Layer")
            .Link("looking", "lookLayer", "Weight")
            .Link("lookLayer", "detail", "Base")
            .Link("breathe", "detail", "Add")
            .Link("detail", "reaction", "A")
            .Link("hit", "reaction", "B")
            .Link("hitting", "reaction", "On")
            .WithOutput("reaction");

        PoseGraph graph = _builder.Build();

        graph.BufferCount.Should().Be(2);
    }

    [Fact]
    public void AChainOfBlendsIsFusedIntoOneNodeThatGivesTheNormalisedWeightedSum()
    {
        _builder.WithClipNode("wave", Wave)
            .WithClipNode("nod", Nod)
            .WithClipNode("kick", Kick)
            .WithClipNode("sway", Sway)
            .With(new BlendNode { Id = "first", Weight = 0.5f })
            .With(new BlendNode { Id = "second", Weight = 0.25f })
            .With(new BlendNode { Id = "third", Weight = 0.2f })
            .Link("wave", "first", "A")
            .Link("nod", "first", "B")
            .Link("first", "second", "A")
            .Link("kick", "second", "B")
            .Link("second", "third", "A")
            .Link("sway", "third", "B")
            .WithOutput("third");
        PoseGraph graph = _builder.Build();
        PoseGraphInstance instance = new(graph);

        instance.Update(0.3f);
        PoseBuffer pose = instance.Evaluate();

        graph.Schedule.OfType<FusedBlendNode>().Should().ContainSingle();
        graph.Schedule.OfType<BlendNode>().Should().BeEmpty();
        graph.BufferCount.Should().Be(2);
        PoseBuffer expected = _builder.WeightedSum(
            (_builder.Sample(Wave, 0.3f), 0.3f),
            (_builder.Sample(Nod, 0.3f), 0.3f),
            (_builder.Sample(Kick, 0.3f), 0.2f),
            (_builder.Sample(Sway, 0.3f), 0.2f));
        ShouldMatch(pose, expected);
    }

    [Fact]
    public void ABranchWeighedOutIsNotEvaluated()
    {
        CountingNode counting = new() { Id = "counting" };
        _builder.WithClipNode("wave", Wave)
            .With(counting)
            .WithParameter("mix", "Mix")
            .With(new BlendNode { Id = "blend" })
            .Link("wave", "blend", "A")
            .Link("counting", "blend", "B")
            .Link("mix", "blend", "Weight")
            .WithOutput("blend");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.SetParameter("Mix", 0);
        instance.Update(0.1f);
        instance.Evaluate();
        int weighedOut = counting.Evaluations;
        instance.SetParameter("Mix", 0.5f);
        instance.Update(0.1f);
        instance.Evaluate();

        weighedOut.Should().Be(0);
        counting.Evaluations.Should().Be(1);
    }

    [Fact]
    public void ANodeFeedingTwoOthersIsEvaluatedOncePerFrame()
    {
        CountingNode counting = new() { Id = "counting" };
        _builder.WithClipNode("wave", Wave)
            .With(counting)
            .With(new BlendByMaskNode { Id = "arms", Mask = "Arms" })
            .With(new BlendByMaskNode { Id = "spine", Mask = "Spine" })
            .Link("wave", "arms", "Base")
            .Link("counting", "arms", "Layer")
            .Link("arms", "spine", "Base")
            .Link("counting", "spine", "Layer")
            .WithOutput("spine");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.Update(0.1f);
        instance.Evaluate();

        counting.Evaluations.Should().Be(1);
    }

    [Fact]
    public void ASmoothBlendEasesOverItsBlendTimeAndASkippedBranchHoldsItsPlace()
    {
        _builder.WithClipNode("wave", Wave)
            .WithClipNode("nod", Nod)
            .WithParameter("hit", "Hit")
            .With(new SmoothBlendNode { Id = "reaction", BlendTime = 1 })
            .Link("wave", "reaction", "A")
            .Link("nod", "reaction", "B")
            .Link("hit", "reaction", "On")
            .WithOutput("reaction");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.Update(0.1f);
        PoseBuffer before = _builder.Copy(instance.Evaluate());
        instance.SetParameter("Hit", 1);
        instance.Update(0.5f);
        PoseBuffer halfway = _builder.Copy(instance.Evaluate());
        instance.Update(0.5f);
        PoseBuffer after = instance.Evaluate();

        ShouldMatch(before, _builder.Sample(Wave, 0.1f));
        ShouldMatch(halfway, _builder.Blend(_builder.Sample(Wave, 0.6f), _builder.Sample(Nod, 0.5f), 0.5f));
        ShouldMatch(after, _builder.Sample(Nod, 1));
    }

    [Fact]
    public void ARemapMapsOneRangeOntoAnotherAndClampsUnlessToldNot()
    {
        _builder.WithParameter("speed", "Speed")
            .With(new RemapNode { Id = "remap", From = new Vector2(0.5f, 1), To = new Vector2(10, 20) })
            .With(new RemapNode { Id = "unclamped", From = new Vector2(0.5f, 1), To = new Vector2(10, 20), Clamp = false })
            .Link("speed", "remap", "In")
            .Link("speed", "unclamped", "In")
            .With(new BlendNode { Id = "both" })
            .Link("unclamped", "both", "Weight")
            .WithBlendBy("remap");
        _builder.Link("both", "blend", "A");
        _builder.File.Links.RemoveAll(link => link.From == "wave" && link.To == "blend");
        _builder.Link("wave", "both", "A");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.SetParameter("Speed", 0.75f);
        instance.Update(0.1f);
        float inside = instance.GetValue("remap");
        instance.SetParameter("Speed", 2);
        instance.Update(0.1f);

        inside.Should().BeApproximately(15, 1e-5f);
        instance.GetValue("remap").Should().BeApproximately(20, 1e-5f);
        instance.GetValue("unclamped").Should().BeApproximately(40, 1e-5f);
    }

    [Fact]
    public void ACurvePassesThroughItsKeysAndHoldsItsEnds()
    {
        _builder.WithParameter("time", "Time")
            .With(new CurveNode { Id = "curve", Keys = [new Vector2(0, 0), new Vector2(1, 10), new Vector2(2, 0)] })
            .Link("time", "curve", "In")
            .WithBlendBy("curve");
        PoseGraphInstance instance = _builder.BuildInstance();

        float[] values = new float[3];
        float[] times = [1.5f, -1, 3];
        for (int index = 0; index < times.Length; index++)
        {
            instance.SetParameter("Time", times[index]);
            instance.Update(0.1f);
            values[index] = instance.GetValue("curve");
        }

        values.Should().Equal([5, 0, 0], (actual, expected) => MathF.Abs(actual - expected) < 1e-5f);
    }

    [Fact]
    public void ASpringFollowsItsInputWithoutOvershooting()
    {
        _builder.WithParameter("target", "Target")
            .With(new SpringNode { Id = "spring", Time = 0.5f })
            .Link("target", "spring", "In")
            .WithBlendBy("spring");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.Update(0.1f);
        float start = instance.GetValue("spring");
        instance.SetParameter("Target", 1);
        List<float> values = [];
        for (int frame = 0; frame < 50; frame++)
        {
            instance.Update(0.1f);
            values.Add(instance.GetValue("spring"));
        }

        start.Should().Be(0);
        values.Should().BeInAscendingOrder();
        values.Should().OnlyContain(value => value <= 1);
        values[0].Should().BeInRange(0.01f, 0.5f);
        values[^1].Should().BeApproximately(1, 1e-3f);
    }

    [Fact]
    public void ASelectPicksTheValueAtTheNearestIndex()
    {
        _builder.WithParameter("index", "Index")
            .With(new SelectNode { Id = "select", Values = [1, 2, 3] })
            .Link("index", "select", "Index")
            .WithBlendBy("select");
        PoseGraphInstance instance = _builder.BuildInstance();

        List<float> values = [];
        foreach (float index in new[] { 1.6f, 0.4f, 9, -2 })
        {
            instance.SetParameter("Index", index);
            instance.Update(0.1f);
            values.Add(instance.GetValue("select"));
        }

        values.Should().Equal(3, 1, 3, 1);
    }

    [Fact]
    public void ABlendByValueBlendsTheTwoInputsAroundTheValue()
    {
        _builder.WithClipNode("wave", Wave)
            .WithClipNode("nod", Nod)
            .WithClipNode("kick", Kick)
            .WithParameter("speed", "Speed")
            .With(new BlendByValueNode { Id = "gait", Positions = [0, 1, 2] })
            .Link("speed", "gait", "Value")
            .Link("wave", "gait", "0")
            .Link("nod", "gait", "1")
            .Link("kick", "gait", "2")
            .WithOutput("gait");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.SetParameter("Speed", 1.5f);
        instance.Update(0.2f);
        PoseBuffer pose = instance.Evaluate();

        ShouldMatch(pose, _builder.Blend(_builder.Sample(Nod, 0.2f), _builder.Sample(Kick, 0.2f), 0.5f));
    }

    [Fact]
    public void AnAdditiveAddsAClipsDifferenceFromTheRestPose()
    {
        _builder.WithClipNode("nod", Nod)
            .WithClipNode("wave", Wave)
            .With(new AdditiveNode { Id = "detail", Weight = 0.5f })
            .Link("nod", "detail", "Base")
            .Link("wave", "detail", "Add")
            .WithOutput("detail");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.Update(0.7f);
        PoseBuffer pose = instance.Evaluate();

        PoseBuffer difference = _builder.Body.CreatePose();
        PoseMath.MakeAdditive(_builder.Sample(Wave, 0.7f), _builder.Body.RestPose, difference);
        PoseBuffer expected = _builder.Body.CreatePose();
        PoseMath.AddAdditive(_builder.Sample(Nod, 0.7f), difference, 0.5f, [], expected);
        ShouldMatch(pose, expected);
    }

    [Fact]
    public void AnOverrideTakesEveryJointOfItsMaskFromItsLayer()
    {
        _builder.WithClipNode("nod", Nod)
            .WithClipNode("kick", Kick)
            .With(new OverrideNode { Id = "override", Mask = "Upper" })
            .Link("nod", "override", "Base")
            .Link("kick", "override", "Layer")
            .WithOutput("override");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.Update(0.4f);
        PoseBuffer pose = instance.Evaluate();

        PoseBuffer nod = _builder.Sample(Nod, 0.4f);
        PoseBuffer kick = _builder.Sample(Kick, 0.4f);
        ReadOnlySpan<float> mask = _builder.Skeleton.FindMask("Upper")!.Weights;
        for (int joint = 0; joint < pose.JointCount; joint++)
        {
            PoseBuffer source = mask[joint] > 0 ? kick : nod;
            pose.GetJoint(joint).Rotation.Should().BeApproximately(source.GetJoint(joint).Rotation, 1e-6f);
        }
    }

    [Fact]
    public void AMirrorGivesTheMirrorImage()
    {
        _builder.WithClipNode("wave", Wave)
            .With(new MirrorNode { Id = "mirror" })
            .Link("wave", "mirror", "Pose")
            .WithOutput("mirror");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.Update(0.3f);
        PoseBuffer pose = instance.Evaluate();

        PoseBuffer expected = _builder.Body.CreatePose();
        new PoseMirror(_builder.Skeleton).Mirror(_builder.Sample(Wave, 0.3f), expected);
        ShouldMatch(pose, expected);
    }

    [Fact]
    public void ASwitchByLodTakesItsFarInputFromItsLevel()
    {
        _builder.WithClipNode("wave", Wave)
            .WithClipNode("nod", Nod)
            .With(new SwitchByLodNode { Id = "switch", FromLod = 2 })
            .Link("wave", "switch", "Near")
            .Link("nod", "switch", "Far")
            .WithOutput("switch");
        PoseGraph graph = _builder.Build();
        PoseGraphInstance near = new(graph) { Lod = 1 };
        PoseGraphInstance far = new(graph) { Lod = 2 };

        near.Update(0.2f);
        far.Update(0.2f);

        ShouldMatch(near.Evaluate(), _builder.Sample(Wave, 0.2f));
        ShouldMatch(far.Evaluate(), _builder.Sample(Nod, 0.2f));
        graph.GetNeed("wave", 2).ToArray().Should().OnlyContain(need => need == 0);
        graph.GetNeed("nod", 1).ToArray().Should().OnlyContain(need => need == 0);
    }

    [Fact]
    public void ALodMaskSamplesOnlyItsMaskFromItsLevelAndKeepsTheRestAtRest()
    {
        _builder.WithClipNode("kick", Kick)
            .With(new LodMaskNode { Id = "far", Mask = "Arms", FromLod = 1 })
            .Link("kick", "far", "Pose")
            .WithOutput("far");
        PoseGraph graph = _builder.Build();
        PoseGraphInstance instance = new(graph) { Lod = 1 };

        instance.Update(0.3f);
        PoseBuffer pose = instance.Evaluate();

        int arm = _builder.Skeleton.Find("arm_l");
        int leg = _builder.Skeleton.Find("leg_l");
        graph.GetNeed("kick", 0).ToArray().Should().OnlyContain(need => need == 1);
        graph.GetNeed("kick", 1)[leg].Should().Be(0);
        graph.GetNeed("kick", 1)[arm].Should().Be(1);
        pose.GetJoint(arm).Rotation.Should().BeApproximately(_builder.Sample(Kick, 0.3f).GetJoint(arm).Rotation, 1e-6f);
        pose.GetJoint(leg).Rotation.Should().BeApproximately(_builder.Skeleton.RestPose[leg].Rotation, 1e-6f);
    }

    [Fact]
    public void ASwitchByTagTakesItsInputForAHeldTagOrOneBelowIt()
    {
        _builder.WithClipNode("wave", Wave)
            .WithClipNode("nod", Nod)
            .With(new SwitchByTagNode { Id = "crouch", Tag = _builder.Tags.Declare("Stance.Crouch") })
            .Link("wave", "crouch", "With")
            .Link("nod", "crouch", "Without")
            .WithOutput("crouch");
        PoseGraph graph = _builder.Build();
        PoseGraphInstance crouching = _builder.CreateInstance(graph);
        PoseGraphInstance standing = _builder.CreateInstance(graph);

        crouching.AddTag(_builder.Tags.Declare("Stance.Crouch.Low"));
        crouching.Update(0.2f);
        standing.Update(0.2f);

        ShouldMatch(crouching.Evaluate(), _builder.Sample(Wave, 0.2f));
        ShouldMatch(standing.Evaluate(), _builder.Sample(Nod, 0.2f));
    }

    [Fact]
    public void AStoredPoseGivesThePoseKeptUnderItsName()
    {
        _builder.WithClipNode("wave", Wave)
            .With(new StoredPoseNode { Id = "frozen", Name = "Frozen" })
            .With(new SwitchByTagNode { Id = "switch", Tag = _builder.Tags.Declare("State.Frozen") })
            .Link("frozen", "switch", "With")
            .Link("wave", "switch", "Without")
            .WithOutput("switch");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.Update(0.5f);
        instance.Evaluate();
        instance.StorePose("Frozen");
        instance.AddTag(_builder.Tags.Declare("State.Frozen"));
        instance.Update(0.5f);
        PoseBuffer pose = instance.Evaluate();

        ShouldMatch(pose, _builder.Sample(Wave, 0.5f));
    }

    [Fact]
    public void AScopeCrossFadesFromWhatPlayedToWhatPlaysNow()
    {
        _builder.With(new ScopeNode { Id = "body", Scope = "FullBody" }).WithOutput("body");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.Play("FullBody", new ClipPlayable(_builder.Bind(Wave)));
        instance.Update(0.5f);
        instance.Play("FullBody", new ClipPlayable(_builder.Bind(Nod)), 1);
        instance.Update(0.5f);
        PoseBuffer fading = _builder.Copy(instance.Evaluate());
        instance.Update(0.5f);
        PoseBuffer faded = instance.Evaluate();

        ShouldMatch(fading, _builder.Blend(_builder.Sample(Wave, 1), _builder.Sample(Nod, 0.5f), 0.5f));
        ShouldMatch(faded, _builder.Sample(Nod, 1));
    }

    [Fact]
    public void AChangeDuringAFadeFadesFromThePoseShownThen()
    {
        _builder.With(new ScopeNode { Id = "body", Scope = "FullBody" }).WithOutput("body");
        PoseGraphInstance instance = _builder.BuildInstance();
        instance.Play("FullBody", new ClipPlayable(_builder.Bind(Wave)));
        instance.Update(0.5f);
        instance.Play("FullBody", new ClipPlayable(_builder.Bind(Nod)), 1);
        instance.Update(0.5f);
        PoseBuffer shown = _builder.Copy(instance.Evaluate());

        instance.Play("FullBody", new ClipPlayable(_builder.Bind(Kick)), 1);
        instance.Update(0.5f);
        PoseBuffer fading = _builder.Copy(instance.Evaluate());
        instance.Update(0.5f);
        PoseBuffer faded = instance.Evaluate();

        ShouldMatch(fading, _builder.Blend(shown, _builder.Sample(Kick, 0.5f), 0.5f));
        ShouldMatch(faded, _builder.Sample(Kick, 1));
    }

    [Fact]
    public void PlayingIntoAnEmptyScopeFadesInFromRest()
    {
        _builder.With(new ScopeNode { Id = "body", Scope = "FullBody" }).WithOutput("body");
        PoseGraphInstance instance = _builder.BuildInstance();

        instance.Play("FullBody", new ClipPlayable(_builder.Bind(Wave)), 1);
        instance.Update(0.5f);
        PoseBuffer fading = instance.Evaluate();

        ShouldMatch(fading, _builder.Blend(_builder.Body.RestPose, _builder.Sample(Wave, 0.5f), 0.5f));
    }

    [Fact]
    public void AScopeSendsEachEventItsClipPassesOnceALoopWithHowFarIntoTheUpdateItCame()
    {
        ClipEvent[] events = [new ClipEvent("Left", 0.25f), new ClipEvent("Right", 1.25f)];
        ClipOptions options = new() { RootMotion = RootMotionMode.None, Events = events };
        _builder.WithClip("Steps.fvclip", clip => clip.WithSwing("leg_l", Vector3.UnitX, 0.5f, 1).WithOptions(options))
            .With(new ScopeNode { Id = "body", Scope = "FullBody" })
            .WithOutput("body");
        PoseGraphInstance instance = _builder.BuildInstance();
        instance.Play("FullBody", new ClipPlayable(_builder.Bind("Steps.fvclip")));

        instance.Update(0.5f);
        PassedClipEvent[] first = [.. instance.Events];
        instance.Update(1);
        PassedClipEvent[] second = [.. instance.Events];
        instance.Update(1);
        PassedClipEvent[] third = [.. instance.Events];

        first.Select(passed => passed.Name).Should().Equal("Left");
        first[0].Delay.Should().BeApproximately(0.25f, 1e-5f);
        second.Select(passed => passed.Name).Should().Equal("Right");
        second[0].Delay.Should().BeApproximately(0.75f, 1e-5f);
        third.Select(passed => passed.Name).Should().Equal("Left");
        third[0].Delay.Should().BeApproximately(0.75f, 1e-5f);
    }

    [Fact]
    public void AScopeGivesTheMoveOfAClipWhoseRootMotionMovesTheCharacter()
    {
        ClipOptions options = new() { RootMotion = RootMotionMode.Animation };
        _builder.WithClip("Walk.fvclip", clip => clip.WithRootWalk(1.5f, 0.4f).WithOptions(options))
            .With(new ScopeNode { Id = "body", Scope = "FullBody" })
            .WithOutput("body");
        PoseGraphInstance instance = _builder.BuildInstance();
        instance.Play("FullBody", new ClipPlayable(_builder.Bind("Walk.fvclip")));

        instance.Update(0.5f);
        JointTransform first = instance.RootMotion;
        instance.Update(0.5f);
        JointTransform second = instance.RootMotion;

        first.Translation.Should().BeApproximately(new Vector3(0, 0, 0.75f), 1e-3f);
        first.Rotation.Should().BeApproximately(Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.2f), 1e-6f);
        Vector3 ahead = Vector3.Transform(new Vector3(0, 0, 0.75f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, -0.2f));
        second.Translation.Should().BeApproximately(ahead, 1e-3f);
    }

    [Fact]
    public void TwoScopesMovingTheCharacterAtOnceMoveItAsOne()
    {
        ClipOptions options = new() { RootMotion = RootMotionMode.Animation };
        _builder.WithClip("Walk.fvclip", clip => clip.WithRootWalk(1.5f, 0.4f).WithOptions(options))
            .With(new ScopeNode { Id = "body", Scope = "FullBody" })
            .With(new ScopeNode { Id = "arms", Scope = "UpperBody" })
            .With(new BlendByMaskNode { Id = "upper", Mask = "Upper" })
            .Link("body", "upper", "Base")
            .Link("arms", "upper", "Layer")
            .WithOutput("upper");
        PoseGraphInstance instance = _builder.BuildInstance();
        instance.Play("FullBody", new ClipPlayable(_builder.Bind("Walk.fvclip")));
        instance.Play("UpperBody", new ClipPlayable(_builder.Bind("Walk.fvclip")));

        instance.Update(0.5f);

        instance.RootMotion.Translation.Should().BeApproximately(new Vector3(0, 0, 0.75f), 1e-3f);
        instance.RootMotion.Rotation.Should().BeApproximately(Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.2f), 1e-6f);
    }

    [Fact]
    public void ASnapshotRestoresTheGraphSoItPlaysOnExactlyAsBefore()
    {
        _builder.With(new ScopeNode { Id = "body", Scope = "FullBody" })
            .WithClipNode("kick", Kick)
            .WithParameter("lean", "Lean")
            .With(new SpringNode { Id = "eased", Time = 0.3f })
            .With(new BlendNode { Id = "mix" })
            .WithClipNode("nod", Nod)
            .WithParameter("hit", "Hit")
            .With(new SmoothBlendNode { Id = "reaction", BlendTime = 0.5f })
            .Link("lean", "eased", "In")
            .Link("body", "mix", "A")
            .Link("kick", "mix", "B")
            .Link("eased", "mix", "Weight")
            .Link("mix", "reaction", "A")
            .Link("nod", "reaction", "B")
            .Link("hit", "reaction", "On")
            .WithOutput("reaction");
        PoseGraphInstance instance = _builder.BuildInstance();
        instance.Play("FullBody", new ClipPlayable(_builder.Bind(Wave)));
        instance.SetParameter("Lean", 0.7f);
        instance.Update(0.2f);
        instance.SetParameter("Hit", 1);
        instance.Update(0.2f);

        PoseGraphSnapshot snapshot = instance.Snapshot();
        instance.Update(0.2f);
        instance.Update(0.2f);
        float[] played = instance.Evaluate().Data.ToArray();
        instance.SetParameter("Lean", 0);
        instance.Play("FullBody", new ClipPlayable(_builder.Bind(Sway)));
        instance.Restore(snapshot);
        instance.Update(0.2f);
        instance.Update(0.2f);
        float[] replayed = instance.Evaluate().Data.ToArray();

        replayed.Should().Equal(played);
    }

    [Theory]
    [InlineData("NoOutput", "no output node")]
    [InlineData("TwoOutputs", "2 output nodes")]
    [InlineData("MissingPin", "no pin C")]
    [InlineData("ValueIntoPose", "pose pin A")]
    [InlineData("PoseIntoValue", "value pin Weight")]
    [InlineData("TwoLinks", "two links into the pin A")]
    [InlineData("Loop", "loops")]
    [InlineData("UnknownNode", "ghost")]
    [InlineData("UnknownMask", "mask Tail")]
    [InlineData("UnknownClip", "Missing.fvclip")]
    [InlineData("UnknownScope", "scope Tail")]
    [InlineData("SameId", "node wave twice")]
    public void AFaultyGraphIsRefusedWithWhatIsWrong(string fault, string message)
    {
        _builder.WithFault(fault);

        Action compile = () => _builder.Build();

        compile.Should().Throw<InvalidDataException>().WithMessage($"*{message}*");
    }

    [Fact]
    public void AGraphFileIsReadWithItsNodeTypes()
    {
        const string Json = """
            {
              "$schema": "https://flickervoid.dev/schemas/anim.json",
              "skeleton": "Body.fvskeleton",
              "scopes": ["FullBody"],
              "nodes": [
                { "type": "scope", "id": "body", "scope": "FullBody" },
                { "type": "clip", "id": "wave", "clip": "Wave.fvclip", "x": 40, "y": 80 },
                { "type": "blend", "id": "mix", "weight": 0.25 },
                { "type": "clip", "id": "nod", "clip": "Nod.fvclip" },
                { "type": "additive", "id": "detail", "reference": "none", "weight": 0 },
                { "type": "output", "id": "output" }
              ],
              "links": [
                { "from": "body", "to": "mix", "input": "A" },
                { "from": "wave", "to": "mix", "input": "B" },
                { "from": "mix", "to": "detail", "input": "Base" },
                { "from": "nod", "to": "detail", "input": "Add" },
                { "from": "detail", "to": "output", "input": "Pose" }
              ]
            }
            """;
        
PoseGraphFile file = AnimationTestFiles.ReadGraph(Json);
        PoseGraphInstance instance = new(PoseGraph.Compile(file, _builder.Body, new TestAssets(_builder)));
        instance.Update(0.2f);
        PoseBuffer pose = instance.Evaluate();

        file.Nodes.Should().HaveCount(6);
        file.Nodes.OfType<AdditiveNode>().Single().Reference.Should().Be(AdditiveReference.None);
        ShouldMatch(pose, _builder.Blend(_builder.Body.RestPose, _builder.Sample(Wave, 0.2f), 0.25f));
    }

    /// <summary>The builder's clips, for a graph read from a file.</summary>
    private sealed class TestAssets : IAnimationAssets
    {
        private readonly PoseGraphTestsBuilder _builder;

        public TestAssets(PoseGraphTestsBuilder builder)
        {
            _builder = builder;
        }

        public Clip? FindClip(string path) => ((IAnimationAssets)_builder).FindClip(path);

        public BlendSpace? FindBlendSpace(string path) => null;
    }
}
