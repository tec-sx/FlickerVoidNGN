using System.Numerics;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Overlays;
using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Editor.Core.Tests.Architect;

/// <summary>The hall of the Architect's tests with a door 1.2 m wide in the middle of its first wall, at the world's origin, seen from outside.</summary>
internal sealed class OpeningOverlayTestsBuilder
{
    public OpeningOverlayTestsBuilder()
    {
        string problem;
        Plan = ArchitectMode.ReadPlan(ArchitectModeTestsBuilderPlan(), out problem)!;
        Door = new PlanOpening(11, 5, 3);
        Door.Width = 1.2f;
        Door.HasLook = true;
        Door.Frame = 0.06f;
        Door.Door = new PlanDoor();
        Plan.Storeys[0].Openings.Add(Door);
        Camera.LookAt(new Vector3(3, 1, 0), 0, -0.3f, 8);
    }

    public BuildingPlan Plan { get; }

    public PlanOpening Door { get; }

    public EditorCamera Camera { get; } = new EditorCamera();

    public OpeningOverlay Overlay { get; } = new OpeningOverlay();

    public OverlayBuilder Builder { get; } = new OverlayBuilder();

    public bool Begin()
    {
        return Overlay.Begin(Plan, Plan.Storeys[0], Door, Door.Wall, Door.Along, Matrix4x4.Identity);
    }

    private static string ArchitectModeTestsBuilderPlan()
    {
        string entry = ArchitectModeTestsBuilder.Building;
        int start = entry.IndexOf("\"building\": ", System.StringComparison.Ordinal) + 12;
        string plan = entry.Substring(start, entry.Length - start - 2);
        return plan;
    }
}
