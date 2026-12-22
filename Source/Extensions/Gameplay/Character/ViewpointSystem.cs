using System.Numerics;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Framework;
using Straylight.Framework.Presentation.Direction;

namespace Straylight.Extensions.Gameplay.Character;

/// <summary>Moves the feet's viewpoint and its direction to the picture shown last frame, before the frame's animation, while the trait views from it.</summary>
public sealed class ViewpointSystem : GameSystem
{
    private readonly CharacterTrait _trait;
    private readonly DirectionManager _direction;

    public ViewpointSystem(CharacterTrait trait, DirectionManager direction)
        : base("character viewpoint")
    {
        _trait = trait;
        _direction = direction;
        RunsWhilePaused = true;
        RunsWhileEditing = true;
    }

    public override void Update(in FrameTime time)
    {
        if (_trait.ViewFromPicture && _direction.HasPicture)
        {
            CameraSetup picture = _direction.Picture;
            _trait.Viewpoint = picture.Position;
            _trait.ViewDirection = new Vector3(-picture.View.M13, -picture.View.M23, -picture.View.M33);
        }
    }
}
