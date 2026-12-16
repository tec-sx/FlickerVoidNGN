using System.Numerics;

using Straylight.Editor.Assets.Characters;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Characters;
using Straylight.Editor.Core.Overlays;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Editor.Core.Tests.Characters;

/// <summary>
/// A small standing body (pelvis, spine, head, a hand and both feet, a metre and a half tall) drawn by a <see cref="CharacterOverlay"/>
/// seen from in front.
/// </summary>
internal sealed class CharacterOverlayTestsBuilder
{
    private static readonly string[] Names = ["pelvis", "spine", "head", "hand_r", "foot_l", "foot_r"];
    private static readonly int[] Parents = [-1, 0, 1, 1, 0, 0];
    private static readonly Vector3[] Places = [new(0, 0.9f, 0), new(0, 0.4f, 0), new(0, 0.3f, 0), new(-0.4f, 0, 0), new(0.1f, -0.85f, 0), new(-0.1f, -0.85f, 0)];

    public CharacterOverlay Overlay { get; } = new();

    public CharacterFile File { get; } = new();

    public Transform Place { get; set; } = Transform.Identity;

    public CharacterFeetPlanted Planted { get; set; }

    public Skeleton Skeleton { get; } = Skeleton.FromRig(Names, Parents, [.. Places.Select(static place => new JointTransform(Quaternion.Identity, place, Vector3.One))]);

    public OverlayBuilder Draw()
    {
        EditorCamera camera = new();
        camera.LookAt(new Vector3(0, 1, 0), 0, 0, 4);
        OverlayBuilder overlay = new();
        overlay.Begin(camera, 480);
        Overlay.Draw(overlay, File, Skeleton, Skeleton.ModelRestPose, Place, Planted);
        return overlay;
    }
}
