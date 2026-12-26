using System.Diagnostics;

namespace Straylight.Extensions.Debug.Tests;

/// <summary>What a click on a line of a view's file starts.</summary>
public sealed class SourceOpenerTests
{
    private const string File = "/games/Harbour/Views/Hud Parts/Speed.slview";

    [Fact]
    public void WithNothingSaidVisualStudioCodeOpensTheLine()
    {
        ProcessStartInfo start = SourceOpener.CreateStart(string.Empty, File, 12, false);

        start.FileName.Should().Be("code");
        start.ArgumentList.Should().Equal("-g", File + ":12");
    }

    [Fact]
    public void OnWindowsTheFileAndTheLineReachTheScriptAsValuesOnly()
    {
        ProcessStartInfo start = SourceOpener.CreateStart(string.Empty, "C:\\Games\\$(calc)\\Speed.slview", 12, true);

        start.FileName.Should().Be("powershell");
        start.ArgumentList.Should().NotContain(argument => argument.Contains("calc"));
        start.Environment["STRAYLIGHT_FILE"].Should().Be("C:\\Games\\$(calc)\\Speed.slview");
        start.Environment["STRAYLIGHT_LINE"].Should().Be("12");
    }

    [Theory]
    [InlineData("rider --line {line} \"{file}\"", "rider", "--line 12 \"" + File + "\"")]
    [InlineData("\"C:/Program Files/Notepad++/notepad++.exe\" -n{line} \"{file}\"", "C:/Program Files/Notepad++/notepad++.exe", "-n12 \"" + File + "\"")]
    [InlineData("vim", "vim", "")]
    public void TheProgramNamedGetsThemWhereItSays(string program, string name, string arguments)
    {
        ProcessStartInfo start = SourceOpener.CreateStart(program, File, 12, true);

        start.FileName.Should().Be(name);
        start.Arguments.Should().Be(arguments);
    }
}
