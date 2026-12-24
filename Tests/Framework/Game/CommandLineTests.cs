namespace Straylight.Framework.Tests;

public sealed class CommandLineTests
{
    [Fact]
    public void ReadsSwitchesAndValuesWhereverTheyStand()
    {
        CommandLine line = new CommandLine(new string[] { "--check", "--frames", "120", "--hour", "18.5", "--scene", "Wood" });

        line.Has("--check").Should().BeTrue();
        line.Has("--profile").Should().BeFalse();
        line.ReadInteger("--frames", 600).Should().Be(120);
        line.ReadInteger("--seed", 1).Should().Be(1);
        line.ReadNumber("--hour", -1).Should().Be(18.5f);
        line.Read("--scene").Should().Be("Wood");
        line.Read("--mood").Should().BeNull();
        line.FindUnread().Should().BeNull();
    }

    [Fact]
    public void GivesEveryValueOfAnOptionGivenAgain()
    {
        CommandLine line = new CommandLine(new string[] { "--set", "r.VSync=true", "--set", "r.MaxFps=60" });

        line.ReadAll("--set").Should().Equal("r.VSync=true", "r.MaxFps=60");
        line.Read("--set").Should().Be("r.MaxFps=60", "the last one given wins");
    }

    [Fact]
    public void TellsTheFirstWordNobodyAskedFor()
    {
        CommandLine line = new CommandLine(new string[] { "--check", "--windw", "--frames", "3" });
        line.Has("--check");
        line.Read("--frames");

        line.FindUnread().Should().Be("--windw");
    }

    [Theory]
    [InlineData("--frames needs a whole number, not 'ten'.", "--frames", "ten")]
    [InlineData("--frames needs a whole number, not '-3'.", "--frames", "-3")]
    [InlineData("--frames needs a value after it.", "--frames")]
    [InlineData("--frames needs a value after it.", "--frames", "--check")]
    public void AValueItCannotReadIsTold(string told, params string[] arguments)
    {
        CommandLine line = new CommandLine(arguments);

        Action read = () => line.ReadInteger("--frames", 600);

        read.Should().Throw<FormatException>().WithMessage(told);
    }
}
