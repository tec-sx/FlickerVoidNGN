using FlickerVoid.EditorLegacy.Assets.Characters.Prototypes;
using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Characters.Prototypes;

public sealed class PrototypeBodyTests
{
    [Theory]
    [InlineData(1.6f)]
    [InlineData(2.1f)]
    public void AHumanoidIsAsTallAsAsked(float height)
    {
        PrototypeBody body = new PrototypeTestsBuilder().Humanoid(height: height).Build();

        float scale = height / 1.8f;
        float top = body.GetModelRest(body.Find("head")).Y + (PrototypeBody.HumanoidHeadTop * scale);

        top.Should().BeApproximately(height, 0.001f);
        body.GetModelRest(body.Find("head")).Y.Should().BeApproximately(1.6f * scale, 0.001f);
    }

    [Fact]
    public void AFemaleHumanoidHasNarrowerShouldersAndBroaderHips()
    {
        PrototypeBody male = new PrototypeTestsBuilder().Humanoid().Build();
        PrototypeBody female = new PrototypeTestsBuilder().Humanoid(PrototypeGender.Female).Build();

        female.GetModelRest(female.Find("upperarm_l")).X.Should().BeLessThan(male.GetModelRest(male.Find("upperarm_l")).X);
        female.GetModelRest(female.Find("thigh_l")).X.Should().BeGreaterThan(male.GetModelRest(male.Find("thigh_l")).X);
    }

    [Fact]
    public void AHeavierHumanoidIsStouter()
    {
        PrototypeBody light = new PrototypeTestsBuilder().Humanoid(weight: 55).Build();
        PrototypeBody heavy = new PrototypeTestsBuilder().Humanoid(weight: 110).Build();

        heavy.Radii[heavy.Find("spine_03")].Should().BeGreaterThan(light.Radii[light.Find("spine_03")] * 1.3f);
        heavy.Radii[heavy.Find("thigh_l")].Should().BeGreaterThan(light.Radii[light.Find("thigh_l")]);
    }

    [Fact]
    public void AQuadrupedsHeightLengthensItsLegsAlone()
    {
        PrototypeBody low = new PrototypeTestsBuilder().Quadruped(height: 0.5f).Build();
        PrototypeBody high = new PrototypeTestsBuilder().Quadruped(height: 0.9f).Build();

        low.GetModelRest(low.Find("spine_03")).Y.Should().BeApproximately(0.5f, 0.001f);
        high.GetModelRest(high.Find("spine_03")).Y.Should().BeApproximately(0.9f, 0.001f);
        float lowSpine = (low.GetModelRest(low.Find("spine_03")) - low.GetModelRest(low.Find("pelvis"))).Length();
        float highSpine = (high.GetModelRest(high.Find("spine_03")) - high.GetModelRest(high.Find("pelvis"))).Length();
        highSpine.Should().BeApproximately(lowSpine, 0.001f);
        StandsOnTheGround(high, "toe_l");
        StandsOnTheGround(high, "finger_l");
    }

    [Fact]
    public void AQuadrupedTooLowOrAVolantTooNarrowKeepsItsLegsAndWingsTheRightWayRound()
    {
        PrototypeBody low = new PrototypeTestsBuilder().Quadruped(height: 0.01f).Build();
        PrototypeBody narrow = new PrototypeTestsBuilder().Volant(wingSpan: 0.01f).Build();

        low.GetModelRest(low.Find("foot_l")).Y.Should().BeLessThan(low.GetModelRest(low.Find("thigh_l")).Y);
        low.GetModelRest(low.Find("hand_l")).Y.Should().BeLessThan(low.GetModelRest(low.Find("upperarm_l")).Y);
        narrow.GetModelRest(narrow.Find("wing_tip_l")).X.Should().BeGreaterThan(narrow.GetModelRest(narrow.Find("wing_01_l")).X);
    }

    [Fact]
    public void ATailHasTheSegmentsAskedOrNone()
    {
        PrototypeBody four = new PrototypeTestsBuilder().Quadruped(segments: 4).Build();
        PrototypeBody none = new PrototypeTestsBuilder().Quadruped(tail: false).Build();

        four.Names.Count(static name => name.StartsWith("tail_", StringComparison.Ordinal)).Should().Be(4);
        none.Names.Should().NotContain(static name => name.StartsWith("tail_", StringComparison.Ordinal));
    }

    [Fact]
    public void AVolantsWingsSpanWhatIsAsked()
    {
        PrototypeBody body = new PrototypeTestsBuilder().Volant(wingSpan: 3.4f).Build();

        float left = body.GetModelRest(body.Find("wing_tip_l")).X;
        float right = body.GetModelRest(body.Find("wing_tip_r")).X;

        (left - right).Should().BeApproximately(3.4f, 0.001f);
    }

    [Fact]
    public void AVolantHasFrontLegsOnlyWithFourLegs()
    {
        PrototypeBody two = new PrototypeTestsBuilder().Volant(legs: 2).Build();
        PrototypeBody four = new PrototypeTestsBuilder().Volant(legs: 4).Build();

        two.Has("upperarm_l").Should().BeFalse();
        four.Has("upperarm_l").Should().BeTrue();
        StandsOnTheGround(four, "finger_l");
    }

    private static void StandsOnTheGround(PrototypeBody body, string paw)
    {
        float y = body.GetModelRest(body.Find(paw)).Y;
        y.Should().BeApproximately(0, 0.03f, $"{paw} stands on the ground");
    }
}
