using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Rendering.Debug;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Elements;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics;
using Straylight.Framework.Input;
using Straylight.Framework.Painting;
using Straylight.Framework.Physics;

namespace Straylight.Framework.UI.Screens;

/// <summary>
/// The screens in the world: entities with a view on a flat card of their own or laid on what stands there, from scene files
/// (<c>screen</c>) or made here. Each is brought up to date and drawn while the camera sees its front, and once before, so it is lit
/// and mirrored where it is not seen yet; while the main view is off, always. The pointer is on the nearest one that takes it and has
/// nothing solid before it; what is pressed there is not the world's.
/// </summary>
public sealed class WorldScreens
{
    /// <summary>The most pixels a screen's picture is wide or high.</summary>
    public const int MostPixels = 4096;

    /// <summary>Whether, while the main view is off, the first view that shows the world draws them, so one is there from its first frame.</summary>
    internal bool AreDrawnFirst;

    // How far before a screen something solid may stand and not hide it, as the case it lies in does, in metres.
    private const float Depth = 0.05f;

    private readonly ViewLibrary _library;
    private readonly EntityManager _entities;
    private readonly TransformManager _transforms;
    private readonly Pointer _pointer;
    private readonly RenderManager? _render;
    private readonly GraphicsManager? _graphics;
    private readonly Dictionary<Entity, WorldScreen> _ofEntity = new Dictionary<Entity, WorldScreen>();
    private readonly List<WorldScreen> _screens = new List<WorldScreen>();
    private TextureOverlay? _overlay;
    private WorldScreen? _over;
    private int _made;

    internal WorldScreens(ViewLibrary library, EntityManager entities, TransformManager transforms, Pointer pointer, RenderManager? render, GraphicsManager? graphics)
    {
        _library = library;
        _entities = entities;
        _transforms = transforms;
        _pointer = pointer;
        _render = render;
        _graphics = graphics;
    }

    public int Count
    {
        get
        {
            return _screens.Count;
        }
    }

    /// <summary>How many the last update brought up to date, as they were seen.</summary>
    public int Updated { get; private set; }

    /// <summary>How many the last frame drew again.</summary>
    public int Drawn { get; private set; }

    /// <summary>The screen the pointer is on, or null.</summary>
    public WorldScreen? Over
    {
        get
        {
            return _over;
        }
    }

    /// <summary>Whether the pointer is on something of a screen, so a press is the screen's and not the world's.</summary>
    public bool IsPointerOver
    {
        get
        {
            return _over != null && _over.Views.IsPointerOver;
        }
    }

    /// <summary>
    /// A screen on an entity with a transform, in place of any it had. Throws an <see cref="ArgumentException"/> for one of no size or
    /// of too many pixels, and a <see cref="Services.Resources.ResourceException"/> for a material that can't be read.
    /// </summary>
    public WorldScreen Add(Entity entity, in ScreenDescription description)
    {
        Vector2 pixels = description.Size * description.Density;
        if (!(pixels.X >= 1 && pixels.Y >= 1))
        {
            throw new ArgumentException("A screen has a width and a height, both more than 0.");
        }

        if (pixels.X > MostPixels || pixels.Y > MostPixels)
        {
            throw new ArgumentException("A screen of " + (int)pixels.X + " by " + (int)pixels.Y + " pixels is over the most, " + MostPixels + " each way: give it less density.");
        }

        Remove(entity);
        int width = (int)MathF.Round(pixels.X);
        int height = (int)MathF.Round(pixels.Y);
        ScreenPicture? picture = null;
        if (_render != null && _graphics != null)
        {
            _made++;
            TextureOverlay? overlay = null;
            if (description.Laid > 0)
            {
                overlay = GetOverlay(_graphics);
            }

            picture = new ScreenPicture(_graphics, _render, "Screens/" + _made, in description, width, height, overlay);
        }

        WorldScreen screen = new WorldScreen(entity, in description, _library, width, height);
        screen.Picture = picture;
        _ofEntity.Add(entity, screen);
        _screens.Add(screen);
        return screen;
    }

    /// <summary>The entity's screen, or null for one without.</summary>
    public WorldScreen? Get(Entity entity)
    {
        return _ofEntity.GetValueOrDefault(entity);
    }

    /// <summary>Takes the entity's screen away; false when it has none.</summary>
    public bool Remove(Entity entity)
    {
        WorldScreen? screen;
        if (!_ofEntity.Remove(entity, out screen))
        {
            return false;
        }

        _screens.Remove(screen);
        if (_over == screen)
        {
            _over = null;
        }

        if (screen.Picture != null)
        {
            screen.Picture.Hide(entity);
            screen.Picture.Dispose();
        }

        return true;
    }

    internal void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length && _screens.Count > 0; i++)
        {
            Remove(destroyed[i]);
        }
    }

    /// <summary>Has their views say everything again, as after the language changed.</summary>
    internal void Refresh()
    {
        for (int i = 0; i < _screens.Count; i++)
        {
            _screens[i].Views.Refresh();
        }
    }

    internal void Update(float seconds)
    {
        Updated = 0;

        // With the main view off another one shows the world, as an editor's, and from where isn't known here.
        bool seesAll = _render != null && !_render.MainView.Enabled;
        for (int i = 0; i < _screens.Count; i++)
        {
            WorldScreen screen = _screens[i];
            screen.IsUpdated = seesAll || !screen.WasUpdated || IsSeen(screen);
            if (screen.IsUpdated)
            {
                screen.WasUpdated = true;
                screen.Views.Update(seconds);
                Updated++;
            }

            if (screen.Picture != null)
            {
                screen.Picture.Show(screen.Entity, seesAll && AreDrawnFirst);
            }
        }
    }

    /// <summary>Draws again those that look different, in the frame's commands, before the world is drawn.</summary>
    internal void Draw(CommandList commands, PaintRenderer renderer, int slot)
    {
        Drawn = 0;
        for (int i = 0; i < _screens.Count; i++)
        {
            WorldScreen screen = _screens[i];
            if (screen.IsUpdated && screen.Picture!.Draw(commands, renderer, screen.Views, slot))
            {
                Drawn++;
            }
        }
    }

    /// <summary>The pointer is at a pixel of the window now; covered, it is on something over the world and on no screen but the one that holds it.</summary>
    internal void MovePointer(Vector2 pixel, bool isCovered)
    {
        Ray ray;
        bool hasRay = _pointer.TryGetRay(pixel, out ray);
        Vector2 point = default;
        WorldScreen? over = null;
        if (_over != null && _over.Views.IsPointerHeld)
        {
            float distance;
            over = _over;
            if (!hasRay || !TryFindPoint(over, in ray, out point, out distance))
            {
                return;
            }
        }
        else if (hasRay && !isCovered && _screens.Count > 0)
        {
            over = Find(in ray, out point);
        }

        if (_over != null && _over != over)
        {
            _over.Views.LeavePointer();
        }

        _over = over;
        if (over != null)
        {
            over.Views.MovePointer(point);
        }
    }

    /// <summary>The views of the screen with a field the player writes in, or null; one the player can use no longer is written in no longer.</summary>
    internal ViewScreen? FindWritten()
    {
        for (int i = 0; i < _screens.Count; i++)
        {
            WorldScreen screen = _screens[i];
            if (!screen.Views.IsWriting)
            {
                continue;
            }

            if (screen.TakesPointer && _entities.IsActive(screen.Entity))
            {
                return screen.Views;
            }

            screen.Views.StopWriting(true);
        }

        return null;
    }

    /// <summary>Ends the writing on all screens but one.</summary>
    internal void StopWriting(WorldScreen? except)
    {
        for (int i = 0; i < _screens.Count; i++)
        {
            if (_screens[i] != except)
            {
                _screens[i].Views.StopWriting(true);
            }
        }
    }

    internal void PressPointer()
    {
        StopWriting(_over);
        if (_over != null)
        {
            _over.Views.PressPointer();
        }
    }

    internal void ReleasePointer()
    {
        if (_over != null)
        {
            _over.Views.ReleasePointer();
        }
    }

    internal void TurnWheel(float notches)
    {
        if (_over != null)
        {
            _over.Views.TurnWheel(notches);
        }
    }

    internal void LeavePointer()
    {
        if (_over != null)
        {
            _over.Views.LeavePointer();
            _over = null;
        }
    }

    internal void Dispose()
    {
        for (int i = _screens.Count - 1; i >= 0; i--)
        {
            Remove(_screens[i].Entity);
        }

        if (_overlay != null)
        {
            _overlay.Dispose();
        }
    }

    // What lays the drawings of those that are laid into their pictures, made with the first of them.
    private TextureOverlay GetOverlay(GraphicsManager graphics)
    {
        if (_overlay == null)
        {
            _overlay = new TextureOverlay(graphics.Device, graphics.Shaders, PixelFormat.Rgba8UNormSrgb);
        }

        return _overlay;
    }

    // The nearest one the ray meets from the front, unless something solid lies nearer that it is no part of.
    private WorldScreen? Find(in Ray ray, out Vector2 point)
    {
        WorldScreen? nearest = null;
        float least = float.PositiveInfinity;
        point = default;
        RayHit hit = default;
        bool isAsked = false;
        bool isMet = false;
        for (int i = 0; i < _screens.Count; i++)
        {
            WorldScreen screen = _screens[i];
            if (!screen.TakesPointer || !_entities.IsActive(screen.Entity))
            {
                continue;
            }

            if (screen.Description.Laid > 0)
            {
                if (!isAsked)
                {
                    isAsked = true;
                    isMet = _pointer.Pick(in ray, _pointer.HoverLayers, out hit);
                }

                screen.Level = 0;
                if (isMet)
                {
                    screen.Level = FindLevel(screen, hit.Point);
                }
            }

            Vector2 at;
            float distance;
            if (!TryFindPoint(screen, in ray, out at, out distance))
            {
                continue;
            }

            Vector2 size = screen.Views.Size;
            if (distance < least && at.X >= 0 && at.Y >= 0 && at.X < size.X && at.Y < size.Y)
            {
                least = distance;
                nearest = screen;
                point = at;
            }
        }

        if (nearest == null)
        {
            return null;
        }

        if (!isAsked)
        {
            isMet = _pointer.Pick(in ray, _pointer.HoverLayers, out hit);
        }

        if (isMet && hit.Distance < least - Depth && !IsPartOf(nearest.Entity, hit.Entity))
        {
            return null;
        }

        return nearest;
    }

    // How far before the middle of a screen that is laid the solid thing at a point lies, 0 for one out of its box, which it isn't laid on.
    private float FindLevel(WorldScreen screen, Vector3 point)
    {
        Matrix4x4 back;
        if (!Matrix4x4.Invert(_transforms.GetWorld(screen.Entity), out back))
        {
            return 0;
        }

        float level = Vector3.Transform(point, back).Z;
        if (MathF.Abs(level) > screen.Description.Laid * 0.5f)
        {
            return 0;
        }

        return level;
    }

    private bool IsPartOf(Entity entity, Entity whole)
    {
        while (!entity.IsNone && entity != whole)
        {
            entity = _transforms.GetParent(entity);
        }

        return !entity.IsNone;
    }

    // Where a ray meets the plane of a screen, at its level, from its front, in the views' units from the top left, beyond its edges too.
    private bool TryFindPoint(WorldScreen screen, in Ray ray, out Vector2 point, out float distance)
    {
        point = default;
        distance = 0;
        Matrix4x4 back;
        if (!Matrix4x4.Invert(_transforms.GetWorld(screen.Entity), out back))
        {
            return false;
        }

        Vector3 origin = Vector3.Transform(ray.Origin, back);
        Vector3 direction = Vector3.TransformNormal(ray.Direction, back);
        float above = origin.Z - screen.Level;
        if (above <= 0 || direction.Z >= 0)
        {
            return false;
        }

        distance = -above / direction.Z;
        Vector3 met = origin + (direction * distance);
        float density = screen.Description.Density;
        point = (screen.Views.Size * 0.5f) + (new Vector2(met.X, -met.Y) * density);
        return true;
    }

    // Whether the camera shown sees the front of any of it, or any of one that is laid, which may go round a corner.
    private bool IsSeen(WorldScreen screen)
    {
        if (!_entities.IsActive(screen.Entity))
        {
            return false;
        }

        Matrix4x4 place = _transforms.GetWorld(screen.Entity);
        Vector2 half = screen.Description.Size * 0.5f;
        Span<Vector2> corners = stackalloc Vector2[4];
        int behindCount = 0;
        for (int i = 0; i < corners.Length; i++)
        {
            // Top left, top right, bottom right, bottom left.
            float side = i == 1 || i == 2 ? half.X : -half.X;
            float height = i < 2 ? half.Y : -half.Y;
            Vector3 corner = Vector3.Transform(new Vector3(side, height, 0), place);
            bool isBehind;
            if (!_pointer.TryGetPixel(corner, out corners[i], out isBehind))
            {
                return false;
            }

            if (isBehind)
            {
                behindCount++;
            }
        }

        if (behindCount > 0)
        {
            return behindCount < corners.Length;
        }

        Vector2 across = corners[1] - corners[0];
        Vector2 down = corners[3] - corners[0];
        Vector2 least = Vector2.Min(Vector2.Min(corners[0], corners[1]), Vector2.Min(corners[2], corners[3]));
        Vector2 most = Vector2.Max(Vector2.Max(corners[0], corners[1]), Vector2.Max(corners[2], corners[3]));
        bool isFront = screen.Description.Laid > 0 || (across.X * down.Y) - (across.Y * down.X) > 0;
        return isFront && most.X > 0 && most.Y > 0 && least.X < _pointer.ScreenWidth && least.Y < _pointer.ScreenHeight;
    }
}
