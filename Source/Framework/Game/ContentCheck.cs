using System;
using System.IO;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Flow;
using Straylight.Framework.Scenes;

namespace Straylight.Framework;

/// <summary>
/// Reads all of a game's content once, as a build or a test does before anyone plays it: beside the data and the texts, read as the
/// game was made, it loads every scene, spawns every template and reads every flow and state tree.
/// </summary>
public static class ContentCheck
{
    /// <summary>
    /// How many warnings and errors the game told since it was made, each with its file in the log. The game is stopped and its world
    /// is what the check left, so it is for nothing but disposing afterwards.
    /// </summary>
    public static long Run(Game game)
    {
        game.Stop();
        LogCategory log = game.Engine.Log.Category("Check");
        int scenes = CheckAll(game, ".slscene", log);

        // Into the last scene, which takes the copies as the game's own would.
        int templates = CheckAll(game, ".slentity", log);
        int flows = CheckAll(game, FlowManager.Extension, log);
        int trees = CheckAll(game, BehaviourManager.Extension, log);
        log.Write(LogLevel.Information, scenes + " scenes, " + templates + " templates, " + flows + " flows and " + trees + " state trees were read.");
        return game.Engine.Log.Problems;
    }

    private static int CheckAll(Game game, string extension, LogCategory log)
    {
        string[] paths = game.Engine.Resources.List(string.Empty, "*" + extension);
        for (int i = 0; i < paths.Length; i++)
        {
            try
            {
                Check(game, extension, paths[i]);
            }
            catch (Exception exception) when (exception is ResourceException || exception is InvalidOperationException)
            {
                log.Write(LogLevel.Error, exception.Message);
            }
        }

        return paths.Length;
    }

    private static void Check(Game game, string extension, string path)
    {
        switch (extension)
        {
            case ".slscene":
                game.ClearWorld();
                game.Scenes.Load(path);
                break;
            case ".slentity":
                EntityTemplate template = game.Scenes.GetTemplate(path);
                Transform place = Transform.Identity;
                game.Scenes.Spawn(template, in place, Entity.None);
                break;
            case FlowManager.Extension:
                game.Flow.Load(path);
                break;
            default:
                game.Behaviour.LoadTree(path);
                break;
        }
    }
}
