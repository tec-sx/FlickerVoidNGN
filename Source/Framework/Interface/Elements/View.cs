using System;
using System.Numerics;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements;

/// <summary>
/// A view on a screen: a file's elements showing a model. It has the whole screen, or follows a point and is as large as its content,
/// as a sign over somebody's head is.
/// </summary>
public sealed class View
{
    /// <summary>Its file; null for the one that is made for its model.</summary>
    public readonly string? Path;
    public readonly ViewModel? Model;

    /// <summary>Views are drawn lowest first, those of one order as they were added.</summary>
    public readonly int Order;

    internal ViewPlan? Plan;
    internal int Block = ElementTree.None;

    /// <summary>The painter's row of its place, or none while it isn't painted.</summary>
    internal int Row = ElementTree.None;

    internal bool IsMoved;
    internal bool IsShownOtherwise = true;

    private bool _isVisible = true;
    private bool _followsPoint;
    private bool _isHeldInside;
    private Vector2 _point;
    private float _scale = 1;
    private float _opacity = 1;

    internal View(string? path, ViewModel? model, int order)
    {
        Path = path;
        Model = model;
        Order = order;
    }

    /// <summary>The file it is made from: the one it was shown by, or the one made for its model; null for none, or one that is wrong.</summary>
    public string? FilePath
    {
        get
        {
            if (Plan == null)
            {
                return null;
            }

            return Plan.Template.Path;
        }
    }

    /// <summary>Whether it is drawn, laid out and hit; hidden, it keeps its elements.</summary>
    public bool IsVisible
    {
        get
        {
            return _isVisible;
        }

        set
        {
            IsShownOtherwise |= value != _isVisible;
            _isVisible = value;
        }
    }

    /// <summary>Whether it is as large as its content and stands at a point.</summary>
    public bool FollowsPoint
    {
        get
        {
            return _followsPoint;
        }
    }

    /// <summary>Whether all of a view that follows a point is held on the screen, however near the edge the point is.</summary>
    public bool IsHeldInside
    {
        get
        {
            return _isHeldInside;
        }

        set
        {
            IsMoved |= value != _isHeldInside;
            _isHeldInside = value;
        }
    }

    /// <summary>
    /// Has it stand at a point of the screen, in the screen's units, drawn at a scale and as solid as said. Its first element's align
    /// says which part of it lies there, <c>center bottom</c> for the middle of its lower edge. Moving it costs neither a layout nor a
    /// painting.
    /// </summary>
    public void Follow(Vector2 point, float scale, float opacity)
    {
        IsShownOtherwise |= !_followsPoint;
        IsMoved |= point != _point || scale != _scale || opacity != _opacity;
        _followsPoint = true;
        _point = point;
        _scale = scale;
        _opacity = opacity;
    }

    internal float Opacity
    {
        get
        {
            return Math.Clamp(_opacity, 0, 1);
        }
    }

    /// <summary>Its place on a screen of a size, by its own size and the part of it that lies at its point.</summary>
    internal Matrix3x2 FindPlace(Vector2 size, Vector2 anchor, Vector2 screen)
    {
        if (!_followsPoint)
        {
            return Matrix3x2.Identity;
        }

        Vector2 drawn = size * _scale;
        Vector2 position = _point - (drawn * anchor);
        if (_isHeldInside)
        {
            position = Vector2.Max(Vector2.Min(position, screen - drawn), Vector2.Zero);
        }

        return Matrix3x2.CreateScale(_scale) * Matrix3x2.CreateTranslation(position);
    }
}
