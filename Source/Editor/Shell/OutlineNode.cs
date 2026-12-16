using System.Collections.Generic;

using Straylight.Editor.Scenes;

namespace Straylight.Editor.Shell;

/// <summary>An entity's row in the scene's outline, with the rows of the entities under it.</summary>
public sealed class OutlineNode : Bindable
{
    public readonly SceneEntity Entity;

    private readonly List<OutlineNode> _children = new List<OutlineNode>();
    private string _name;

    public OutlineNode(SceneEntity entity)
    {
        Entity = entity;
        _name = entity.Name;
    }

    public string Name
    {
        get { return _name; }
    }

    public List<OutlineNode> Children
    {
        get { return _children; }
    }

    /// <summary>Reads the name again after it was changed.</summary>
    public void Refresh()
    {
        _name = Entity.Name;
        Raise(nameof(Name));
    }

    /// <summary>The rows of the entities under the parent, each with its own under it.</summary>
    public static List<OutlineNode> Build(SceneDocument document, string parentId)
    {
        List<OutlineNode> nodes = new List<OutlineNode>();
        List<SceneEntity> children = document.GetChildren(parentId);
        for (int index = 0; index < children.Count; index++)
        {
            SceneEntity child = children[index];
            OutlineNode node = new OutlineNode(child);
            if (child.Id.Length > 0)
            {
                List<OutlineNode> under = Build(document, child.Id);
                node._children.AddRange(under);
            }

            nodes.Add(node);
        }

        return nodes;
    }
}
