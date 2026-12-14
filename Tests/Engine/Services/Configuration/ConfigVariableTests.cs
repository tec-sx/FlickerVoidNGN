using Straylight.Engine.Services.Configuration;

namespace Straylight.Engine.Services.Tests.Configuration;

public class ConfigVariableTests
{
    private enum Quality
    {
        Low = 1,
        High = 4,
    }

    [Fact]
    public void ChoicesTakeTheirNamesIgnoringCase()
    {
        ConfigVariable quality = ConfigVariable.CreateChoice("r.Quality", "How good.", Quality.Low);

        string shown = quality.Execute("high");

        shown.Should().Be("r.Quality = High");
        quality.Integer.Should().Be((int)Quality.High);
        quality.Choices.Should().Equal("Low", "High");
        quality.Kind.Should().Be(ConfigValueKind.Choice);
    }

    [Fact]
    public void ChoicesRejectNumbersAndUnknownNames()
    {
        ConfigVariable quality = ConfigVariable.CreateChoice("r.Quality", "How good.", Quality.Low);

        bool number = quality.TrySet("4");
        string unknown = quality.Execute("ultra");

        number.Should().BeFalse();
        unknown.Should().Be("'ultra' is not one of Low, High for r.Quality.");
        quality.Integer.Should().Be((int)Quality.Low);
    }

    [Fact]
    public void ChoicesAreSetByTheirEnumsNumber()
    {
        ConfigVariable quality = ConfigVariable.CreateChoice("r.Quality", "How good.", Quality.Low);

        quality.Set((int)Quality.High);

        quality.Text.Should().Be("High");
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("on", true)]
    [InlineData("True", true)]
    [InlineData("yes", true)]
    [InlineData("0", false)]
    [InlineData("off", false)]
    [InlineData("false", false)]
    [InlineData("No", false)]
    public void SwitchesTakeOnesZerosAndWords(string text, bool expected)
    {
        ConfigVariable rayTracing = ConfigVariable.CreateBoolean("r.RayTracing", "Traces rays.", !expected);

        bool set = rayTracing.TrySet(text);

        set.Should().BeTrue();
        rayTracing.Boolean.Should().Be(expected);
        rayTracing.Text.Should().Be(expected ? "true" : "false");
    }

    [Fact]
    public void WholeNumbersRejectFractions()
    {
        ConfigVariable count = ConfigVariable.CreateInteger("r.Cascades", "Shadow cascades.", 4);

        bool set = count.TrySet("2.5");
        string shown = count.Execute("three");

        set.Should().BeFalse();
        shown.Should().Be("'three' is not a whole number for r.Cascades.");
        count.Integer.Should().Be(4);
    }

    [Fact]
    public void NumbersReadTheSameInEveryLanguage()
    {
        ConfigVariable scale = ConfigVariable.CreateNumber("time.Scale", "Game speed.", 1f);

        bool set = scale.TrySet("0.5");

        set.Should().BeTrue();
        scale.Number.Should().Be(0.5f);
        scale.Text.Should().Be("0.5");
    }

    [Fact]
    public void KnowsWhetherItHoldsItsDefaultAndResetsToIt()
    {
        ConfigVariable scale = ConfigVariable.CreateNumber("time.Scale", "Game speed.", 1f);
        scale.Set(0.5f);
        bool changed = !scale.IsDefault;

        scale.Reset();

        changed.Should().BeTrue();
        scale.Number.Should().Be(1);
        scale.IsDefault.Should().BeTrue();
        scale.DefaultText.Should().Be("1");
    }

    [Fact]
    public void RaisesChangedOnlyWhenTheValueChanges()
    {
        ConfigVariable paused = ConfigVariable.CreateBoolean("physics.Paused", "Stops physics.", false);
        int changes = 0;
        paused.Changed += variable => changes++;

        paused.Set(true);
        paused.Set(true);
        paused.TrySet("on");

        changes.Should().Be(1);
    }

    [Fact]
    public void SettingTheWrongKindThrows()
    {
        ConfigVariable paused = ConfigVariable.CreateBoolean("physics.Paused", "Stops physics.", false);

        Action set = () => paused.Set(2.5f);

        set.Should().Throw<InvalidOperationException>();
    }
}
