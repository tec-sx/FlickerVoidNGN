using Straylight.Editor.Core.Undo;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Scenes;

/// <summary>An entity added to the scene or taken out, kept whole with its place in the file's order.</summary>
internal sealed class EntitiesStep : UndoStep
{
    private readonly EditorScene _scene;
    private readonly Entity _entity;
    private readonly int _index;
    private readonly bool _added;

    public EntitiesStep(string name, EditorScene scene, Entity entity, int index, bool added)
        : base(name)
    {
        _scene = scene;
        _entity = entity;
        _index = index;
        _added = added;
    }

    public override long Size
    {
        get
        {
            string text = _entity.Entry.ToJsonString();
            return text.Length * sizeof(char);
        }
    }

    public override void Undo()
    {
        if (_added)
        {
            _scene.RemoveEntry(_entity);
        }
        else
        {
            _scene.AddAt(_index, _entity);
        }
    }

    public override void Redo()
    {
        if (_added)
        {
            _scene.AddAt(_index, _entity);
        }
        else
        {
            _scene.RemoveEntry(_entity);
        }
    }
}
