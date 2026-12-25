using System.Numerics;
using Straylight.Framework.Elements;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Entities;

namespace Straylight.Framework.UI.Screens;

/// <summary>
/// A view on a flat surface in the world, a sign, a terminal, a phone: a <see cref="ViewScreen"/> of its own, laid out for the
/// surface's size, whose picture lies on the entity, seen from the way the entity faces.
/// </summary>
public sealed class WorldScreen
{
    public readonly Entity Entity;

    /// <summary>What is on it: the file's view, and whatever a game shows over it. A game drives it by keys here (<see cref="ViewScreen.Step"/>, <see cref="ViewScreen.Accept"/>).</summary>
    public readonly ViewScreen Views;

    /// <summary>Whether the pointer reaches what is on it, such as only while the player stands at it.</summary>
    public bool TakesPointer;

    internal readonly ScreenDescription Description;

    /// <summary>What it is drawn with, or null where nothing is drawn.</summary>
    internal ScreenPicture? Picture;

    /// <summary>How far before its middle what the pointer is on lies: 0 on a flat card, for one that is laid what it lies on there.</summary>
    internal float Level;

    /// <summary>Whether its views were brought up to date this frame, and in any.</summary>
    internal bool IsUpdated;
    internal bool WasUpdated;

    private View _view;

    internal WorldScreen(Entity entity, in ScreenDescription description, ViewLibrary library, int width, int height)
    {
        Entity = entity;
        Description = description;
        TakesPointer = description.TakesPointer;
        Views = new ViewScreen(library);
        Vector2 size = new Vector2(width, height);
        Views.Resize(size, 1);
        _view = Views.Show(description.View, null, 0);
    }

    /// <summary>What the file's view shows, none until a game gives it one.</summary>
    public ViewModel? Model
    {
        get
        {
            return _view.Model;
        }

        set
        {
            if (!ReferenceEquals(value, _view.Model))
            {
                Views.Close(_view);
                _view = Views.Show(Description.View, value, 0);
            }
        }
    }
}
