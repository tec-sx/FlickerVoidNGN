using System;

namespace Straylight.Engine.Managers.Graphics.Rendering;

/// <summary>A pass that comes from above the Engine, such as the editor's grid, drawn after the built-in passes: the one place the renderer calls something it does not know.</summary>
public interface IRenderPass : IDisposable
{
    string Name { get; }

    /// <summary>Works out what it needs before the frame's data is written.</summary>
    void Prepare(RenderContext context);

    /// <summary>Records its commands after the built-in passes.</summary>
    void Execute(RenderContext context);
}
