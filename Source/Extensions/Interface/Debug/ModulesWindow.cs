using System;
using Straylight.Framework;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>What the game's modules tell of themselves (<see cref="GameModule.Tell"/>), such as the music's voices and the camera's stack.</summary>
public sealed class ModulesWindow : TextWindow
{
    private readonly Game _game;

    public ModulesWindow(Game game)
        : base("Modules", "Game")
    {
        _game = game;
    }

    protected override void Write(DebugText line)
    {
        ReadOnlySpan<GameModule> modules = _game.Modules.All;
        for (int i = 0; i < modules.Length; i++)
        {
            int before = line.Bytes.Length;
            line.Add(modules[i].Name).End();
            int told = line.Bytes.Length;
            modules[i].Tell(_game, line);
            if (line.Bytes.Length == told)
            {
                line.CutTo(before);
                continue;
            }

            line.End();
        }
    }
}
