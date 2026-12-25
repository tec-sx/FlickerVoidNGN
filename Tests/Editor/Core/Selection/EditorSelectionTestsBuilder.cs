using System.Collections.Generic;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Selection;
using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Tests.Selection;

/// <summary>A selection with entities to select and the picks handed to a waiting field.</summary>
internal sealed class EditorSelectionTestsBuilder
{
    public readonly EditorSelection Selection = new EditorSelection();

    public readonly List<SceneEntity?> Picked = new List<SceneEntity?>();

    public SceneEntity Make(string name)
    {
        JsonObject entry = new JsonObject();
        entry["name"] = name;
        return new SceneEntity(entry);
    }

    public void Take(SceneEntity? entity)
    {
        Picked.Add(entity);
    }
}
