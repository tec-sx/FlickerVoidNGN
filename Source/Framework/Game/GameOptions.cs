using System;
using System.Globalization;
using Straylight.Engine;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Gameplay.Navigation;
using Straylight.Framework.Presentation.Graphics;

namespace Straylight.Framework;

/// <summary>The recipe for a game: how the Engine is made, which modules, where it starts. Plain fields, filled in before <see cref="Game.Create"/>.</summary>
public sealed class GameOptions
{
    /// <summary>How the Engine is made, when the game makes it.</summary>
    public EngineOptions Engine;

    /// <summary>An engine already running, as the editor's, which the game uses and leaves running.</summary>
    public EngineCore? ExistingEngine;

    /// <summary>The extensions and the game's own modules, in the order they load: a module that uses another comes after it.</summary>
    public GameModule[] Modules;

    /// <summary>The project's declared tags, a path for the Resource Manager; null for none.</summary>
    public string? TagsFile;

    /// <summary>The folder whose <c>.sldata</c> definitions are read once the modules declared their kinds; null for none.</summary>
    public string? DataFolder;

    /// <summary>The folder of the translations, its <c>.slstrings</c> tables; null for none.</summary>
    public string? TextsFolder;

    /// <summary>The scene loaded once the modules started; null for none.</summary>
    public string? StartScene;

    /// <summary>A mood file laid over all once the modules started, the lens included (<see cref="Presentation.Direction.DirectionManager.TopMood"/>); null for none.</summary>
    public string? Mood;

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

    /// <summary>False: no Graphics, as a server's or a test's game; true draws when the Engine has a Graphics Manager.</summary>
    public bool Presentation;

    /// <summary>The main view's layer, and its size when it draws into a texture rather than the window.</summary>
    public RenderViewDescription MainView;

    /// <summary>False: no actions and no interface, as a server's game; true reads actions when the Engine has an Input Manager.</summary>
    public bool Interface;

    /// <summary>The project's input map, an <c>.slinput</c> path for the Resource Manager; null for no actions.</summary>
    public string? InputMap;

    /// <summary>The player's key bindings, a path for the Resource Manager in a writable folder of the player's; null keeps them only while the game runs.</summary>
    public string? UserBindingsFile;

    public GameOptions()
    {
        Engine = new EngineOptions();
        Modules = Array.Empty<GameModule>();
        StartPlaying = true;
        Navigation = new NavigationOptions();
        Presentation = true;
        MainView = new RenderViewDescription(1280, 720, RenderLayers.World);
        Interface = true;
    }

    /// <summary>The defaults with what the command line changes: <c>--scene</c>, <c>--mood</c>, <c>--frames</c>, <c>--saves</c>, <c>--seed</c>.</summary>
    public static GameOptions FromArguments(string[] arguments, GameOptions defaults)
    {
        GameOptions options = new GameOptions();
        options.Engine = defaults.Engine;
        options.ExistingEngine = defaults.ExistingEngine;
        options.Modules = defaults.Modules;
        options.TagsFile = defaults.TagsFile;
        options.DataFolder = defaults.DataFolder;
        options.TextsFolder = defaults.TextsFolder;
        options.StartScene = defaults.StartScene;
        options.Mood = defaults.Mood;
        options.StartPlaying = defaults.StartPlaying;
        options.SavesFolder = defaults.SavesFolder;
        options.Saves = defaults.Saves;
        options.Seed = defaults.Seed;
        options.Navigation = defaults.Navigation;
        options.FrameLimit = defaults.FrameLimit;
        options.Presentation = defaults.Presentation;
        options.MainView = defaults.MainView;
        options.Interface = defaults.Interface;
        options.InputMap = defaults.InputMap;
        options.UserBindingsFile = defaults.UserBindingsFile;
        for (int i = 0; i + 1 < arguments.Length; i++)
        {
            string value = arguments[i + 1];
            switch (arguments[i])
            {
                case "--scene":
                    options.StartScene = value;
                    i++;
                    break;
                case "--mood":
                    options.Mood = value;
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
