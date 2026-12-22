using Straylight.Framework;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>The frame: frames a second, the frame's milliseconds, and the time of each row of the game's last whole frame in microseconds.</summary>
public sealed class FrameWindow : TextWindow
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

    protected override void Write(DebugText line)
    {
        line.Add(_page.FramesPerSecond, "0").Add(" fps, ").Add(_page.FrameMilliseconds, "0.00").Add(" ms a frame").End();
        line.End();
        FrameProfile profile = _game.Frame.Profile;
        for (int i = 0; i < profile.PreviousCount; i++)
        {
            line.AddTime(profile.GetPreviousName(i), profile.GetPreviousMilliseconds(i)).End();
        }
    }
}
