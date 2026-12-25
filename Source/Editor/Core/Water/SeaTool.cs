using System;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Game;
using Straylight.Extensions.Water;

namespace Straylight.Editor.Core.Water;

/// <summary>Brings the scene's one sea to the height that is clicked, or drags it there by its arrow; a scene without one gets it by the first click.</summary>
public sealed class SeaTool : WaterTool
{
    private const float ShorePixels = 60;

    private float _level;

    public SeaTool()
        : base(WaterShapeType.Sea, "Extensions/Water/Looks/GreySea.slwater")
    {
    }

    public override string Id
    {
        get { return "Water.Sea"; }
    }

    public override string Name
    {
        get { return "Sea"; }
    }

    public override string Icon
    {
        get { return nameof(LucideIcons.Sea); }
    }

    public override KeyChord DefaultKey
    {
        get { return KeyChord.None; }
    }

    public override string Hint
    {
        get { return "Click the shore the sea is to reach, or drag its arrow up and down."; }
    }

    public override string PointsText
    {
        get { return string.Empty; }
    }

    protected override string ShapeWord
    {
        get { return "sea"; }
    }

    protected override string PointsField
    {
        get { return string.Empty; }
    }

    protected override bool IsOutline
    {
        get { return true; }
    }

    protected override int LeastPoints
    {
        get { return 0; }
    }

    protected override int MostPoints
    {
        get { return 0; }
    }

    /// <summary>A scene has one sea, so it is in hand with its tool.</summary>
    public override void Chosen(LandscapeMode mode)
    {
        for (int i = 0; i < mode.Scene.Entities.Count; i++)
        {
            SceneEntity entity = mode.Scene.Entities[i];
            if (Edits(entity))
            {
                mode.Scene.Selection.Select(entity);
                break;
            }
        }

        base.Chosen(mode);
    }

    protected override bool Begin(in ToolBrush brush, out LandscapeHandleType held)
    {
        held = LandscapeHandleType.Level;
        float level = 0;
        if (brush.IsOnSurface)
        {
            level = brush.Point.Y;
        }

        if (Entity is null)
        {
            _level = level;
            AddShape();
        }
        else
        {
            SetLevel(level);
        }

        return true;
    }

    protected override Vector3 FindOrigin()
    {
        return new Vector3(0, _level, 0);
    }

    // The arrow stands in the middle of the view, as the sea has no middle.
    protected override bool TryFindMiddle(out Vector3 middle)
    {
        middle = default;
        if (Entity is null)
        {
            return false;
        }

        middle = Mode.Camera.Pivot;
        middle.Y = Level;
        return true;
    }

    protected override JsonObject CreateRow()
    {
        JsonObject row = base.CreateRow();
        row["heading"] = Settings.Heading;
        row["shore"] = Settings.Shore;
        return row;
    }

    public override void Draw(OverlayBuilder overlay, in ToolBrush brush)
    {
        base.Draw(overlay, in brush);
        int point = -1;
        float least = PointPixels;
        if (Held == LandscapeHandleType.None && brush.IsOnSurface && FindHandle(ref point, ref least) == LandscapeHandleType.None)
        {
            // The level a click would bring it to.
            LandscapeMarks.AddRing(overlay, brush.Point, Mode.GetPixel(brush.Point) * ShorePixels, LandscapeMarks.Hot);
        }
    }
}
