using System;
using System.Numerics;
using Straylight.Engine.Graphics.Textures;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Elements.Tree;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Controls;

/// <summary>Shows a picture that something else draws at the size it has on the screen, and hands it what is dragged over it.</summary>
internal sealed class StageControl : ActingControl
{
    private Vector2 _from;
    private GpuTexture? _painted;
    private bool _isShown;

    public StageControl(ElementControls controls, int node)
        : base(controls, node)
    {
    }

    public StagePicture? Picture { get; private set; }

    /// <summary>The painter's row of the group it was painted in.</summary>
    public int Row { get; set; }

    public override void Say(ElementAttributeType attribute, in ViewValue value)
    {
        StagePicture? picture = value.Object as StagePicture;
        if (!ReferenceEquals(picture, Picture))
        {
            End();
            Picture = picture;
            Tree.IsPaintStale = true;
        }
    }

    public override bool Press(Vector2 at)
    {
        _from = at;
        return Picture != null;
    }

    public override void Drag(Vector2 at)
    {
        if (Picture != null)
        {
            Picture.Drag(at - _from);
        }

        _from = at;
    }

    public override void End()
    {
        if (_isShown)
        {
            _isShown = false;
            Picture!.Hide();
        }
    }

    /// <summary>What to paint of the picture now; false while there is nothing.</summary>
    public bool Find(out PaintPicture picture)
    {
        picture = default;
        bool isFound = Picture != null && Picture.Find(out picture);
        _painted = picture.Texture;
        return isFound;
    }

    /// <summary>Has the views painted again when the picture is another than was painted.</summary>
    public void Check()
    {
        GpuTexture? painted = _painted;
        PaintPicture picture;
        Find(out picture);
        if (!ReferenceEquals(_painted, painted) && Tree.IsPainted(Node))
        {
            Tree.IsPaintStale = true;
        }
    }

    /// <summary>Tells the picture how large it is, or that it is not on the screen; true when it is.</summary>
    public bool Show()
    {
        if (Picture == null || !Tree.IsPainted(Node))
        {
            End();
            return false;
        }

        Matrix3x2 place = Controls.Painter.GetPlace(Row);
        Vector2 size = Tree.Sizes[Node];
        Vector2 across = Vector2.TransformNormal(new Vector2(size.X, 0), place);
        Vector2 down = Vector2.TransformNormal(new Vector2(0, size.Y), place);
        int width = Math.Max((int)MathF.Round(across.Length()), 1);
        int height = Math.Max((int)MathF.Round(down.Length()), 1);
        _isShown = true;
        Picture.Show(width, height);
        return true;
    }
}
