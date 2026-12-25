using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Game;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Coats;

namespace Straylight.Editor.Core.Paint;

/// <summary>
/// One press of a brush over the thing it began on: it works on the paint the game draws, so each stamp shows at once, and what came of
/// it is recorded and laid as the thing's file when it ends.
/// </summary>
public sealed class CoatStroke
{
    // The bricks of a coat end so many cells from its thing's place.
    private const float Farthest = 2040;

    private readonly PaintMode _mode;
    private readonly CoatSurface _surface = new CoatSurface();
    private readonly CoatBrush _brush = new CoatBrush();
    private readonly List<Entity> _looks = new List<Entity>();
    private SceneEntity? _thing;
    private string _name = string.Empty;
    private string _file = string.Empty;
    private List<string> _layers = new List<string>();
    private Coat? _coat;
    private Coat? _before;
    private Matrix4x4 _toCells;
    private Matrix4x4 _turn;
    private float _cells;
    private uint _number;
    private bool _isTold;

    internal CoatStroke(PaintMode mode)
    {
        _mode = mode;
    }

    /// <summary>What the stroke is on; null while none is open.</summary>
    public SceneEntity? Thing
    {
        get { return _thing; }
    }

    public bool IsOpen
    {
        get { return _thing is not null; }
    }

    /// <summary>Starts a stroke on a thing, on the paint it has: without any, there is none until <see cref="AddLayer"/>.</summary>
    public void Begin(string name, SceneEntity thing)
    {
        _name = name;
        _thing = thing;
        _number = 0;
        _isTold = false;
        Open(null);
    }

    /// <summary>The number of the thing's layer of a material; 0 for none.</summary>
    public int FindLayer(string material)
    {
        for (int index = 0; index < _layers.Count; index++)
        {
            if (ResourcePath.Comparer.Equals(_layers[index], material))
            {
                return index + 1;
            }
        }

        return 0;
    }

    /// <summary>Gives the thing a layer of a material, with paint to keep it in when it has none yet; false when it can't have it.</summary>
    public bool AddLayer(string material)
    {
        Close();
        return Open(material);
    }

    /// <summary>One touch of the brush where a ray met the thing, for so many seconds, on a layer or, with the number 0, on all it has.</summary>
    public void Stamp(CoatToolType type, int layer, in SurfaceHit hit, in ToolBrush brush, float seconds)
    {
        if (_coat is null)
        {
            return;
        }

        CoatStamp stamp = new CoatStamp();
        stamp.Centre = Vector3.Transform(hit.Point, _toCells);
        Vector3 normal = Vector3.TransformNormal(hit.Normal, _turn);
        stamp.Normal = Vector3.Normalize(normal);
        stamp.Radius = brush.Radius * _cells;
        stamp.Strength = brush.Strength;
        stamp.Falloff = brush.Falloff;
        stamp.Seconds = seconds;
        stamp.IsInverted = type == CoatToolType.Erase;
        stamp.Number = _number;
        _number++;
        int first = Math.Max(layer, 1);
        int last = layer == 0 ? _layers.Count : layer;
        int refused = 0;
        for (int number = first; number <= last; number++)
        {
            if (type == CoatToolType.Smooth)
            {
                _brush.Smooth(_coat, _surface, in stamp, number);
            }
            else
            {
                refused += _brush.Paint(_coat, _surface, in stamp, number);
            }
        }

        Vector3 away = Vector3.Abs(stamp.Centre);
        if (refused > 0)
        {
            string material = Path.GetFileNameWithoutExtension(_layers[last - 1]);
            Tell("There is no room for " + material + " here: " + Coat.BrickLayers + " other layers lie in this spot. Erase one of them first.");
        }
        else if (MathF.Max(MathF.Max(away.X, away.Y), away.Z) > Farthest)
        {
            float metres = Farthest / _cells;
            Tell(_thing!.Name + " takes paint up to " + metres.ToString("0") + " m from where it stands.");
        }
    }

    /// <summary>Tells once a stroke why something of it can't be done.</summary>
    public void Tell(string problem)
    {
        if (!_isTold)
        {
            _isTold = true;
            _mode.Refuse(problem);
        }
    }

    public void End()
    {
        Close();
        _thing = null;
    }

    /// <summary>Drops the stroke: what it recorded so far is taken back by the scene's history, and what it didn't here.</summary>
    public void Cancel()
    {
        if (_coat is not null)
        {
            _coat = null;
            _mode.Coats.ShowAgain(_file);
        }

        _thing = null;
    }

    // Works on the paint as the game has it from here, and on all that wears it.
    private bool Open(string? material)
    {
        CoatDocument coats = _mode.Coats;
        string problem;
        if (!coats.Prepare(_thing!, material, out problem))
        {
            if (problem.Length > 0)
            {
                Tell(problem);
            }

            _layers.Clear();
            return false;
        }

        Coat coat = coats.FindCoat(_thing!)!;
        Entity entity = _mode.Scene.FindShown(_thing!);
        _coat = coat;
        _before = coat.Copy();
        _file = coats.FindFile(_thing!);
        _layers = coats.GetLayers(_thing!);
        TransformManager transforms = _mode.Scene.Game.Transforms;
        Matrix4x4 world = transforms.GetWorld(entity);
        _toCells = coat.GetWorldToCells(in world);
        _cells = CoatDocument.GetScale(in _toCells);
        Matrix4x4 back;
        Matrix4x4.Invert(_toCells, out back);
        _turn = Matrix4x4.Transpose(back);
        _looks.Clear();
        _mode.Surfaces.CollectAll(_looks);
        for (int index = _looks.Count - 1; index >= 0; index--)
        {
            if (!coats.Wears(_looks[index], entity))
            {
                _looks.RemoveAt(index);
            }
        }

        _mode.Surfaces.Read(_looks);
        _surface.Clear();
        for (int index = 0; index < _looks.Count; index++)
        {
            MeshCopy mesh = _mode.Surfaces.GetShape(_looks[index]).Mesh;
            Matrix4x4 lookToCells = transforms.GetWorld(_looks[index]) * _toCells;
            _surface.Add(mesh.Positions, mesh.Attributes, mesh.Indices, in lookToCells);
        }

        return true;
    }

    private void Close()
    {
        Coat? coat = _coat;
        if (coat is not null)
        {
            _coat = null;
            _mode.Coats.Record(_name, _file, _before!, coat);
        }
    }
}
