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

    [Theory]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("-Infinity")]
    [InlineData("1e39")]
    public void NumbersRefuseWhatIsNotFinite(string text)
    {
        ConfigVariable scale = ConfigVariable.CreateNumber("r.Scale", "How big.", 0.5f);

        bool set = scale.TrySet(text);
        string shown = scale.Execute(text);

        set.Should().BeFalse();
        shown.Should().Be("'" + text + "' is not a number for r.Scale.");
        scale.Number.Should().Be(0.5f);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void NumbersAreNeverSetToWhatIsNotFinite(float value)
    {
        ConfigVariable scale = ConfigVariable.CreateNumber("r.Scale", "How big.", 0.5f);

        Action set = () => scale.Set(value);

        set.Should().Throw<ArgumentOutOfRangeException>();
        scale.Number.Should().Be(0.5f);
    }

    [Theory]
    [InlineData("1.5")]
    [InlineData("-0.001")]
    public void NumbersRefuseTypedTextOutsideTheirRange(string text)
    {
        ConfigVariable volume = ConfigVariable.CreateNumber("audio.Volume", "How loud.", 0.5f, 0, 1);

        bool set = volume.TrySet(text);
        string shown = volume.Execute(text);

        set.Should().BeFalse();
        shown.Should().Be("'" + text + "' is not from 0 to 1 for audio.Volume.");
        volume.Number.Should().Be(0.5f);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("9")]
    public void WholeNumbersRefuseTypedTextOutsideTheirRange(string text)
    {
        ConfigVariable weights = ConfigVariable.CreateInteger("r.SkinWeights", "How many joints.", 8, 1, 8);

        bool set = weights.TrySet(text);
        string shown = weights.Execute(text);

        set.Should().BeFalse();
        shown.Should().Be("'" + text + "' is not from 1 to 8 for r.SkinWeights.");
        weights.Integer.Should().Be(8);
    }

    [Fact]
    public void TakesTheEndsOfItsRange()
    {
        ConfigVariable volume = ConfigVariable.CreateNumber("audio.Volume", "How loud.", 0.5f, 0, 1);
        ConfigVariable weights = ConfigVariable.CreateInteger("r.SkinWeights", "How many joints.", 8, 1, 8);

        bool most = volume.TrySet("1");
        bool least = weights.TrySet("1");

        most.Should().BeTrue();
        least.Should().BeTrue();
        volume.Number.Should().Be(1);
        weights.Integer.Should().Be(1);
        volume.HasRange.Should().BeTrue();
    }

    [Fact]
    public void AValueSetByItsOwnerIsHeldInsideTheRange()
    {
        ConfigVariable volume = ConfigVariable.CreateNumber("audio.Volume", "How loud.", 0.5f, 0, 1);
        ConfigVariable weights = ConfigVariable.CreateInteger("r.SkinWeights", "How many joints.", 8, 1, 8);

        volume.Set(1.5f);
        weights.Set(-3);

        volume.Number.Should().Be(1);
        volume.Text.Should().Be("1");
        weights.Integer.Should().Be(1);
    }

    [Fact]
    public void AVariableWithoutARangeTakesAnyFiniteNumber()
    {
        ConfigVariable scale = ConfigVariable.CreateNumber("r.Scale", "How big.", 0.5f);
        ConfigVariable count = ConfigVariable.CreateInteger("r.Count", "How many.", 1);

        bool number = scale.TrySet("-1e30");
        bool whole = count.TrySet("-2147483648");

        number.Should().BeTrue();
        whole.Should().BeTrue();
        scale.HasRange.Should().BeFalse();
    }

    [Theory]
    [InlineData(2, 0, 1)]
    [InlineData(0.5f, 1, 0)]
    [InlineData(float.NaN, 0, 1)]
    public void ARangeHoldsTheValueItIsDeclaredWith(float value, float minimum, float maximum)
    {
        Action create = () => ConfigVariable.CreateNumber("audio.Volume", "How loud.", value, minimum, maximum);

        create.Should().Throw<ArgumentOutOfRangeException>();
    }
}
