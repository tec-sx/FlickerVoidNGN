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
        DebugText line = DebugText.Line;
        line.Add(_page.FramesPerSecond, "0").Add(" fps, ").Add(_page.FrameMilliseconds, "0.00").Add(" ms a frame").Draw();
        ImGui.Separator();
        FrameProfile profile = _game.Frame.Profile;
        for (int i = 0; i < profile.PreviousCount; i++)
        {
            line.AddTime(profile.GetPreviousName(i), profile.GetPreviousMilliseconds(i)).Draw();
        }
    }
}
