using System.Numerics;

using FlickerVoid.EditorLegacy.Assets.Characters.Prototypes;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Characters.Prototypes;

public sealed class PrototypeGaitTests
{
    public static TheoryData<string, string, string> Gaits => new()
    {
        { "Humanoid", "Walk", "ball_l" },
        { "Humanoid", "Run", "ball_r" },
        { "Quadruped", "Walk", "toe_l" },
        { "Quadruped", "Walk", "finger_r" },
        { "Quadruped", "Run", "finger_l" },
        { "Volant", "Walk", "toe_l" },
        { "Volant4", "Run", "finger_l" },
    };

    [Theory]
    [MemberData(nameof(Gaits))]
    public void APlantedFootSlidesBackAtTheTakesSpeed(string kind, string take, string foot)
    {
        PrototypeBody body = Build(kind);
        PrototypeTake played = PrototypeGait.Make(body).Single(each => each.Name == take);
        int joint = body.Find(foot);
        float ground = body.GetModelRest(joint).Y;
        int planted = 0;

        for (int frame = 1; frame < played.Frames.Count; frame++)
        {
            Vector3 before = PrototypeTestsBuilder.GetModelPosition(body, played.Frames[frame - 1], joint);
            Vector3 after = PrototypeTestsBuilder.GetModelPosition(body, played.Frames[frame], joint);
            if (before.Y > ground + 0.002f || after.Y > ground + 0.002f)
            {
                continue;
            }

            planted++;
            Vector3 moved = (after - before) * played.FrameRate;
            moved.Z.Should().BeApproximately(-played.Speed, played.Speed * 0.03f, $"frame {frame} slides back at the take's speed");
            moved.X.Should().BeApproximately(0, 0.02f);
        }

        planted.Should().BeGreaterThan(played.Frames.Count / 4);
    }

    [Fact]
    public void AFourLeggedWalkLandsHindLeftFrontLeftHindRightFrontRight()
    {
        PrototypeBody body = Build("Quadruped");
        PrototypeTake walk = PrototypeGait.Make(body).Single(static take => take.Name == "Walk");
        string[] feet = ["toe_l", "finger_l", "toe_r", "finger_r"];

        int[] landings = [.. feet.Select(foot => FindLanding(body, walk, foot))];

        int first = landings[0];
        int[] after = [.. landings.Select(landing => (landing - first + walk.Frames.Count) % walk.Frames.Count)];
        after.Should().BeInAscendingOrder("a walk goes round its legs on one side, then the other");
    }

    // The first frame the foot is down on after a frame it was lifted on.
    private static int FindLanding(PrototypeBody body, PrototypeTake take, string foot)
    {
        int joint = body.Find(foot);
        float ground = body.GetModelRest(joint).Y + 0.002f;
        for (int frame = 1; frame < take.Frames.Count; frame++)
        {
            float before = PrototypeTestsBuilder.GetModelPosition(body, take.Frames[frame - 1], joint).Y;
            float now = PrototypeTestsBuilder.GetModelPosition(body, take.Frames[frame], joint).Y;
            if (before > ground && now <= ground)
            {
                return frame;
            }
        }

        return 0;
    }

    [Fact]
    public void LongerLegsWalkFaster()
    {
        PrototypeBody short_ = new PrototypeTestsBuilder().Humanoid(height: 1.5f).Build();
        PrototypeBody tall = new PrototypeTestsBuilder().Humanoid(height: 2f).Build();

        float shortSpeed = PrototypeGait.Make(short_).Single(static take => take.Name == "Walk").Speed;
        float tallSpeed = PrototypeGait.Make(tall).Single(static take => take.Name == "Walk").Speed;

        shortSpeed.Should().BeInRange(1.1f, 1.6f);
        tallSpeed.Should().BeGreaterThan(shortSpeed);
    }

    [Fact]
    public void LoopsEndWhereTheyStart()
    {
        PrototypeBody body = new PrototypeTestsBuilder().Quadruped().Build();

        foreach (PrototypeTake take in PrototypeGait.Make(body))
        {
            JointTransform[] first = take.Frames[0];
            JointTransform[] last = take.Frames[^1];
            for (int joint = 0; joint < body.JointCount; joint++)
            {
                float dot = MathF.Abs(Quaternion.Dot(first[joint].Rotation, last[joint].Rotation));
                dot.Should().BeGreaterThan(0.9999f, $"{body.Names[joint]} in {take.Name}");
            }
        }
    }

    [Fact]
    public void EveryKindHasItsTakes()
    {
        PrototypeBody humanoid = new PrototypeTestsBuilder().Humanoid().Build();
        PrototypeBody volant = new PrototypeTestsBuilder().Volant().Build();

        PrototypeGait.Make(humanoid).Select(static take => take.Name).Should().Equal("Idle", "Walk", "Run");
        IReadOnlyList<PrototypeTake> flying = PrototypeGait.Make(volant);
        flying.Select(static take => take.Name).Should().Equal("Idle", "Walk", "Run", "TakeOff", "Land", "Fly", "Float");
        flying.Single(static take => take.Name == "TakeOff").Loop.Should().BeFalse();
    }

    [Fact]
    public void AFlyingVolantBeatsItsWings()
    {
        PrototypeBody body = new PrototypeTestsBuilder().Volant().Build();
        PrototypeTake fly = PrototypeGait.Make(body).Single(static take => take.Name == "Fly");
        int tip = body.Find("wing_tip_l");
        int chest = body.Find("spine_03");

        float[] heights = [.. fly.Frames.Select(frame => PrototypeTestsBuilder.GetModelPosition(body, frame, tip).Y - PrototypeTestsBuilder.GetModelPosition(body, frame, chest).Y)];

        heights.Max().Should().BeGreaterThan(0.3f);
        heights.Min().Should().BeLessThan(-0.3f);
    }

    private static PrototypeBody Build(string kind)
    {
        PrototypeTestsBuilder builder = new();
        switch (kind)
        {
            case "Humanoid":
                builder.Humanoid();
                break;
            case "Quadruped":
                builder.Quadruped();
                break;
            case "Volant4":
                builder.Volant(legs: 4);
                break;
            default:
                builder.Volant();
                break;
        }

        return builder.Build();
    }
}
