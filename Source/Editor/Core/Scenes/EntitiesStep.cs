using Straylight.Editor.Core.Undo;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Scenes;

/// <summary>An entity added to the scene or taken out, kept whole with its place in the file's order; <see cref="Redo"/> does it the first time too.</summary>
internal sealed class EntitiesStep : UndoStep
{
    private readonly EditorScene _scene;
    private readonly Entity _entity;
    private readonly int _index;
    private readonly bool _added;
    private readonly bool _isLive;
    private bool _isShown;

    public EntitiesStep(string name, EditorScene scene, Entity entity, int index, bool added, bool isLive)
        : base(name)
    {
        _scene = scene;
        _entity = entity;
        _index = index;
        _added = added;
        _isLive = isLive;
    }

    public override bool IsShown
    {
        get { return _isShown; }
    }

    public override bool ShowsItself
    {
        get { return _isShown; }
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
        Apply(!_added);
    }

    public override void Redo()
    {
        Apply(_added);
    }

    private void Apply(bool isIn)
    {
        if (isIn)
        {
            _isShown = _scene.AddAt(_index, _entity, _isLive);
        }
        else
        {
            _isShown = _scene.RemoveEntry(_entity, _isLive);
        }
    }
}
