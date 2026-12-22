using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Interface.UI.Controls;
using Straylight.Framework.Presentation.Direction.Moods;
using Straylight.Framework.Presentation.Graphics.Views;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Interface.UI.Stages;

/// <summary>
/// A small scene shown in the interface, such as the protagonist in a menu or an item turned to be looked at: its scene loaded apart
/// from the game's, its looks, lights and volumes on a layer of its own, its actors playing by real seconds. While a
/// <see cref="StageView"/> shows it, a view of its own draws it through its camera at the stage view's size in the frame, and the
/// interface lays the picture over its own at the stage view's place, clear where the stage holds nothing; hidden, its entities are
/// held still and nothing of it is drawn. Its turntables turn it by real seconds and as the pointer drags across its view.
/// </summary>
public sealed class Stage
{
    public readonly Scene Scene;
    public readonly int Layer;

    /// <summary>The camera of its scene it is seen through; none without presentation.</summary>
    public readonly Entity Camera;

    /// <summary>The mood its view draws with: its description's mood as a layer and its camera's lens; null without presentation.</summary>
    public readonly MoodDirector? Mood;

    /// <summary>The stage view showing it, set by the view.</summary>
    internal StageView? Viewer;

    /// <summary>The entities the game held still before the stage was hidden, which showing it leaves still.</summary>
    internal readonly List<Entity> HeldStill = new List<Entity>();

    /// <summary>Set the frame after it was shown: its actors were posed once, so its view draws.</summary>
    internal bool Ready;

    /// <summary>Frames its stage view stood at the size it has.</summary>
    internal int StillFrames;

    internal RenderView? DrawnBy;
    internal bool Destroyed;

    private readonly StageList _owner;
    private readonly Entity[] _turntables;
    private bool _shown;
    private int _x;
    private int _y;
    private int _width;
    private int _height;

    internal Stage(StageList owner, Scene scene, int layer, Entity camera, MoodDirector? mood, Entity[] turntables)
    {
        _owner = owner;
        Scene = scene;
        Layer = layer;
        Camera = camera;
        Mood = mood;
        _turntables = turntables;
    }

    /// <summary>The view drawing it, made at its stage view's size the first time it is shown; null until then or without drawing.</summary>
    public RenderView? View
    {
        get
        {
            return DrawnBy;
        }
    }

    /// <summary>Whether a stage view on screen shows it, as the interface was last laid out.</summary>
    public bool IsShown
    {
        get
        {
            return _shown;
        }
    }

    /// <summary>Where it is drawn, in pixels from the screen's top left, as its stage view was last seen.</summary>
    public int X
    {
        get
        {
            return _x;
        }
    }

    public int Y
    {
        get
        {
            return _y;
        }
    }

    public int Width
    {
        get
        {
            return _width;
        }
    }

    public int Height
    {
        get
        {
            return _height;
        }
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
    public void Drag(float units)
    {
        ComponentTable<Turntable> turntables = _owner.Turntables;
        for (int i = 0; i < _turntables.Length; i++)
        {
            Entity entity = _turntables[i];
            if (turntables.Has(entity))
            {
                float degrees = turntables.Get(entity).DragSpeed * units;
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

    internal void Place(int x, int y, int width, int height)
    {
        _x = x;
        _y = y;
        StillFrames++;
        if (width != _width || height != _height)
        {
            StillFrames = 0;
        }

        _width = width;
        _height = height;
    }

    internal void SetShown(bool shown)
    {
        _shown = shown;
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
