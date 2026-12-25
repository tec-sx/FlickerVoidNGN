using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Characters;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Core.Viewports;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics;

namespace Straylight.Editor.Core.Creations;

/// <summary>
/// A creation made alone in the viewport in place of the level: a scene of the editor's own that holds it at the origin and the work
/// light, drawn in the workshop's dark room. The level stays open as it was and comes back when the stage closes. What a stage shows,
/// frames and lets one take hold of is its own.
/// </summary>
public abstract class CreationStage : IViewportMode, IDisposable
{
    /// <summary>How far the work light reaches past the view's pivot.</summary>
    private const float WorkLightReach = 5;

    private static readonly EntityId LightId = new EntityId(0x5E1EC7ED00000204);

    private readonly string _scenePath;
    private readonly Func<bool> _save;

    /// <summary>A stage whose scene is shown under a path no file has, of the creation's file, its undo steps and what saves it.</summary>
    protected CreationStage(EditorScene scene, EditorCamera camera, string scenePath, string path, UndoHistory history, Func<bool> save)
    {
        Scene = scene;
        Camera = camera;
        _scenePath = scenePath;
        _save = save;
        Path = path;
        History = history;
    }

    /// <summary>The creation's file.</summary>
    public string Path { get; }

    public UndoHistory History { get; }

    /// <summary>Raised when another tool is in hand, so the rail shows it.</summary>
    public event Action? ToolsChanged;

    /// <summary>The tools the rail offers for it, top to bottom; none for a creation whose handles are always there.</summary>
    public virtual IReadOnlyList<CreationTool> Tools
    {
        get { return Array.Empty<CreationTool>(); }
    }

    /// <summary>The names shown over the view at points of the stage, as its last draw left them.</summary>
    public virtual IReadOnlyList<CharacterLabel> Labels
    {
        get { return Array.Empty<CharacterLabel>(); }
    }

    protected EditorScene Scene { get; }

    protected EditorCamera Camera { get; }

    /// <summary>The box the view frames, about the origin.</summary>
    public virtual void GetBounds(out Vector3 low, out Vector3 high)
    {
        low = new Vector3(-0.5f, 0, -0.5f);
        high = new Vector3(0.5f, 1, 0.5f);
    }

    /// <summary>Gives the game the creation's file as edited, so the stage shows it before it is saved.</summary>
    public void ShowFile(string text)
    {
        Scene.ShowFile(Path, text);
    }

    public bool Save()
    {
        return _save();
    }

    /// <summary>Takes the tool of the number in <see cref="Tools"/> in hand.</summary>
    public virtual void TakeTool(int tool)
    {
    }

    public virtual void PointerPressed(Vector2 pixel, int width, int height)
    {
    }

    public virtual void PointerMoved(Vector2 pixel, int width, int height)
    {
    }

    public virtual void PointerLeft()
    {
    }

    public virtual void PointerReleased()
    {
    }

    /// <summary>A key the viewport would else use; true when the stage took it. Escape leaves the stage unless it is taken.</summary>
    public virtual bool KeyPressed(ViewportKey key, ChordModifiers modifiers)
    {
        return false;
    }

    /// <summary>Moves the stage on by a frame of input, for what is moved by keys held down.</summary>
    public virtual void Advance(in ViewportInput input, float seconds)
    {
    }

    /// <summary>Draws the stage's marks over the creation.</summary>
    public virtual void Draw(OverlayBuilder overlay)
    {
    }

    /// <summary>Moves the work light to the view, reaching past its pivot.</summary>
    public virtual void Update()
    {
        Entity light = Scene.Game.Names.Find(LightId);
        if (light.IsNone)
        {
            return;
        }

        Transform place = Transform.Identity;
        place.Position = Camera.Position;
        Scene.Game.Transforms.SetLocal(light, in place);
        Reach(light);
    }

    public virtual void Dispose()
    {
        Scene.EndAlone();
    }

    protected void TellTools()
    {
        ToolsChanged?.Invoke();
    }

    /// <summary>Puts what the stage holds into its scene, before the work light.</summary>
    protected abstract void WriteEntities(JsonArray entities);

    /// <summary>Shows the scene as <see cref="WriteEntities"/> writes it now; the same again loads nothing.</summary>
    public void Show()
    {
        JsonArray entities = new JsonArray();
        WriteEntities(entities);
        JsonObject light = WriteLight();
        entities.Add(light);
        JsonObject scene = new JsonObject();
        scene["entities"] = entities;
        Scene.ShowAlone(_scenePath, scene.ToJsonString());
    }

    /// <summary>The light at the view that shows the creation in the workshop, a plain point light reaching past the view's pivot.</summary>
    private JsonObject WriteLight()
    {
        JsonObject light = new JsonObject();
        light["range"] = GetReach();
        JsonObject place = new JsonObject();
        Vector3 position = Camera.Position;
        place["position"] = new JsonArray(position.X, position.Y, position.Z);
        JsonObject entity = new JsonObject();
        entity["id"] = LightId.ToString();
        entity["name"] = "Work Light";
        entity["transform"] = place;
        entity["pointLight"] = light;
        return entity;
    }

    /// <summary>Gives the work light the reach the view's pivot asks, when the pivot moved.</summary>
    private void Reach(Entity entity)
    {
        RenderManager? graphics = Scene.Game.Graphics;
        if (graphics is null || !graphics.Lights.Has(entity))
        {
            return;
        }

        PointLight light = graphics.Lights.GetPoint(entity);
        float reach = GetReach();
        if (light.Range == reach)
        {
            return;
        }

        light.Range = reach;
        graphics.Lights.AddPoint(entity, in light);
    }

    private float GetReach()
    {
        return (Camera.PivotDistance * 2) + WorkLightReach;
    }
}
