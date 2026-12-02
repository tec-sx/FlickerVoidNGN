using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Runtime.Content;

namespace FlickerVoid.Engine.Animation.Animators;

/// <summary>
/// Loads the rigs the content build baked beside skinned models (<c>Fox.glb</c>'s <c>Fox.fvrig</c>) the first time one is asked
/// for, and forgets one whose file changed on disk, so the next ask reads it again.
/// </summary>
public sealed class RigLibrary : IDisposable
{
    private readonly IContentManager _content;
    private readonly Dictionary<string, Rig?> _rigs = new(ContentManager.PathComparer);
    private readonly List<string> _changed = [];

    public RigLibrary(IContentManager content)
    {
        _content = content;
        _content.Changed += HandleChanged;
    }

    /// <summary>The model's rig, or null for a model without one: a rigid model, or one the content build has not baked.</summary>
    public Rig? Find(string model)
    {
        if (_rigs.TryGetValue(model, out Rig? rig))
        {
            return rig;
        }

        string path = Rig.GetPath(model);
        string fullPath = _content.GetFullPath(path);
        if (File.Exists(fullPath))
        {
            using FileStream stream = File.OpenRead(fullPath);
            rig = RigFile.Read(stream);
        }

        _rigs[model] = rig;
        return rig;
    }

    public void Dispose()
    {
        _content.Changed -= HandleChanged;
    }

    private void HandleChanged(string fullPath)
    {
        if (!fullPath.EndsWith(Rig.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _changed.Clear();
        foreach (string model in _rigs.Keys)
        {
            string path = Rig.GetPath(model);
            string rigPath = _content.GetFullPath(path);
            if (ContentManager.PathComparer.Equals(rigPath, fullPath))
            {
                _changed.Add(model);
            }
        }

        foreach (string model in _changed)
        {
            _rigs.Remove(model);
        }
    }
}
