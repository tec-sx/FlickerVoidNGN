using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Scenes;
using Straylight.Extensions.Props;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Props;

/// <summary>
/// Lets loose props fall in the scene being edited, for some seconds of its own physics at once, and writes the places they come to
/// rest at as one undo step, so that each starts there asleep. Whatever else moved meanwhile goes back.
/// </summary>
internal static class PropSettler
{
    private const int MostSteps = 300;
    private const int LeastSteps = 10;

    // In metres and as the cosine of half an angle: less is where it was.
    private const float Moved = 0.0005f;
    private const float Turned = 0.99999f;

    /// <summary>How many of the props moved: of those chosen, or of all the scene's when nothing is.</summary>
    public static int Settle(EditorScene scene, IReadOnlyList<Entity> chosen)
    {
        PropsExtension? extension;
        if (!scene.Game.Modules.TryGet(out extension))
        {
            return 0;
        }

        PropTable props = extension!.Props;
        PhysicsManager physics = scene.Game.Physics;
        List<Entity> falling = new List<Entity>();
        List<Entity> others = new List<Entity>();
        List<Transform> were = new List<Transform>();
        IReadOnlyList<Entity> entities = scene.Entities;
        for (int i = 0; i < entities.Count; i++)
        {
            Straylight.Framework.Entities.Entity placed = Find(scene, entities[i]);
            if (placed.IsNone || !physics.HasBody(placed) || physics.GetKind(placed) != BodyKindType.Dynamic)
            {
                continue;
            }

            bool isChosen = chosen.Count == 0 || Contains(chosen, entities[i]);
            if (props.Has(placed) && isChosen)
            {
                falling.Add(entities[i]);
                physics.Wake(placed);
            }
            else
            {
                others.Add(entities[i]);
                Transform was = scene.GetWorldTransform(entities[i]);
                were.Add(was);
            }
        }

        Run(scene, falling);
        int moved = Write(scene, falling);
        for (int i = 0; i < others.Count; i++)
        {
            Straylight.Framework.Entities.Entity placed = Find(scene, others[i]);
            physics.SetPlace(placed, were[i].Position, were[i].Rotation);
        }

        return moved;
    }

    // Until all lie still, or long enough.
    private static void Run(EditorScene scene, List<Entity> falling)
    {
        PhysicsManager physics = scene.Game.Physics;
        for (int step = 0; step < MostSteps && falling.Count > 0; step++)
        {
            physics.Step(PhysicsManager.StepSeconds);
            bool isAwake = step < LeastSteps;
            for (int i = 0; i < falling.Count && !isAwake; i++)
            {
                Straylight.Framework.Entities.Entity placed = Find(scene, falling[i]);
                isAwake = physics.IsAwake(placed);
            }

            if (!isAwake)
            {
                return;
            }
        }
    }

    private static int Write(EditorScene scene, List<Entity> falling)
    {
        int moved = 0;
        scene.History.BeginGroup("Settle props");
        for (int i = 0; i < falling.Count; i++)
        {
            Straylight.Framework.Entities.Entity placed = Find(scene, falling[i]);
            Vector3 position;
            Quaternion rotation;
            scene.Game.Physics.GetDrawnPlace(placed, out position, out rotation);
            Transform world = scene.GetWorldTransform(falling[i]);
            bool isMoved = Vector3.Distance(position, world.Position) > Moved;
            float same = Quaternion.Dot(rotation, world.Rotation);
            isMoved |= System.MathF.Abs(same) < Turned;
            if (isMoved)
            {
                moved++;
                world.Position = position;
                world.Rotation = rotation;
                scene.SetWorldTransform(falling[i], in world);
            }

            // Asleep again where it lies.
            scene.Game.Physics.SetPlace(placed, position, rotation);
        }

        scene.History.EndGroup();
        return moved;
    }

    private static Straylight.Framework.Entities.Entity Find(EditorScene scene, Entity entity)
    {
        EntityId id;
        if (!EntityId.TryParse(entity.Id, out id))
        {
            return Straylight.Framework.Entities.Entity.None;
        }

        return scene.Game.Names.Find(id);
    }

    private static bool Contains(IReadOnlyList<Entity> chosen, Entity entity)
    {
        for (int i = 0; i < chosen.Count; i++)
        {
            if (chosen[i] == entity)
            {
                return true;
            }
        }

        return false;
    }
}
