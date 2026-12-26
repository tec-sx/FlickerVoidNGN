using System;
using System.IO;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Flow;
using Straylight.Framework.Graphics.Solids;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Framework;

/// <summary>
/// Reads all of a game's content once, as a build or a test does before anyone plays it: beside the data, read as the game was made,
/// it loads every scene, spawns every template, shows every view with its sample and reads every other file the parts and the modules
/// read (<see cref="GameModule.Check"/>), named by a scene or not.
/// </summary>
public static class ContentCheck
{
    private const string SceneExtension = ".slscene";
    private const string TemplateExtension = ".slentity";
    private const string SolidExtension = ".slsolid";
    private const string ExtensionsFolder = "Extensions/";
    private const string KitsFolder = "Kits/";

    /// <summary>
    /// How many warnings and errors the game told since it was made, each with its file in the log. The game is stopped and its world
    /// is what the check left, so it is for nothing but disposing afterwards.
    /// </summary>
    public static long Run(Game game)
    {
        game.Stop();
        LogCategory log = game.Engine.Log.Category("Check");
        int scenes = CheckAll(game, SceneExtension, log);

        // Into the last scene, which takes the copies as the game's own would.
        int templates = CheckAll(game, TemplateExtension, log);
        int others = CheckAll(game, string.Empty, log);
        int views = 0;
        if (game.UI is not null)
        {
            views = game.UI.CheckViews();
        }

        log.Write(LogLevel.Information, scenes + " scenes, " + templates + " templates, " + views + " views and " + others + " other files were read.");
        return game.Engine.Log.Problems;
    }

    private static int CheckAll(Game game, string extension, LogCategory log)
    {
        int read = 0;
        string[] paths = game.Engine.Resources.List(string.Empty, "*" + extension);
        for (int i = 0; i < paths.Length; i++)
        {
            string own = Path.GetExtension(paths[i]);
            if (own != extension && (own == SceneExtension || own == TemplateExtension))
            {
                continue;
            }

            if (IsLeftOut(game, paths[i]))
            {
                continue;
            }

            try
            {
                if (Check(game, own, paths[i]))
                {
                    read++;
                }
            }
            catch (Exception exception) when (exception is ResourceException || RuleTypes.IsDataFault(exception))
            {
                log.Write(LogLevel.Error, exception.Message);
            }
        }

        return read;
    }

    /// <summary>Whether the file came with a module the game has beside it and did not switch on: nothing here would read it (<c>Extensions/Name</c>, <c>Kits/Name</c>).</summary>
    private static bool IsLeftOut(Game game, string path)
    {
        ReadOnlySpan<char> left = path;
        if (left.StartsWith(ExtensionsFolder, StringComparison.Ordinal))
        {
            left = left.Slice(ExtensionsFolder.Length);
        }
        else if (left.StartsWith(KitsFolder, StringComparison.Ordinal))
        {
            left = left.Slice(KitsFolder.Length);
        }
        else
        {
            return false;
        }

        int end = left.IndexOf('/');
        if (end < 0)
        {
            return false;
        }

        ReadOnlySpan<char> name = left.Slice(0, end);
        ReadOnlySpan<GameModule> modules = game.Modules.All;
        for (int i = 0; i < modules.Length; i++)
        {
            if (name.SequenceEqual(modules[i].Name))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Reads the file; false for one no part and no module reads.</summary>
    private static bool Check(Game game, string extension, string path)
    {
        switch (extension)
        {
            case SceneExtension:
                game.ClearWorld();
                game.Scenes.Load(path);
                return true;
            case TemplateExtension:
                EntityTemplate template = game.Scenes.GetTemplate(path);
                Transform place = Transform.Identity;
                game.Scenes.Spawn(template, in place, Entity.None);
                return true;
            case FlowManager.Extension:
                game.Flow.Load(path);
                return true;
            case BehaviourManager.Extension:
                game.Behaviour.LoadTree(path);
                return true;
            case SolidExtension:
                game.Engine.Resources.Load<Solid>(path);
                return true;
        }

        if (game.Animation.Library.Check(path) || (game.Audio is not null && game.Audio.Library.Check(path))
            || (game.Direction is not null && game.Direction.Library.Check(path)))
        {
            return true;
        }

        ReadOnlySpan<GameModule> modules = game.Modules.All;
        for (int i = 0; i < modules.Length; i++)
        {
            if (modules[i].Check(game, path))
            {
                return true;
            }
        }

        return false;
    }
}
