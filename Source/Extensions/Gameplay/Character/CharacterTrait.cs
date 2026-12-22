using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Extensions.Gameplay.Character.Styles;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Traits;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Gameplay.Physics.Layers;

namespace Straylight.Extensions.Gameplay.Character;

/// <summary>
/// What a character has that any animated thing has not: feet standing on the ground and a way of walking. It reads a character
/// file's <c>feet</c> and <c>style</c> blocks, finds the legs on the body (<see cref="CharacterRigging"/>), keeps each animator's
/// ground and feet (<see cref="FeetState"/>) and, before a node that reads the ground poses an animator, casts a ray down under
/// each foot from where it was last posed (or rests) at the still and moving bodies.
/// </summary>
public sealed class CharacterTrait : ActorTrait
{
    public const string TraitName = "character";

    /// <summary>A character's file: an actor file with the trait's blocks, which the animation reads as it reads any actor file.</summary>
    public const string Extension = ".slcharacter";

    /// <summary>How far above and below a foot's floor its ray looks for the ground, in metres.</summary>
    private const float GroundReach = 0.6f;

    private static readonly LayerMask GroundLayers = LayerMask.Of(PhysicsLayerType.Static).With(PhysicsLayerType.Moving);

    private readonly PhysicsManager? _physics;

    /// <summary>
    /// Where the feet's distances are measured from, in the world: the camera of the picture shown last frame while
    /// <see cref="ViewFromPicture"/> holds and the game has direction, else where the game puts it.
    /// </summary>
    public Vector3 Viewpoint;

    /// <summary>
    /// The way the picture looks from there. A character is as far as the nearer of the camera and the place where the picture's middle
    /// meets the level the character stands on, so an orthographic camera far back still counts who is in its picture as near.
    /// </summary>
    public Vector3 ViewDirection;

    /// <summary>Whether the extension moves <see cref="Viewpoint"/> and <see cref="ViewDirection"/> to the picture shown each frame; true until the game says otherwise.</summary>
    public bool ViewFromPicture = true;

    /// <summary>A trait finding the ground in <paramref name="physics"/>; with none, the ground is left as the game sets it.</summary>
    public CharacterTrait(PhysicsManager? physics)
        : base(TraitName, Extension)
    {
        _physics = physics;
    }

    public override object? Read(JsonElement data, AnimationReader reader)
    {
        CharacterBlocks blocks = new CharacterBlocks();
        blocks.Read(data, reader);
        if (blocks.Feet is null && blocks.Style is null)
        {
            return null;
        }

        return blocks;
    }

    public override object? Build(object part, ActorRig rig)
    {
        CharacterBlocks blocks = (CharacterBlocks)part;
        RigFeet? feet = null;
        if (blocks.Feet is not null)
        {
            feet = BuildFeet(blocks.Feet, rig);
        }

        LocomotionStyle style;
        if (blocks.Style is not null)
        {
            style = blocks.Style.Resolve();
        }
        else
        {
            style = new LocomotionStyle();
        }

        return new CharacterRigging(feet, style);
    }

    /// <summary>Each animator of a body with feet keeps where they stand; one without keeps nothing.</summary>
    public override object? Create(object rig)
    {
        CharacterRigging rigging = (CharacterRigging)rig;
        if (rigging.Feet is null)
        {
            return null;
        }

        return new FeetState();
    }

    public override void Prepare(PoseGraphInstance instance, object rig, object? state)
    {
        CharacterRigging rigging = (CharacterRigging)rig;
        RigFeet? feet = rigging.Feet;
        FeetState? found = state as FeetState;
        if (feet is null || found is null)
        {
            return;
        }

        found.Off = false;
        if (feet.Distance > 0)
        {
            Vector3 place = instance.Inputs.Place.Translation;
            float distance = GetViewDistanceSquared(place);
            found.Off = distance > feet.Distance * feet.Distance;
        }

        if (_physics is null || found.Off)
        {
            return;
        }

        ProceduralInputs inputs = instance.Inputs;
        ReadOnlySpan<JointTransform> rest = instance.Graph.Body.Skeleton.ModelRestPose;
        for (int foot = 0; foot < feet.Count; foot++)
        {
            RigLimb leg = feet.GetLeg(foot);
            Vector3 at = rest[leg.End].Translation;
            if (found.HasFeet)
            {
                at = found.Feet[foot];
            }

            Vector3 floor = new Vector3(at.X, feet.Floor, at.Z);
            Vector3 under = inputs.ToWorld(floor);
            Vector3 origin = under + (Vector3.UnitY * GroundReach);
            Ray ray = new Ray(origin, -Vector3.UnitY);
            RayHit hit;
            if (!_physics.Raycast(in ray, GroundReach * 2, GroundLayers, out hit))
            {
                found.Ground[foot] = default;
                continue;
            }

            Vector3 local = inputs.ToSkeleton(hit.Point);
            Vector3 facing = inputs.DirectionToSkeleton(hit.Normal);
            Vector3 up = Vector3.Normalize(facing);
            found.Ground[foot] = new GroundHit(true, local, up);
        }
    }

    /// <summary>What the trait found on the rig's body; null when its file has neither feet nor a style.</summary>
    public CharacterRigging? FindRigging(ActorRig rig)
    {
        return rig.GetTrait(Slot) as CharacterRigging;
    }

    /// <summary>Where the animator's feet stand; null for an animator without feet.</summary>
    public FeetState? FindFeet(ProceduralInputs inputs)
    {
        return inputs.GetTrait(Slot) as FeetState;
    }

    private float GetViewDistanceSquared(Vector3 place)
    {
        float distance = Vector3.DistanceSquared(place, Viewpoint);
        float along = (place.Y - Viewpoint.Y) / ViewDirection.Y;
        if (along > 0 && float.IsFinite(along))
        {
            Vector3 looked = Viewpoint + (ViewDirection * along);
            distance = MathF.Min(distance, Vector3.DistanceSquared(place, looked));
        }

        return distance;
    }

    /// <summary>The legs of the file's feet found among the rig's limbs, with a four-legged character's forelegs; null when it names none or the rig lacks them.</summary>
    private static RigFeet? BuildFeet(CharacterFeet feet, ActorRig rig)
    {
        if (feet.Left.Length == 0 || feet.Right.Length == 0)
        {
            return null;
        }

        IReadOnlyDictionary<string, RigLimb> limbs = rig.Limbs;
        RigLimb? left;
        RigLimb? right;
        if (!limbs.TryGetValue(feet.Left, out left) || !limbs.TryGetValue(feet.Right, out right))
        {
            rig.AddProblem("Feet: no limb " + feet.Left + " or " + feet.Right + ".");
            return null;
        }

        if (left == right)
        {
            rig.AddProblem("Feet: left and right are the one limb " + feet.Left + ".");
            return null;
        }

        Skeleton skeleton = rig.Body.Skeleton;
        int pelvis = FindCommonAncestor(skeleton, left.Root, right.Root);
        RigFeet legs = new RigFeet(left, right, pelvis, feet.Lock, feet.Align, feet.Pelvis);
        legs.Floor = feet.Floor;
        legs.Distance = feet.Distance;
        if (feet.FrontLeft.Length == 0 || feet.FrontRight.Length == 0)
        {
            return legs;
        }

        RigLimb? frontLeft;
        RigLimb? frontRight;
        if (!limbs.TryGetValue(feet.FrontLeft, out frontLeft) || !limbs.TryGetValue(feet.FrontRight, out frontRight))
        {
            rig.AddProblem("Feet: no limb " + feet.FrontLeft + " or " + feet.FrontRight + ".");
            return legs;
        }

        if (frontLeft == frontRight || frontLeft == left || frontLeft == right || frontRight == left || frontRight == right)
        {
            rig.AddProblem("Feet: a foreleg is one of the other legs, so the character stands on two.");
            return legs;
        }

        legs.FrontLeft = frontLeft;
        legs.FrontRight = frontRight;
        legs.Chest = FindCommonAncestor(skeleton, frontLeft.Root, frontRight.Root);
        return legs;
    }

    private static int FindCommonAncestor(Skeleton skeleton, int first, int second)
    {
        ReadOnlySpan<int> parents = skeleton.Parents;
        HashSet<int> above = new HashSet<int>();
        int joint = first;
        while (joint >= 0)
        {
            above.Add(joint);
            joint = parents[joint];
        }

        joint = second;
        while (joint >= 0 && !above.Contains(joint))
        {
            joint = parents[joint];
        }

        return joint;
    }
}
