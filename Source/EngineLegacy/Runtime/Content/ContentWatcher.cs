using Arch.System;

using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EngineLegacy.Runtime.Content;

/// <summary>
/// Watches the content folder for files that change on disk (<see cref="SavedFiles"/>) and reports each one to the content manager
/// once per frame, on the game thread, after its writes have settled and it can be read. In a development build (one with a
/// <see cref="ContentBuildManifest"/>) it also writes the game's <see cref="ContentSchemas"/> into its source folders and runs
/// the builder over them (<see cref="ContentBuildProcess"/>), so a saved source file reaches the game the same way.
/// </summary>
public sealed class ContentWatcher : ISystem<GameTime>
{
    private readonly IContentManager _content;
    private readonly ContentSchemas? _schemas;
    private SavedFiles? _saved;
    private ContentBuildProcess? _builder;

    public ContentWatcher(IContentManager content, ContentSchemas? schemas = null)
    {
        _content = content;
        _schemas = schemas;
    }

    public void Initialize()
    {
        _saved = new SavedFiles(_content.RootDirectory, IsNotBuildersLock);
        StartBuilder();
    }

    public void BeforeUpdate(in GameTime t)
    {
    }

    public void Update(in GameTime t)
    {
        if (_saved is null)
        {
            return;
        }

        IReadOnlyList<string> saved = _saved.Collect();
        foreach (string path in saved)
        {
            _content.NotifyChanged(path);
        }
    }

    public void AfterUpdate(in GameTime t)
    {
    }

    public void Dispose()
    {
        _builder?.Dispose();
        _saved?.Dispose();
    }

    /// <summary>Leaves out the lock the watching builder keeps open while it runs.</summary>
    private static bool IsNotBuildersLock(string path)
    {
        string name = Path.GetFileName(path);
        return name != ContentBuildManifest.LockFileName;
    }

    private void StartBuilder()
    {
        ContentBuildManifest? manifest = ContentBuildManifest.Find(_content.RootDirectory);
        if (manifest is null)
        {
            return;
        }

        foreach (ContentBuildFolder folder in manifest.Folders)
        {
            if (!folder.Engine)
            {
                _ = _schemas?.WriteInBackground(folder.Source);
            }
        }

        string manifestPath = Path.Combine(_content.RootDirectory, ContentBuildManifest.FileName);
        _builder = ContentBuildProcess.Start(manifest, manifestPath);
    }
}
