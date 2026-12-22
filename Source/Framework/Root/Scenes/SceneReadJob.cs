using System;
using System.Collections.Generic;
using Straylight.Engine.Managers.Threads;
using Straylight.Engine.Services.Resources;

namespace Straylight.Framework.Scenes;

/// <summary>Reads the scene a travel goes to and every template placed in it, while the game goes on where it is.</summary>
internal sealed class SceneReadJob : BackgroundJob
{
    private readonly ResourceManager _resources;
    private readonly HashSet<string> _seen = new HashSet<string>(ResourcePath.Comparer);

    public SceneReadJob(ResourceManager resources)
    {
        _resources = resources;
    }

    /// <summary>The scene to read, set before the job is started; empty once its file was taken.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>The scene read; null when it can't be, as <see cref="Problem"/> tells.</summary>
    public SceneFile? File { get; private set; }

    public string? Problem { get; private set; }

    /// <summary>Lets go of what it read, so the same scene is read again for the next travel to it.</summary>
    public void Clear()
    {
        Path = string.Empty;
        File = null;
        Problem = null;
    }

    protected override void Execute()
    {
        _seen.Clear();
        SceneFile? file;
        string? problem;
        if (_resources.TryLoad(Path, out file, out problem))
        {
            ReadTemplates(file!);
        }

        File = file;
        Problem = problem;
    }

    // A template that can't be read is told as the scene is made, which asks for it again.
    private void ReadTemplates(SceneFile file)
    {
        ReadOnlySpan<string?> paths = file.Templates;
        for (int i = 0; i < paths.Length; i++)
        {
            string? path = paths[i];
            if (path is null || !_seen.Add(path))
            {
                continue;
            }

            EntityTemplate? template;
            string? problem;
            if (_resources.TryLoad(path, out template, out problem))
            {
                ReadTemplates(template!.File);
            }
        }
    }
}
