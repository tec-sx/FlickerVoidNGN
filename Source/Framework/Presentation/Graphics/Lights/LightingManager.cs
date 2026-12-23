using System;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Graphics.Volumes;

namespace Straylight.Framework.Graphics.Lights;

/// <summary>
/// What lights the world and clouds its air: the lights entities carry, the indoor boxes and the fog, kept in the layers' render
/// scenes. It needs no graphics device, so a game that draws nothing keeps them all the same and whoever asks how light a place is
/// gets the answer the picture would show; the Render Manager draws from it. Pattern: Facade.
/// </summary>
public sealed class LightingManager
{
    public readonly LightTable Lights;
    public readonly IndoorTable Indoors;
    public readonly FogTable Fog;

    internal readonly LayerScenes Scenes = new LayerScenes();

    private readonly EntityManager _entities;
    private readonly TransformManager _transforms;

    /// <summary>The kinds are declared with it; <paramref name="pictures"/> reads the spot lights' cookies, null for a game that draws nothing.</summary>
    public LightingManager(EntityManager entities, TransformManager transforms, ComponentKinds kinds, VolumeShapes volumes, ResourceManager? pictures)
    {
        _entities = entities;
        _transforms = transforms;
        Lights = new LightTable(transforms, entities, Scenes);
        Indoors = new IndoorTable(transforms, entities, Scenes);
        Fog = new FogTable(transforms, entities, Scenes);
        kinds.Register(new LightKind(Lights, pictures, false));
        kinds.Register(new LightKind(Lights, pictures, true));
        kinds.Register(new VolumeKind(Fog, volumes, pictures, VolumeKind.Fog));
        kinds.Register(new VolumeKind(Indoors, volumes, pictures, VolumeKind.Indoor));
    }

    /// <summary>The layer's render scene, as the tables keep it; made when first asked for.</summary>
    public RenderScene GetScene(int layer)
    {
        return Scenes.Get(layer);
    }

    /// <summary>Moves the entity's light, indoor box and fog to the layer, whether or not anything is drawn.</summary>
    public void SetLayer(Entity entity, int layer)
    {
        if (Lights.Has(entity))
        {
            Lights.SetLayer(entity, layer);
        }

        MoveVolume(Fog, entity, layer);
        MoveVolume(Indoors, entity, layer);
    }

    /// <summary>Writes what turned active or inactive and what moved, once a frame, where no Render Manager does it as it draws.</summary>
    public void Update()
    {
        ReadOnlySpan<Entity> changed = _entities.ActiveChanged;
        for (int i = 0; i < changed.Length; i++)
        {
            Entity entity = changed[i];
            if (_entities.IsAlive(entity))
            {
                bool active = _entities.IsActive(entity);
                SetActive(entity, active);
            }
        }

        WriteMoved(_transforms.Moved);
        WriteMoved(_transforms.Moving);
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        Lights.RemoveDestroyed(destroyed);
        Fog.RemoveDestroyed(destroyed);
        Indoors.RemoveDestroyed(destroyed);
    }

    internal static void MoveVolume(VolumeTable volumes, Entity entity, int layer)
    {
        if (volumes.Has(entity))
        {
            volumes.SetLayer(entity, layer);
        }
    }

    internal void SetActive(Entity entity, bool active)
    {
        Lights.SetActive(entity, active);
        Fog.SetActive(entity, active);
        Indoors.SetActive(entity, active);
    }

    internal int WriteMoved(ReadOnlySpan<Entity> moved)
    {
        int written = Lights.WriteMoved(moved);
        written += Fog.WriteMoved(moved);
        written += Indoors.WriteMoved(moved);
        return written;
    }
}
