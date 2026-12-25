using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Viewports;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Brushes;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Editor.Core.Landscape;

/// <summary>An even way from the height where a drag starts to the height where it ends.</summary>
public sealed class TerrainRampTool : LandscapeTool
{
    private const float LeastLength = 0.5f;

    private readonly TerrainToolSettings _settings;
    private readonly TerrainStroke _stroke = new TerrainStroke();
    private LandscapeMode? _mode;
    private Vector3 _from;
    private Vector3 _to;
    private bool _isDrawing;

    public TerrainRampTool(TerrainToolSettings settings)
    {
        _settings = settings;
    }

    public override string Id
    {
        get { return "Terrain.Ramp"; }
    }

    public override string Name
    {
        get { return "Ramp"; }
    }

    public override string Icon
    {
        get { return nameof(LucideIcons.GroundRamp); }
    }

    public override bool UsesBrush
    {
        get { return false; }
    }

    public override KeyChord DefaultKey
    {
        get { return new KeyChord(ViewportKey.M); }
    }

    public override string Hint
    {
        get { return "Press at one height and release at another: the ground goes evenly between them."; }
    }

    public override object? Panel
    {
        get { return _settings; }
    }

    public override string? FindProblem(LandscapeMode mode)
    {
        return TerrainTools.FindProblem(mode);
    }

    public override void Chosen(LandscapeMode mode)
    {
        _mode = mode;
        _settings.Show(mode, TerrainToolType.Ramp);
    }

    public override void Left()
    {
        _isDrawing = false;
    }

    public override void PointerPressed(in ToolBrush brush)
    {
        _from = brush.Point;
        _to = brush.Point;
        _isDrawing = brush.IsOnSurface;
    }

    public override void Update(in ToolBrush brush)
    {
        if (brush.IsOnSurface)
        {
            _to = brush.Point;
        }
    }

    public override void PointerReleased(in ToolBrush brush)
    {
        TerrainTable? ground = _mode!.Ground.Table;
        if (!_isDrawing || ground is null)
        {
            return;
        }

        _isDrawing = false;
        Vector2 from = new Vector2(_from.X, _from.Z);
        Vector2 to = new Vector2(_to.X, _to.Z);
        float length = Vector2.Distance(from, to);
        if (length < LeastLength)
        {
            return;
        }

        float half = (float)_settings.RampWidth / 2;
        _stroke.Begin(_mode.Ground, "Ramp");
        _stroke.Touch((from + to) / 2, (length / 2) + half, TerrainDataType.Heights);
        TerrainBrushes.Ramp(ground, _from, _to, half, (float)_settings.RampEdge / 100);
        _stroke.End();
    }

    public override bool Cancel()
    {
        bool drew = _isDrawing;
        _isDrawing = false;
        return drew;
    }

    public override void Draw(OverlayBuilder overlay, in ToolBrush brush)
    {
        if (!_isDrawing)
        {
            if (brush.IsOnSurface)
            {
                overlay.AddHandle(brush.Point, 4, LandscapeMarks.Cold, LandscapeMarks.Hot);
            }

            return;
        }

        overlay.AddLine(_from, _to, LandscapeMarks.Hot, OverlayLines.Bold);
        overlay.AddHandle(_from, 4, LandscapeMarks.Hot, LandscapeMarks.Hot);
        overlay.AddHandle(_to, 4, LandscapeMarks.Hot, LandscapeMarks.Hot);
        Vector3 way = _to - _from;
        Vector3 aside = Vector3.Cross(way, Vector3.UnitY);
        if (aside.LengthSquared() < 1e-6f)
        {
            return;
        }

        aside = Vector3.Normalize(aside) * (float)_settings.RampWidth / 2;
        overlay.AddLine(_from + aside, _to + aside, LandscapeMarks.Guide, OverlayLines.Thin);
        overlay.AddLine(_from - aside, _to - aside, LandscapeMarks.Guide, OverlayLines.Thin);
        overlay.AddLine(_from - aside, _from + aside, LandscapeMarks.Guide, OverlayLines.Thin);
        overlay.AddLine(_to - aside, _to + aside, LandscapeMarks.Guide, OverlayLines.Thin);
    }
}
