using System.Text.Json.Nodes;

using Straylight.Editor.Core.Undo;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Scenes;

/// <summary>An entity's entry changed: the whole entry before and after, put back in place so the entity stays the same object.</summary>
internal sealed class EntryStep : UndoStep
{
    private readonly EditorScene _scene;
    private readonly Entity _entity;
    private readonly JsonObject _before;
    private JsonObject _after;
    private bool _shown;

    public EntryStep(string name, EditorScene scene, Entity entity, JsonObject before, JsonObject after, bool shown)
        : base(name)
    {
        _scene = scene;
        _entity = entity;
        _before = before;
        _after = after;
        _shown = shown;
    }

    /// <summary>Whether the game showed the edit at once, as a drag; the steps merged into it must all have been.</summary>
    public override bool IsShown
    {
        get { return _shown; }
    }

    public override long Size
    {
        get
        {
            string before = _before.ToJsonString();
            string after = _after.ToJsonString();
            return (before.Length + after.Length) * sizeof(char);
        }
    }

    public override void Undo()
    {
        _scene.ApplyEntry(_entity, _before);
    }

    public override void Redo()
    {
        _scene.ApplyEntry(_entity, _after);
    }

    /// <summary>Takes in a later change of the same entity in the same group, such as each move of a drag.</summary>
    public override bool TryMerge(UndoStep next)
    {
        EntryStep? step = next as EntryStep;
        if (step is null || !ReferenceEquals(step._entity, _entity))
        {
            return false;
        }

        _after = step._after;
        _shown = _shown && step._shown;
        return true;
    }
}
