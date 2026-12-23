using System;
using System.Numerics;
using Hexa.NET.ImGui;
using Straylight.Framework;
using Straylight.Framework.Debugging;
using Straylight.Framework.Input;

namespace Straylight.Extensions.Debug;

/// <summary>While open, what the systems draw over the world: the lines of <see cref="Game.Lines"/>, under the page's panels.</summary>
public sealed class LinesWindow : DebugWindow
{
    private readonly Game _game;
    private readonly ActionManager _actions;

    public LinesWindow(Game game, ActionManager actions)
        : base("Lines", "Framework")
    {
        _game = game;
        _actions = actions;
    }

    public override void Draw()
    {
        ReadOnlySpan<DebugLine> lines = _game.Lines.Lines;
        ImDrawListPtr list = ImGui.GetBackgroundDrawList();
        for (int i = 0; i < lines.Length; i++)
        {
            Vector2 from;
            Vector2 to;
            if (_actions.Pointer.TryGetPixel(lines[i].From, out from) && _actions.Pointer.TryGetPixel(lines[i].To, out to))
            {
                list.AddLine(from, to, lines[i].Color, 1.5f);
            }
        }

        ImGui.TextUnformatted("The systems' lines are drawn while this is open."u8);
    }
}
