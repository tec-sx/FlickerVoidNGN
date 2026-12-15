using System;
using System.Globalization;
using Straylight.Engine;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Gameplay.Navigation;

namespace Straylight.Framework;

/// <summary>The recipe for a game: how the Engine is made, which kits, where it starts. Plain fields, filled in before <see cref="Game.Create"/>.</summary>
public sealed class GameOptions
{
    /// <summary>How the Engine is made, when the game makes it.</summary>
    public EngineOptions Engine;

    /// <summary>An engine already running, as the editor's, which the game uses and leaves running.</summary>
    public EngineCore? ExistingEngine;

    /// <summary>In any order; they are loaded by what they require.</summary>
    public Kit[] Kits;

    /// <summary>The project's declared tags, a path for the Resource Manager; null for none.</summary>
    public string? TagsFile;

    /// <summary>The scene loaded once the kits started; null for none.</summary>
    public string? StartScene;

    /// <summary>False: the editor's state, where looks are attached and nothing is simulated.</summary>
    public bool StartPlaying;

    /// <summary>The folder on disk saves are written to; with neither this nor <see cref="Saves"/>, saves are kept in memory.</summary>
    public string? SavesFolder;

    /// <summary>Where saves are written, in place of <see cref="SavesFolder"/>, as tests want.</summary>
    public IFileSource? Saves;

    /// <summary>The seed of the game's random streams; 0 takes one from the clock.</summary>
    public ulong Seed;

    /// <summary>Frames to run before <see cref="Game.RunFrame"/> answers false; 0 for no end.</summary>
    public int FrameLimit;

    /// <summary>How the walkable ground is built.</summary>
    public NavigationOptions Navigation;

    public GameOptions()
    {
        Engine = new EngineOptions();
        Kits = Array.Empty<Kit>();
        StartPlaying = true;
        Navigation = new NavigationOptions();
    }

    /// <summary>The defaults with what the command line changes: <c>--scene</c>, <c>--frames</c>, <c>--saves</c>, <c>--seed</c>.</summary>
    public static GameOptions FromArguments(string[] arguments, GameOptions defaults)
    {
        GameOptions options = new GameOptions();
        options.Engine = defaults.Engine;
        options.ExistingEngine = defaults.ExistingEngine;
        options.Kits = defaults.Kits;
        options.TagsFile = defaults.TagsFile;
        options.StartScene = defaults.StartScene;
        options.StartPlaying = defaults.StartPlaying;
        options.SavesFolder = defaults.SavesFolder;
        options.Saves = defaults.Saves;
        options.Seed = defaults.Seed;
        options.Navigation = defaults.Navigation;
        options.FrameLimit = defaults.FrameLimit;
        for (int i = 0; i + 1 < arguments.Length; i++)
        {
            string value = arguments[i + 1];
            switch (arguments[i])
            {
                case "--scene":
                    options.StartScene = value;
                    i++;
                    break;
                case "--frames":
                    options.FrameLimit = int.Parse(value, CultureInfo.InvariantCulture);
                    i++;
                    break;
                case "--saves":
                    options.SavesFolder = value;
                    i++;
                    break;
                case "--seed":
                    options.Seed = ulong.Parse(value, CultureInfo.InvariantCulture);
                    i++;
                    break;
            }
        }

        return options;
    }
}
