using Straylight.Engine.Graphics.Rendering;

namespace Straylight.Framework.UI.Drawing;

/// <summary>Draws the screens in the world for a view that shows them while the main one is off.</summary>
internal sealed class ScreensPass : IRenderPass
{
    private readonly UIPass _pass;

    public ScreensPass(UIPass pass)
    {
        _pass = pass;
    }

    public string Name
    {
        get
        {
            return "World screens";
        }
    }

    public void Prepare(RenderContext context)
    {
        _pass.DrawScreens(context);
    }

    public void Execute(RenderContext context)
    {
    }

    public void Dispose()
    {
    }
}
