using System.Numerics;

using Straylight.Editor.Core.Scenes;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Volumes;

using StraylightGame = Straylight.Framework.Game;

namespace Straylight.Editor.Core.Paint;

/// <summary>
/// The decal in hand as the game draws it before it is laid: an entity of the running game alone, hung on what it would be laid on, so
/// it lies on that and nothing else. The scene knows nothing of it.
/// </summary>
public sealed class DecalGhost
{
    private readonly EditorScene _scene;
    private StraylightGame? _game;
    private Entity _entity;
    private Entity _under;

    public DecalGhost(EditorScene scene)
    {
        _scene = scene;
    }

    public bool IsShown
    {
        get { return _game is not null; }
    }

    /// <summary>Its place under what it hangs on, while it is shown: what the one laid is to have.</summary>
    public Transform Place
    {
        get { return _game!.Transforms.GetLocal(_entity); }
    }

    /// <summary>
    /// Shows it at a place of the world as large as it is described, whatever the scale of what it hangs on. It is made anew when that is
    /// another or the scene was loaded again, so it lies over the decals there are.
    /// </summary>
    public void Show(in DecalDescription decal, Vector3 position, Quaternion rotation, Entity under)
    {
        StraylightGame game = _scene.Game;
        if (_game != game || _under != under || !game.Entities.IsAlive(_entity) || !game.Entities.IsAlive(under))
        {
            Hide();
            _game = game;
            _under = under;
            _entity = game.Entities.Create();
            game.Transforms.Add(_entity, in Transform.Identity, under);
        }

        game.Transforms.SetWorld(_entity, position, rotation);
        Transform place = game.Transforms.GetLocal(_entity);
        Matrix4x4 turned = Matrix4x4.CreateFromQuaternion(place.Rotation) * game.Transforms.GetWorld(under);
        place.Scale = new Vector3(Undo(turned.X), Undo(turned.Y), Undo(turned.Z));
        game.Transforms.SetLocal(_entity, in place);
        game.Graphics!.Decals.Add(_entity, in decal);
    }

    public void Hide()
    {
        StraylightGame? game = _game;
        _game = null;
        if (game is not null && game == _scene.Game && game.Entities.IsAlive(_entity))
        {
            // The entity's rows go at the frame's end alone, after it is drawn.
            game.Graphics!.Decals.Remove(_entity);
            game.Entities.Destroy(_entity);
        }
    }

    // The scale that makes an axis as long as it was before what it hangs on scaled it; none where that is flat.
    private static float Undo(Vector4 axis)
    {
        float length = axis.Length();
        return length > 0 ? 1 / length : 1;
    }
}
