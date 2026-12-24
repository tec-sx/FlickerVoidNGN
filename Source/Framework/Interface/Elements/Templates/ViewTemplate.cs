using System.Collections.Generic;

namespace Straylight.Framework.Elements.Templates;

/// <summary>A view's file made ready: its elements in the order written, components put in, and the models they read.</summary>
public sealed class ViewTemplate
{
    /// <summary>The file, such as <c>Pages/Items.slview</c>.</summary>
    public readonly string Path;

    /// <summary>The kind of model it shows, or null when its file names none.</summary>
    public readonly string? Model;

    public readonly List<TemplateNode> Nodes = new List<TemplateNode>();
    public readonly List<TemplateScope> Scopes = new List<TemplateScope>();

    /// <summary>Every file it was made from, so a change to one is known to be a change to it.</summary>
    public readonly List<string> Files = new List<string>();

    internal ViewTemplate(string path, string? model)
    {
        Path = path;
        Model = model;
    }
}
