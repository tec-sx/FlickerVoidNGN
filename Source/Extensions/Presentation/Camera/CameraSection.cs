using Straylight.Framework.Saves;

namespace Straylight.Extensions.Presentation.Camera;

/// <summary>The camera's share of a save: the stack of cameras by id, the live one last. A load cuts to it with nothing fading.</summary>
public sealed class CameraSection : SaveSection
{
    private readonly CameraDirector _director;

    public CameraSection(CameraDirector director)
    {
        _director = director;
    }

    public override string Name
    {
        get
        {
            return "camera";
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
        _director.Save(writer);
    }

    public override void Read(ref SaveReader reader, int version)
    {
        _director.Load(ref reader);
    }

    public override void Reset()
    {
        _director.Reset();
    }
}
