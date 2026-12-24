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
    public readonly string Path;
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
    private Vector2 _point;
    private Vector2 _anchor;
    private float _scale = 1;
    private float _opacity = 1;

    internal View(string path, ViewModel? model, int order)
    {
        Path = path;
        Model = model;
        Order = order;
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

    /// <summary>
    /// Has it stand at a point of the screen, in the screen's units: the anchor is the part of its box that lies there, (0.5, 1) for the
    /// middle of its lower edge, and it is drawn at a scale and as solid as said. Moving it costs neither a layout nor a painting.
    /// </summary>
    public void Follow(Vector2 point, Vector2 anchor, float scale, float opacity)
    {
        IsShownOtherwise |= !_followsPoint;
        IsMoved |= point != _point || anchor != _anchor || scale != _scale || opacity != _opacity;
        _followsPoint = true;
        _point = point;
        _anchor = anchor;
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

    /// <summary>Its place on the screen, in the screen's units.</summary>
    internal Matrix3x2 FindPlace(Vector2 size)
    {
        if (!_followsPoint)
        {
            return Matrix3x2.Identity;
        }

        Vector2 position = _point - (size * _anchor * _scale);
        return Matrix3x2.CreateScale(_scale) * Matrix3x2.CreateTranslation(position);
    }
}
