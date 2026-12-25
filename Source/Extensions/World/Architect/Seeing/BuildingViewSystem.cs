using Straylight.Framework;

namespace Straylight.Extensions.Architect.Seeing;

/// <summary>Opens the viewer's building to the camera once everybody stands where the frame draws them.</summary>
internal sealed class BuildingViewSystem : GameSystem
{
    private readonly BuildingView _view;

    public BuildingViewSystem(BuildingView view)
        : base("Building view")
    {
        _view = view;
    }

    public override void Update(in FrameTime time)
    {
        _view.Update(time.Seconds);
    }
}
