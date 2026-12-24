using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics.Samplers;
using Straylight.Framework.Direction.Moods;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Painting.Shapes;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.UI.Stages;

/// <summary>
/// A small scene shown in the interface, such as the protagonist in a menu or an item turned to be looked at: its scene loaded apart
/// from the game's, its looks, lights and volumes on a layer of its own, its actors playing by real seconds. While a Stage of a view
/// shows it, a view of its own draws it through its camera as large as it is seen, clear where the stage holds nothing; hidden, its
/// entities are held still and nothing of it is drawn. Its turntables turn it by real seconds and as the pointer drags it.
/// </summary>
public sealed class Stage : StagePicture
{
    public readonly Scene Scene;
    public readonly int Layer;

    /// <summary>The camera of its scene it is seen through; none without presentation.</summary>
    public readonly Entity Camera;

    /// <summary>The mood its view draws with: its description's mood as a layer and its camera's lens; null without presentation.</summary>
    public readonly MoodDirector? Mood;

    /// <summary>The entities the game held still before the stage was hidden, which showing it leaves still.</summary>
    internal readonly List<Entity> HeldStill = new List<Entity>();

    /// <summary>Set the frame after it was shown: its actors were posed once, so its view draws.</summary>
    internal bool Ready;

    /// <summary>Whether an interface's view shows it, and how large, in pixels.</summary>
    internal bool IsAsked;
    internal int Width;
    internal int Height;

    /// <summary>Frames it was asked for at the size it has.</summary>
    internal int StillFrames;

    internal bool IsAwake;

    internal RenderView? DrawnBy;

    private readonly StageList _owner;
    private readonly Entity[] _turntables;

    internal Stage(StageList owner, Scene scene, int layer, Entity camera, MoodDirector? mood, Entity[] turntables)
    {
        _owner = owner;
        Scene = scene;
        Layer = layer;
        Camera = camera;
        Mood = mood;
        _turntables = turntables;
    }

    /// <summary>The view drawing it, made as large as it is seen the first time it is shown; null until then or without drawing.</summary>
    public RenderView? View
    {
        get
        {
            return DrawnBy;
        }
    }

    /// <summary>Whether it is on the screen, so its scene plays and is drawn.</summary>
    public bool IsShown
    {
        get
        {
            return IsAwake;
        }
    }

    public override bool Find(out PaintPicture picture)
    {
        picture = default;
        if (DrawnBy is null || !DrawnBy.Enabled)
        {
            return false;
        }

        picture = new PaintPicture(DrawnBy.Target!, _owner.Sampler!);
        picture.IsPremultiplied = true;
        return true;
    }

    public override void Show(int width, int height)
    {
        IsAsked = true;
        StillFrames++;
        if (width != Width || height != Height)
        {
            StillFrames = 0;
        }

        Width = width;
        Height = height;
    }

    public override void Hide()
    {
        IsAsked = false;
    }

    /// <summary>Turns every turntable by the degrees about the world's up axis, as a stick held to a side does.</summary>
    public void Turn(float degrees)
    {
        ComponentTable<Turntable> turntables = _owner.Turntables;
        for (int i = 0; i < _turntables.Length; i++)
        {
            Entity entity = _turntables[i];
            if (turntables.Has(entity))
            {
                _owner.Rotate(entity, degrees);
            }
        }
    }

    /// <summary>Turns each turntable by its drag speed for the units of the layout the pointer moved to the right.</summary>
    public override void Drag(Vector2 way)
    {
        ComponentTable<Turntable> turntables = _owner.Turntables;
        for (int i = 0; i < _turntables.Length; i++)
        {
            Entity entity = _turntables[i];
            if (turntables.Has(entity))
            {
                float degrees = turntables.Get(entity).DragSpeed * way.X;
                _owner.Rotate(entity, degrees);
            }
        }
    }

    /// <summary>Turns each turntable by its speed for the seconds.</summary>
    internal void Spin(float seconds)
    {
        ComponentTable<Turntable> turntables = _owner.Turntables;
        for (int i = 0; i < _turntables.Length; i++)
        {
            Entity entity = _turntables[i];
            if (!turntables.Has(entity))
            {
                continue;
            }

            float speed = turntables.Get(entity).Speed;
            if (speed != 0)
            {
                _owner.Rotate(entity, speed * seconds);
            }
        }
    }

    /// <summary>The rotation followed by a turn about the world's up axis, so a tilted model keeps its tilt.</summary>
    internal static Quaternion TurnAboutUp(Quaternion rotation, float degrees)
    {
        float radians = float.DegreesToRadians(degrees);
        Quaternion yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, radians);
        Quaternion turned = Quaternion.Concatenate(rotation, yaw);
        return Quaternion.Normalize(turned);
    }
}
