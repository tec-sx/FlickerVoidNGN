using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Clips;

public class ClipCompressorTests
{
    private readonly ClipCompressorTestsBuilder _builder = new ClipCompressorTestsBuilder();

    [Theory]
    [InlineData(0.001f)]
    [InlineData(0.0002f)]
    public void KeepsEveryJointWithinTheToleranceAtEveryFrame(float tolerance)
    {
        _builder.WithSwing("spine", Vector3.UnitX, 0.6f, 0.8f)
            .WithSwing("arm_l", Vector3.UnitZ, 1.2f, 1.1f)
            .WithSwing("hand_l", Vector3.UnitY, 0.9f, 2.3f)
            .WithSwing("arm_r", Vector3.UnitX, 0.4f, 0.5f)
            .WithBob("pelvis", 0.05f)
            .WithFrames(91)
            .WithOptions(new ClipOptions { Loop = false, RootMotion = RootMotionMode.None, Compression = ClipCompressorTestsBuilder.Tolerance(tolerance) });
        RawClip raw = _builder.BuildRaw();
        Clip clip = _builder.Build();
        ClipBinding binding = new ClipBinding(clip, _builder.CreateBody());

        float worst = 0;
        for (int frame = 0; frame < raw.FrameCount; frame++)
        {
            JointTransform[] sampled = ClipCompressorTestsBuilder.SampleModel(binding, frame / _builder.FrameRate);
            JointTransform[] exact = _builder.RawModel(raw, frame);
            for (int joint = 0; joint < exact.Length; joint++)
            {
                float jointError = ClipCompressorTestsBuilder.PointsError(sampled[joint], exact[joint]);
                worst = MathF.Max(worst, jointError);
            }
        }

        worst.Should().BeLessThanOrEqualTo(tolerance * 1.01f, "every joint's points within its reach, a leaf's turn too, stay within the tolerance");
    }

    [Fact]
    public void FoldsAwayJointsThatNeverMoveAndKeepsStillOnesAsOneValue()
    {
        Clip clip = _builder.WithSwing("arm_l", Vector3.UnitZ, 1, 1).WithHeld("leg_r", Vector3.UnitX, 0.5f).Build();

        int arm = Array.IndexOf(clip.Joints, "arm_l");
        int leg = Array.IndexOf(clip.Joints, "leg_r");
        int spine = Array.IndexOf(clip.Joints, "spine");
        clip.GetKind(arm, TrackPart.Rotation).Should().Be(TrackKind.Animated);
        clip.GetKind(arm, TrackPart.Translation).Should().Be(TrackKind.Rest);
        clip.GetKind(leg, TrackPart.Rotation).Should().Be(TrackKind.Constant);
        clip.GetKind(spine, TrackPart.Rotation).Should().Be(TrackKind.Rest);
        clip.Tracks.Should().ContainSingle();
    }

    [Fact]
    public void KeepsRestingAndStillJointsAsTracksWhenThePresetKeepsTheirKeys()
    {
        CompressionSettings keeps = CompressionSettings.Body;
        keeps.FoldRest = false;
        keeps.KeepStill = false;
        ClipOptions options = new ClipOptions() { RootMotion = RootMotionMode.None, Compression = keeps };

        Clip clip = _builder.WithSwing("arm_l", Vector3.UnitZ, 1, 1).WithHeld("leg_r", Vector3.UnitX, 0.5f).WithOptions(options).Build();

        int leg = Array.IndexOf(clip.Joints, "leg_r");
        int spine = Array.IndexOf(clip.Joints, "spine");
        clip.GetKind(leg, TrackPart.Rotation).Should().Be(TrackKind.Animated);
        clip.GetKind(spine, TrackPart.Rotation).Should().Be(TrackKind.Animated);
    }

    [Fact]
    public void ResamplesTheClipAtThePresetsRateKeepingItsLength()
    {
        ClipOptions options = new ClipOptions { RootMotion = RootMotionMode.None, Compression = CompressionSettings.Body };
        options.Compression.Rate = 15;

        Clip clip = _builder.WithSwing("arm_l", Vector3.UnitZ, 1, 1).WithOptions(options).Build();

        clip.FrameRate.Should().Be(15);
        clip.FrameCount.Should().Be(31);
        clip.Duration.Should().BeApproximately(2, 1e-5f);
    }

    [Theory]
    [InlineData(0.001f)]
    [InlineData(0.0002f)]
    [InlineData(0.00005f)]
    public void GivesAParentMoreBitsBeforeAChildTakesMoreThanOneReadOfThem(float tolerance)
    {
        _builder.WithSwing("pelvis", Vector3.UnitZ, 0.5f, 0.7f)
            .WithSwing("spine", Vector3.UnitX, 0.6f, 0.8f)
            .WithSwing("arm_l", Vector3.UnitZ, 1.2f, 1.1f)
            .WithSwing("hand_l", Vector3.UnitY, 0.9f, 2.3f)
            .WithSwing("arm_r", Vector3.UnitX, 0.4f, 0.5f)
            .WithSwing("hand_r", Vector3.UnitZ, 1.4f, 1.9f)
            .WithFrames(91)
            .WithOptions(new ClipOptions { Loop = false, RootMotion = RootMotionMode.None, Compression = ClipCompressorTestsBuilder.Tolerance(tolerance) });

        Clip clip = _builder.Build();

        List<int> bits = new List<int>();
        foreach (ClipSegment segment in clip.Segments)
        {
            bits.AddRange(segment.Bits.Select(value => (int)value));
        }

        bits.Should().OnlyContain(value => value <= ClipQuantization.OneReadBits, "a track's three parts are read in one 64-bit word up to that many bits each");
    }

    [Fact]
    public void ARotationLimitTightensTheToleranceOfJointsThatReachFar()
    {
        RawClip raw = _builder.WithSwing("spine", Vector3.UnitX, 0.6f, 0.8f).WithSwing("arm_l", Vector3.UnitZ, 1.2f, 1.1f).BuildRaw();
        ClipOptions loose = new ClipOptions() { RootMotion = RootMotionMode.None, Compression = CompressionSettings.Crowd };
        ClipOptions tight = loose.Copy();
        tight.Compression = CompressionSettings.Crowd;
        tight.Compression.Rotation = float.DegreesToRadians(0.01f);

        Clip looseClip = ClipCompressor.Compress(raw, loose);
        Clip tightClip = ClipCompressor.Compress(raw, tight);

        tightClip.Size.Should().BeGreaterThan(looseClip.Size);
    }

    [Fact]
    public void KeepsAJointHeldAtAnyTurnAsOneValue()
    {
        Vector3 axis = Vector3.Normalize(new Vector3(0.3f, 0.8f, 0.5f));
        List<TrackKind> kinds = new List<TrackKind>();
        for (int step = 1; step <= 16; step++)
        {
            Clip clip = new ClipCompressorTestsBuilder().WithHeld("leg_r", axis, step * 0.37f).Build();
            int leg = Array.IndexOf(clip.Joints, "leg_r");
            kinds.Add(clip.GetKind(leg, TrackPart.Rotation));
        }

        kinds.Should().AllBeEquivalentTo(TrackKind.Constant);
    }

    [Fact]
    public void TakesFarFewerBytesThanItsFrames()
    {
        RawClip raw = _builder.WithSwing("spine", Vector3.UnitX, 0.6f, 0.8f).WithSwing("arm_l", Vector3.UnitZ, 1.2f, 1.1f).WithSwing("arm_r", Vector3.UnitZ, 1.2f, 1.1f).WithBob("pelvis", 0.05f).BuildRaw();
        Clip clip = _builder.Build();

        int rawBytes = raw.Frames.Length * 40;

        clip.Size.Should().BeLessThan(rawBytes / 10);
    }

    [Fact]
    public void BlendsTheTwoFramesAroundATime()
    {
        RawClip raw = _builder.WithSwing("arm_l", Vector3.UnitZ, 1, 1).BuildRaw();
        Clip clip = _builder.Build();
        ClipBinding binding = new ClipBinding(clip, _builder.CreateBody());
        int arm = Array.IndexOf(clip.Joints, "arm_l");

        PoseBuffer pose = binding.Body.CreatePose();
        ClipSampler.Sample(binding, 10.5f / _builder.FrameRate, pose);

        Quaternion before = raw.GetFrame(10)[arm].Rotation;
        Quaternion after = raw.GetFrame(11)[arm].Rotation;
        Quaternion expected = Quaternion.Lerp(before, after, 0.5f);
        pose.GetJoint(arm).Rotation.Should().BeApproximately(expected, 1e-4f);
    }

    [Fact]
    public void WrapsALoopingClipAndHoldsTheEndsOfOneThatDoesNotLoop()
    {
        Clip looping = _builder.WithSwing("arm_l", Vector3.UnitZ, 1, 0.7f).WithOptions(new ClipOptions { Loop = true, RootMotion = RootMotionMode.None }).Build();
        Clip held = _builder.WithOptions(new ClipOptions { Loop = false, RootMotion = RootMotionMode.None }).Build();

        looping.GetFramePosition(looping.Duration + 0.1f).Should().BeApproximately(0.1f * 30, 1e-3f);
        held.GetFramePosition(held.Duration + 0.1f).Should().Be(held.FrameCount - 1);
        held.GetFramePosition(-1).Should().Be(0);
    }

    [Fact]
    public void TakesTheRootsMotionOutOfThePoseAndMeasuresIt()
    {
        Clip clip = _builder.WithRootWalk(1.5f, 0.3f).WithSwing("arm_l", Vector3.UnitZ, 1, 1).WithOptions(new ClipOptions { RootMotion = RootMotionMode.Mover }).Build();

        clip.RootMotion.Should().Be(RootMotionMode.Mover);
        clip.GetKind(0, TrackPart.Translation).Should().Be(TrackKind.Rest);
        clip.GetKind(0, TrackPart.Rotation).Should().Be(TrackKind.Rest);
        clip.RootFrames.Should().HaveCount(clip.FrameCount);
        clip.Speed.Should().BeApproximately(1.5f, 0.05f);
        clip.TurnRate.Should().BeApproximately(0.3f, 1e-3f);
    }

    [Fact]
    public void MovesARootWhoseRestIsTurnedAndScaledAsItsMotionGoesAboveThatRest()
    {
        RawClip walk = _builder.WithRootWalk(1.5f, 0.3f).BuildRaw();
        Quaternion zUp = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2);
        RawClip turned = ClipCompressorTestsBuilder.WithRootRest(walk, new JointTransform(zUp, Vector3.Zero, new Vector3(0.01f)));

        Clip clip = ClipCompressor.Compress(turned, new ClipOptions { RootMotion = RootMotionMode.Mover });

        JointTransform moved = clip.GetRootMotion(0, 0.5f, 0);
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.15f);
        moved.Translation.Should().BeApproximately(new Vector3(0, 0, 0.75f), 2e-3f, "the walk goes forward, not up the turned root's axis");
        moved.Rotation.Should().BeApproximately(turn, 1e-3f);
        clip.Speed.Should().BeApproximately(1.5f, 0.05f);
        clip.TurnRate.Should().BeApproximately(0.3f, 1e-3f);
    }

    [Fact]
    public void MeasuresATurnPastHalfACircleWhole()
    {
        Clip clip = _builder.WithRootWalk(1, 4).WithOptions(new ClipOptions { RootMotion = RootMotionMode.Mover }).Build();

        clip.TurnRate.Should().BeApproximately(4, 1e-3f, "two seconds at 4 radians a second turn the root more than once around");
    }

    [Fact]
    public void TakesOnlyTheStraightTravelOutOfARigRootedAtItsHips()
    {
        RawClip raw = ClipCompressorTestsBuilder.HipsRootedWalk(speed: 1.5f, sway: 0.05f);

        Clip clip = ClipCompressor.Compress(raw, new ClipOptions { RootMotion = RootMotionMode.Mover });

        clip.RootFrames.Should().HaveCount(clip.FrameCount, "a rig with no root on the ground, such as Mixamo's, moves by its hips");
        clip.RootFrames![15].Translation.Should().BeApproximately(new Vector3(0, 0, 0.75f), 1e-4f);
        clip.Speed.Should().BeApproximately(1.5f, 1e-3f);
        Skeleton skeleton = Skeleton.FromRig(raw.Joints, raw.Parents, raw.Rest);
        ClipBinding binding = new ClipBinding(clip, new Body(skeleton, raw.Rest));
        PoseBuffer pose = binding.Body.CreatePose();
        ClipSampler.Sample(binding, 0.25f, pose);
        pose.GetJoint(0).Translation.Should().BeApproximately(new Vector3(0.05f, 1, 0), 2e-3f, "the hips keep their height and their sway, so the body is not left behind");
    }

    [Fact]
    public void LeavesAClipMadeInPlaceOnItsHipsWithoutRootMotion()
    {
        RawClip raw = ClipCompressorTestsBuilder.HipsRootedWalk(speed: 0, sway: 0.05f);

        Clip clip = ClipCompressor.Compress(raw, new ClipOptions { RootMotion = RootMotionMode.Mover });

        clip.RootFrames.Should().BeNull();
        clip.RootMotion.Should().Be(RootMotionMode.None);
    }

    [Fact]
    public void LeavesTheRootInThePoseWhenItsMotionStays()
    {
        Clip clip = _builder.WithRootWalk(1.5f, 0).WithOptions(new ClipOptions { RootMotion = RootMotionMode.None }).Build();

        clip.RootFrames.Should().BeNull();
        clip.GetKind(0, TrackPart.Translation).Should().Be(TrackKind.Animated);
        clip.Speed.Should().Be(0);
    }

    [Fact]
    public void TakesTheSpeedItsFileGivesForAClipMadeInPlace()
    {
        Clip clip = _builder.WithSwing("leg_l", Vector3.UnitX, 0.5f, 1).WithOptions(new ClipOptions { Speed = 1.2f }).Build();

        clip.Speed.Should().Be(1.2f);
    }

    [Fact]
    public void ReadsALengthFromTheHeaderAlone()
    {
        Clip clip = _builder.WithSwing("arm_l", Vector3.UnitZ, 1, 1).Build();
        using MemoryStream stream = new MemoryStream();
        ClipBinary.Write(clip, stream);
        stream.Position = 0;

        float duration = ClipBinary.ReadDuration(stream);

        duration.Should().Be(clip.Duration);
    }

    [Fact]
    public void ReadsBackWhatItWrote()
    {
        Clip clip = _builder.WithSwing("arm_l", Vector3.UnitZ, 1, 1).WithBob("pelvis", 0.05f).WithRootWalk(1, 0).WithCurve("Blink", static time => time).WithCurve("Look", static time => time * time).WithOptions(new ClipOptions { Tags = new string[] { "Walk" }, Events = new ClipEvent[] { new ClipEvent("Step", 0.5f) }, Warps = new ClipWarp[] { new ClipWarp("hand_r", "Handle", 0.25f, 0.75f, WarpChannels.Rotation) }, Compression = ReducingCurves() }).Build();
        using MemoryStream stream = new MemoryStream();

        ClipBinary.Write(clip, stream);
        stream.Position = 0;
        Clip read = ClipBinary.Read(stream);

        Body body = _builder.CreateBody("Blink", "Look");
        PoseBuffer written = body.CreatePose();
        PoseBuffer readPose = body.CreatePose();
        ClipSampler.Sample(new ClipBinding(clip, body), 0.77f, written);
        ClipSampler.Sample(new ClipBinding(read, body), 0.77f, readPose);
        readPose.Data.ToArray().Should().Equal(written.Data.ToArray());
        readPose.Channels.ToArray().Should().Equal(written.Channels.ToArray());
        read.Curves[1].Frames.Should().Equal(clip.Curves[1].Frames);
        read.Tags.Should().Equal("Walk");
        read.Events.Should().Equal(new ClipEvent("Step", 0.5f));
        read.Warps.Should().Equal(new ClipWarp("hand_r", "Handle", 0.25f, 0.75f, WarpChannels.Rotation));
        read.RootFrames.Should().Equal(clip.RootFrames);
        read.Speed.Should().Be(clip.Speed);
    }

    [Fact]
    public void KeepsItsWarpWindowsWithinItsLength()
    {
        ClipOptions options = new ClipOptions() { Warps = new ClipWarp[] { new ClipWarp("", "Seat", 1.5f, 9, WarpChannels.Both), new ClipWarp("hand_l", "Cup", -1, 0.5f, WarpChannels.Position) } };

        Clip clip = _builder.WithOptions(options).Build();

        clip.Warps.Should().Equal(new ClipWarp("hand_l", "Cup", 0, 0.5f, WarpChannels.Position), new ClipWarp("", "Seat", 1.5f, 2, WarpChannels.Both));
    }

    [Fact]
    public void WritesACurveIntoTheBodysChannelOfItsName()
    {
        Clip clip = _builder.WithCurve("Blink", static time => time * 2).Build();
        Body body = _builder.CreateBody("Smile", "Blink");
        PoseBuffer pose = body.CreatePose();

        ClipSampler.Sample(new ClipBinding(clip, body), 0.5f, pose);

        pose.Channels[1].Should().BeApproximately(1, 1e-5f);
        pose.Channels[0].Should().Be(0);
    }

    [Fact]
    public void KeepsACurvesEveryFrameUnlessItsSettingsReduceIt()
    {
        Clip clip = _builder.WithCurve("Blink", static time => time).Build();

        clip.Curves[0].Frames.Should().BeEmpty();
        clip.Curves[0].Values.Should().HaveCount(61);
    }

    [Fact]
    public void ReducesACurveToTheKeysThatHoldItWithinTheCurvesTolerance()
    {
        CompressionSettings reduce = CompressionSettings.Body;
        reduce.ReduceCurves = true;
        Clip clip = _builder.WithCurve("Blink", static time => time).WithCurve("Look", static time => time < 1 ? time : 2 - time).WithOptions(new ClipOptions { Compression = reduce }).Build();
        Body body = _builder.CreateBody("Blink", "Look");
        PoseBuffer pose = body.CreatePose();

        ClipSampler.Sample(new ClipBinding(clip, body), 0.5f, pose);

        Clip kept = _builder.WithOptions(new ClipOptions()).Build();
        clip.Curves[0].Frames.Should().Equal(0, 60);
        clip.Curves[1].Frames.Should().Equal(0, 30, 60);
        pose.Channels[0].Should().BeApproximately(0.5f, 1e-5f);
        pose.Channels[1].Should().BeApproximately(0.5f, 1e-5f);
        clip.Size.Should().BeLessThan(kept.Size);
    }

    [Fact]
    public void KeepsAReducedCurveWithinItsToleranceAtEveryFrame()
    {
        CompressionSettings reduce = CompressionSettings.Body;
        reduce.ReduceCurves = true;
        reduce.CurveTolerance = 0.02f;
        Clip clip = _builder.WithCurve("Blink", static time => MathF.Sin(time * 3)).WithOptions(new ClipOptions { Compression = reduce }).Build();
        Clip kept = _builder.WithOptions(new ClipOptions()).Build();
        Body body = _builder.CreateBody("Blink");
        PoseBuffer reduced = body.CreatePose();
        PoseBuffer exact = body.CreatePose();

        for (int frame = 0; frame < 61; frame++)
        {
            float time = frame / 30f;
            ClipSampler.Sample(new ClipBinding(clip, body), time, reduced);
            ClipSampler.Sample(new ClipBinding(kept, body), time, exact);
            reduced.Channels[0].Should().BeApproximately(exact.Channels[0], reduce.CurveTolerance + 1e-5f);
        }

        clip.Curves[0].Frames.Should().NotBeEmpty();
    }

    [Theory]
    [InlineData(KeyShape.Linear, 0.2f)]
    [InlineData(KeyShape.Smooth, 0.104f)]
    [InlineData(KeyShape.Step, 0)]
    public void RunsAFilesCurveFromAKeyToTheNextByTheKeysShape(KeyShape shape, float expected)
    {
        CurveKey[] keys = new CurveKey[] { new CurveKey(0, 0, shape), new CurveKey(1, 1, KeyShape.Linear) };
        Dictionary<string, IReadOnlyList<CurveKey>> curves = new Dictionary<string, IReadOnlyList<CurveKey>>() { ["Look.Weight"] = keys };
        Clip clip = _builder.WithBob("pelvis", 0.05f).WithOptions(new ClipOptions { Curves = curves }).Build();
        Body body = _builder.CreateBody("Look.Weight");
        PoseBuffer pose = body.CreatePose();

        ClipSampler.Sample(new ClipBinding(clip, body), 0.2f, pose);

        pose.Channels[0].Should().BeApproximately(expected, 1e-3f);
    }

    [Fact]
    public void LeavesAtRestTheJointsAMaskWeighsAtNothing()
    {
        Clip clip = _builder.WithSwing("arm_l", Vector3.UnitZ, 1, 1).WithSwing("leg_l", Vector3.UnitX, 1, 1).Build();
        Body body = _builder.CreateBody();
        int arm = body.Skeleton.Find("arm_l");
        int leg = body.Skeleton.Find("leg_l");
        float[] mask = new float[PoseBuffer.Pad(body.Skeleton.JointCount)];
        mask[arm] = 1;
        PoseBuffer pose = body.CreatePose();

        ClipSampler.Sample(new ClipBinding(clip, body), 0.2f, pose, mask);

        pose.GetJoint(leg).Should().Be(body.Rest[leg]);
        pose.GetJoint(arm).Should().NotBe(body.Rest[arm]);
    }

    [Fact]
    public void KeepsTheBodysOwnBoneLengthsWhereItsSkeletonDoesNotTranslate()
    {
        Clip clip = _builder.WithBob("pelvis", 0.05f).WithBob("arm_l", 0.05f).Build();
        Skeleton skeleton = new Skeletons.SkeletonTestsBuilder().WithBody().WithTranslated("pelvis").Build();
        JointTransform[] rest = skeleton.RestPose.ToArray();
        int pelvis = skeleton.Find("pelvis");
        int arm = skeleton.Find("arm_l");
        rest[pelvis] = new JointTransform(rest[pelvis].Rotation, new Vector3(0, 2, 0), rest[pelvis].Scale);
        rest[arm] = new JointTransform(rest[arm].Rotation, new Vector3(0.4f, 0.2f, 0), rest[arm].Scale);
        Body tall = new Body(skeleton, rest);
        PoseBuffer pose = tall.CreatePose();

        ClipSampler.Sample(new ClipBinding(clip, tall), 0.125f, pose);

        pose.GetJoint(arm).Translation.Should().BeApproximately(new Vector3(0.4f, 0.2f, 0), 1e-6f);
        pose.GetJoint(pelvis).Translation.Y.Should().BeApproximately(2 * 1.05f, 2 * 0.001f);
    }

    private static CompressionSettings ReducingCurves()
    {
        CompressionSettings settings = CompressionSettings.Body;
        settings.ReduceCurves = true;
        return settings;
    }
}
