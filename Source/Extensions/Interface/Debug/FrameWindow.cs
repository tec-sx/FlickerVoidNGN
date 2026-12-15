using System.Globalization;
using Hexa.NET.ImGui;
using Straylight.Framework;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>The frame: frames a second, the frame's milliseconds, and the time of each row of the game's last whole frame in microseconds.</summary>
public sealed class FrameWindow : DebugWindow
{
    private readonly Game _game;
    private readonly DebugInterface _page;

    public FrameWindow(Game game, DebugInterface page)
        : base("Frame", "Engine")
    {
        _game = game;
        _page = page;
        IsOpen = true;
    }

    public override void Draw()
    {
        string rate = _page.FramesPerSecond.ToString("0", CultureInfo.InvariantCulture);
        string milliseconds = _page.FrameMilliseconds.ToString("0.00", CultureInfo.InvariantCulture);
        ImGui.TextUnformatted(rate + " fps, " + milliseconds + " ms a frame");
        ImGui.Separator();
        FrameProfile profile = _game.Frame.Profile;
        for (int i = 0; i < profile.PreviousCount; i++)
        {
            double microseconds = profile.GetPreviousMilliseconds(i) * 1000;
            string time = microseconds.ToString("0.0", CultureInfo.InvariantCulture);
            ImGui.TextUnformatted(profile.GetPreviousName(i).PadRight(14) + time.PadLeft(9) + " µs");
        }
    }
}
