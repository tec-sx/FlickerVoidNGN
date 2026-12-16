using Straylight.Framework.Rules;
using Straylight.Editor.Core.Setups.Files;
using System.Numerics;

using Straylight.Editor.Core.Setups.Live;
using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Editor.Core.Tests.Setups.Timelines;

/// <summary>
/// A level with the protagonist and the innkeeper playing the setup, the cellar door with its handle, the ale and the cellar key,
/// and the Coaching Inn's front door; it shows the characters among the stand-ins as figures with two joints and two limbs, and keeps
/// what it was asked.
/// </summary>
internal sealed class FakeTimelinePreview : ITimelinePreview
{
    private static readonly (TimelineChoice Choice, string Kind)[] Targets =
    [
        (TimelineChoice.Of("Ale"), "Interactable.Pickup"),
        (TimelineChoice.Of("Cellar Door"), "Interactable.Door"),
        (TimelineChoice.Of("Cellar Key"), "Interactable.Pickup"),
        (TimelineChoice.Of("Coaching Inn", "storey.0.door.4"), "Interactable.Door"),
    ];

    private static readonly string[] Characters = ["Innkeeper", "Protagonist"];

    public List<TimelinePreviewRequest> Requests { get; } = [];

    public int Closes { get; private set; }

    /// <summary>How far the stance stands the player from what it reaches, and how short its limb falls, in each shot.</summary>
    public (float Stands, float Short) Stance { get; set; } = (0.7f, 0);

    /// <summary>Whether what the timeline is played toward is used from both sides, so the shots offer the other.</summary>
    public bool TwoSided { get; set; }

    public IReadOnlyList<TimelineChoice> FindChoices(string setup, TimelineBinding binding)
    {
        switch (binding.Source)
        {
            case TimelineBindingSource.Player:
                return [TimelineChoice.Of("Protagonist")];
            case TimelineBindingSource.Target:
                return [.. Targets.Where(target => binding.Accepts.IsNone || target.Kind.StartsWith(SetupTags.Name(binding.Accepts), StringComparison.Ordinal)).Select(static target => target.Choice)];
            default:
                return binding.Entity.Length > 0 ? [TimelineChoice.Of(binding.Entity)] : [];
        }
    }

    public IReadOnlyList<string> FindPlaces(TimelineChoice entity) => entity.Entity == "Cellar Door" ? ["Handle"] : [];

    public TimelineShot? Show(TimelinePreviewRequest request)
    {
        Requests.Add(request);
        List<ShotFigure> figures = [];
        foreach ((string binding, TimelineChoice choice) in request.Entities)
        {
            if (Characters.Contains(choice.Entity))
            {
                LivePose pose = new([Vector3.Zero, Vector3.UnitY], [-1, 0]);
                figures.Add(new ShotFigure(binding, choice.Entity, pose, false, Vector3.UnitZ, ["hand_r", "head"]) { Limbs = ["Arm.Left", "Arm.Right"] });
            }
        }

        return new TimelineShot(figures, [], [], [], Vector3.Zero, 1.5f) { Stands = Stance.Stands, Short = Stance.Short, HasOtherSide = TwoSided };
    }

    public void Close() => Closes++;
}
