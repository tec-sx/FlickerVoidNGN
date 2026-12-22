using Straylight.Framework.Saves;

namespace Straylight.Framework.Scenes;

/// <summary>
/// The scenes' share of a save: which scenes are loaded, what of them was destroyed, spawned or carried in, and every saved kind's
/// state of their entities. Registered first, so the entities other sections name exist when they read.
/// </summary>
public sealed class SceneSection : SaveSection
{
    private readonly SceneManager _scenes;

    public SceneSection(SceneManager scenes)
    {
        _scenes = scenes;
    }

    public override string Name
    {
        get
        {
            return "scenes";
        }
    }

    public override int Version
    {
        get
        {
            return 1;
        }
    }

    public override void Write(SaveWriter writer)
    {
        _scenes.SaveState(writer);
    }

    public override void Read(ref SaveReader reader, int version)
    {
        _scenes.LoadState(ref reader);
    }

    public override bool Check(ref SaveReader reader, int version, out string problem)
    {
        return _scenes.CheckState(ref reader, out problem);
    }

    public override void Reset()
    {
        _scenes.ResetState();
    }
}
