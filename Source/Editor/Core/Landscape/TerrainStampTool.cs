using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Viewports;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Brushes;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Editor.Core.Landscape;

/// <summary>Lays a picture of heights on the ground with a click: a hill, a crater, a ridge.</summary>
public sealed class TerrainStampTool : LandscapeTool
{
    private const float DegreesPerNotch = 15;
    private const float SizeStep = 1.1f;
    private const float LeastSize = 2;
    private const float MostSize = 512;

    // Lines of the picture's shape drawn each way, and points on each.
    private const int Lines = 9;
    private const int LinePoints = 17;

    private readonly TerrainToolSettings _settings;
    private readonly TerrainStroke _stroke = new TerrainStroke();
    private LandscapeMode? _mode;

    public TerrainStampTool(TerrainToolSettings settings)
    {
        _settings = settings;
    }

    public override string Id
    {
        get { return "Terrain.Stamp"; }
    }

    public override string Name
    {
        get { return "Stamp"; }
    }

    public override string Icon
    {
        get { return nameof(LucideIcons.Stamp); }
    }

    public override bool UsesBrush
    {
        get { return false; }
    }

    public override KeyChord DefaultKey
    {
        get { return new KeyChord(ViewportKey.J); }
    }

    public override string Hint
    {
        get { return "Click to lay the shape; Ctrl+wheel sizes it, Shift+wheel turns it."; }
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
        _settings.Show(mode, TerrainToolType.Stamp);
    }

    public override bool Scroll(float notches, ChordModifiers modifiers)
    {
        if ((modifiers & ChordModifiers.Ctrl) != 0)
        {
            double size = _settings.StampSize * Math.Pow(SizeStep, notches);
            _settings.StampSize = Math.Round(Math.Clamp(size, LeastSize, MostSize), 1);
            return true;
        }

        if ((modifiers & ChordModifiers.Shift) != 0)
        {
            double turned = _settings.StampTurn + (notches * DegreesPerNotch);
            _settings.StampTurn = ((turned % 360) + 360) % 360;
            return true;
        }

        return false;
    }

    public override void PointerPressed(in ToolBrush brush)
    {
        TerrainTable? ground = _mode!.Ground.Table;
        TerrainStampPicture? picture = FindPicture();
        if (!brush.IsOnSurface || ground is null || picture is null)
        {
            return;
        }

        float size = (float)_settings.StampSize;
        float turn = float.DegreesToRadians((float)_settings.StampTurn);
        _stroke.Begin(_mode.Ground, "Stamp " + picture.Name.ToLowerInvariant());
        _stroke.Touch(new Vector2(brush.Point.X, brush.Point.Z), size * 0.7072f, TerrainDataType.Heights);
        TerrainBrushes.Stamp(ground, picture.Heights, TerrainStampPicture.Side, brush.Point, size, turn, (float)_settings.StampHeight, _settings.StampModeType);
        _stroke.End();
    }

    /// <summary>The shape as a net where a click would lay it.</summary>
    public override void Draw(OverlayBuilder overlay, in ToolBrush brush)
    {
        TerrainStampPicture? picture = FindPicture();
        if (!brush.IsOnSurface || picture is null)
        {
            return;
        }

        float turn = float.DegreesToRadians((float)_settings.StampTurn);
        Matrix3x2 turned = Matrix3x2.CreateRotation(turn);
        for (int line = 0; line < Lines; line++)
        {
            float across = (float)line / (Lines - 1);
            bool isRim = line == 0 || line == Lines - 1;
            Vector4 color = LandscapeMarks.Guide;
            color.W = 0.35f;
            if (isRim)
            {
                color = LandscapeMarks.Hot;
            }

            for (int i = 1; i < LinePoints; i++)
            {
                float before = (i - 1f) / (LinePoints - 1);
                float along = (float)i / (LinePoints - 1);
                Vector3 from = Find(picture, in brush, turned, before, across);
                Vector3 to = Find(picture, in brush, turned, along, across);
                overlay.AddLine(from, to, color, OverlayLines.Thin);
                from = Find(picture, in brush, turned, across, before);
                to = Find(picture, in brush, turned, across, along);
                overlay.AddLine(from, to, color, OverlayLines.Thin);
            }
        }
    }

    private TerrainStampPicture? FindPicture()
    {
        int number = _settings.StampPicture;
        if (number < 0 || number >= _settings.Pictures.Count)
        {
            return null;
        }

        return _settings.Pictures[number];
    }

    private Vector3 Find(TerrainStampPicture picture, in ToolBrush brush, Matrix3x2 turned, float u, float v)
    {
        Vector2 away = (new Vector2(u, v) - new Vector2(0.5f)) * (float)_settings.StampSize;
        away = Vector2.Transform(away, turned);
        int column = Math.Min((int)(u * TerrainStampPicture.Side), TerrainStampPicture.Side - 1);
        int row = Math.Min((int)(v * TerrainStampPicture.Side), TerrainStampPicture.Side - 1);
        float rise = picture.Heights[(row * TerrainStampPicture.Side) + column] * (float)_settings.StampHeight;
        if (_settings.StampModeType == TerrainModifierModeType.Lower)
        {
            rise = -rise;
        }

        float x = brush.Point.X + away.X;
        float z = brush.Point.Z + away.Y;
        float ground = _mode!.GetHeight(x, z, brush.Point.Y);
        float laid = brush.Point.Y + rise;
        if (_settings.StampModeType == TerrainModifierModeType.Raise)
        {
            laid = MathF.Max(laid, ground);
        }
        else if (_settings.StampModeType == TerrainModifierModeType.Lower)
        {
            laid = MathF.Min(laid, ground);
        }

        return new Vector3(x, laid + 0.03f, z);
    }
}
