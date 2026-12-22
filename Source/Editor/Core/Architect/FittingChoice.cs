using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Editor.Core.Architect;

/// <summary>A fitting a pack offers: its template's path in the content, its name and pack, and the look its <c>fitting</c> row gives an opening.</summary>
public sealed class FittingChoice
{
    public FittingChoice(string path, string name, string pack)
    {
        Path = path;
        Name = name;
        Pack = pack;
        Opening.HasLook = true;
    }

    public string Path { get; }

    public string Name { get; }

    public string Pack { get; }

    /// <summary>The opening it cuts: size, anchor, corners, frame, glass and door, copied into each opening it is placed in.</summary>
    public PlanOpening Opening { get; } = new PlanOpening(0, 0, 0);
}
