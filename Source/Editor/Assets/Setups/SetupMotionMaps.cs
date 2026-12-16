using Straylight.Editor.Core.Setups.Files;
using Straylight.Editor.Core.Setups.Motions;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Editor.Assets;

namespace Straylight.Editor.Assets.Setups;

/// <summary>The motion maps one setup editor edits, each opened once as a <see cref="MotionMapDocument"/> and held unsaved once edited.</summary>
public sealed class SetupMotionMaps(UnsavedContent content, Straylight.Editor.Core.Setups.Files.SetupTypes types) : ISetupMotionMaps
{
    private readonly Dictionary<string, MotionMapDocument?> _documents = new(ContentManager.PathComparer);

    public MotionMapFile? Open(string path)
    {
        if (!_documents.TryGetValue(path, out MotionMapDocument? document))
        {
            document = TryOpen(path);
            _documents[path] = document;
        }

        return document?.Map;
    }

    public void Edited(string path)
    {
        if (_documents.TryGetValue(path, out MotionMapDocument? document))
        {
            document?.Hold();
        }
    }

    private MotionMapDocument? TryOpen(string path)
    {
        try
        {
            return new MotionMapDocument(content, types, path);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
