using Straylight.Editor.Core.Viewports;

namespace Straylight.Editor.Core.Landscape;

/// <summary>A tool of the Landscape mode, over the scene's ground, its water and its plants.</summary>
public abstract class LandscapeTool : ModeTool
{
    public sealed override string? FindProblem(ToolMode mode)
    {
        return FindProblem((LandscapeMode)mode);
    }

    /// <inheritdoc cref="ModeTool.FindProblem"/>
    public virtual string? FindProblem(LandscapeMode mode)
    {
        return null;
    }

    public sealed override void Chosen(ToolMode mode)
    {
        Chosen((LandscapeMode)mode);
    }

    public virtual void Chosen(LandscapeMode mode)
    {
    }
}
