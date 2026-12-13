using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Rendering;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering;

/// <summary>A pass from above the Engine that records nothing but a GPU timer of its own, and counts its frames.</summary>
internal sealed class TimedTestPass : IRenderPass
{
    public const string Inner = "Grid lines";

    public int Executed;

    public string Name
    {
        get { return "Grid"; }
    }

    public void Prepare(RenderContext context)
    {
    }

    public void Execute(RenderContext context)
    {
        CommandList commands = context.Commands;
        commands.BeginTimer(Inner);
        commands.EndTimer();
        Executed++;
    }

    public void Dispose()
    {
    }
}
