using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props.Files;
using Straylight.Extensions.Props.Matter;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Solids;
using Straylight.Framework.Physics.Shapes;

namespace Straylight.Extensions.Props.Making;

/// <summary>
/// What every prop of one file shares: a mesh and a shape for the prop itself and for each part that moves, and, once the first has
/// broken, those of its pieces. Made with the first of them and gone with the last. Pattern: Flyweight.
/// </summary>
internal sealed class PropModel
{
    // The lightest thing that is moved, and how much lighter a part may be than what it hangs on.
    private const float LeastMass = 0.02f;
    private const float LeastShare = 0.005f;
    private const float LeastPiece = 0.001f;

    public readonly PropFile File;

    /// <summary>The prop itself first, then every part that moves.</summary>
    public readonly ModelGroup[] Groups;

    /// <summary>Kilograms of it all.</summary>
    public readonly float Mass;

    /// <summary>The box round it all, in the prop's space, shut.</summary>
    public readonly Bounds Bounds;

    /// <summary>How many props there are of it.</summary>
    public int Users;

    private readonly ShapeTable _shapes;
    private readonly MeshTable? _meshes;
    private readonly PropMatterTable _matter;
    private readonly SolidMerge _merge;
    private readonly string _name;
    private readonly List<ModelGroup> _made = new List<ModelGroup>();
    private readonly float _scale = 1;
    private ModelGroup[]? _pieces;
    private ModelGroup? _rest;

    /// <summary>The model of a file; its meshes are made when a table for them is given.</summary>
    public PropModel(PropFile file, ShapeTable shapes, MeshTable? meshes, PropMatterTable matter, SolidMerge merge, int number)
    {
        File = file;
        _shapes = shapes;
        _meshes = meshes;
        _matter = matter;
        _merge = merge;
        _name = "Prop/" + number + "/";
        List<ModelGroup> groups = new List<ModelGroup>();
        ModelGroup root = Gather(-1, Array.Empty<int>());
        groups.Add(root);
        for (int i = 0; i < file.Parts.Length; i++)
        {
            if (file.Parts[i].Joint.Type != PropJointType.None)
            {
                ModelGroup moving = Gather(i, Array.Empty<int>());
                groups.Add(moving);
            }
        }

        Groups = groups.ToArray();
        float mass = 0;
        Bounds bounds = Bounds.Empty;
        for (int i = 0; i < Groups.Length; i++)
        {
            mass += Groups[i].Mass;
            Bounds box = Groups[i].Bounds;
            bounds = bounds.Include(new Bounds(box.Min + Groups[i].Origin, box.Max + Groups[i].Origin));
        }

        if (file.Mass > 0 && mass > 0)
        {
            _scale = file.Mass / mass;
        }

        for (int i = 0; i < Groups.Length; i++)
        {
            float least = MathF.Max(LeastMass, mass * _scale * LeastShare);
            Groups[i].Mass = MathF.Max(Groups[i].Mass * _scale, least);
        }

        Mass = MathF.Max(mass * _scale, LeastMass);
        Bounds = bounds;
    }

    /// <summary>The number of the moving group of a part in <see cref="Groups"/>; 0 for one of the prop itself.</summary>
    public int FindGroup(int part)
    {
        int moving = File.FindMoving(part);
        for (int i = 1; i < Groups.Length; i++)
        {
            if (Groups[i].Part == moving)
            {
                return i;
            }
        }

        return 0;
    }

    /// <summary>Whether some of it stands on when it is broken.</summary>
    public bool LeavesRest
    {
        get
        {
            return File.Break is not null && File.Break.Parts.Length > 0;
        }
    }

    /// <summary>What stands on once the parts that break are gone.</summary>
    public ModelGroup GetRest()
    {
        if (_rest is null)
        {
            _rest = Gather(-1, File.Break!.Parts);
            _rest.Mass = MathF.Max(_rest.Mass * _scale, LeastMass);
        }

        return _rest;
    }

    /// <summary>What it breaks into, cut when it is first asked for: the cells or parts of what stands still in it, then the parts that moved.</summary>
    public ModelGroup[] GetPieces()
    {
        if (_pieces is not null)
        {
            return _pieces;
        }

        PropBreak how = File.Break!;
        List<ModelGroup> pieces = new List<ModelGroup>();
        List<Solid> cells = new List<Solid>();
        PieceCutter cutter = new PieceCutter();
        cutter.Start(how.Seed);
        float heaviest = GetHeaviest(how);
        for (int i = 0; i < File.Parts.Length; i++)
        {
            bool breaks = File.FindMoving(i) < 0 && (how.Parts.Length == 0 || Array.IndexOf(how.Parts, i) >= 0);
            if (!breaks)
            {
                continue;
            }

            cells.Clear();
            float mass;
            Vector3 middle;
            Weigh(File.Parts[i].Shape, i, out mass, out middle);
            if (how.Type == PropBreakType.Cells)
            {
                int count = Math.Clamp((int)MathF.Round(how.Pieces * mass / heaviest), 1, how.Pieces);
                cutter.Cut(in File.Parts[i], how, count, cells);
            }
            else
            {
                Solid whole = File.Parts[i].Shape.Transform(in File.Parts[i].Place);
                cells.Add(whole);
            }

            float volume = MeasureAll(cells);
            for (int cell = 0; cell < cells.Count && pieces.Count < PropFile.MostPieces; cell++)
            {
                ModelGroup piece = MakePiece(cells[cell], i, mass * _scale / volume);
                pieces.Add(piece);
            }
        }

        if (!LeavesRest)
        {
            for (int i = 1; i < Groups.Length; i++)
            {
                pieces.Add(Groups[i]);
            }
        }

        _pieces = pieces.ToArray();
        return _pieces;
    }

    /// <summary>Lets go of the meshes and the shapes, once no prop is drawn with them; bodies keep a shape until they go.</summary>
    public void Release()
    {
        for (int i = 0; i < _made.Count; i++)
        {
            _made[i].Mesh?.Dispose();
            _shapes.Release(_made[i].Shape);
        }

        _made.Clear();
    }

    // Of the parts that break: it is cut into as many pieces as the file says, a lighter one into fewer.
    private float GetHeaviest(PropBreak how)
    {
        float heaviest = LeastPiece;
        for (int i = 0; i < File.Parts.Length; i++)
        {
            if (File.FindMoving(i) < 0 && (how.Parts.Length == 0 || Array.IndexOf(how.Parts, i) >= 0))
            {
                float mass;
                Vector3 middle;
                Weigh(File.Parts[i].Shape, i, out mass, out middle);
                heaviest = MathF.Max(heaviest, mass);
            }
        }

        return heaviest;
    }

    private static float MeasureAll(List<Solid> solids)
    {
        float sum = 0;
        for (int i = 0; i < solids.Count; i++)
        {
            float volume;
            float area;
            Vector3 middle;
            PropShapes.Measure(solids[i], out volume, out area, out middle);
            sum += volume;
        }

        return MathF.Max(sum, 1e-9f);
    }

    private ModelGroup MakePiece(Solid solid, int part, float density)
    {
        ModelGroup piece = new ModelGroup();
        float volume;
        float area;
        Vector3 middle;
        PropShapes.Measure(solid, out volume, out area, out middle);
        piece.Origin = middle;
        piece.Matter = GetMatterRow(part);
        piece.Mass = MathF.Max(volume * density, LeastPiece);
        piece.Volume = volume;
        Matrix4x4 back = Matrix4x4.CreateTranslation(-middle);
        piece.Solids = new Solid[] { solid.Transform(in back) };
        int[] looks = new int[] { File.Parts[part].Look };
        Finish(piece, looks, null, _name + "Piece/" + _made.Count);
        return piece;
    }

    // The parts that move as one with the part, or with the prop itself, without those left out.
    private ModelGroup Gather(int moving, int[] without)
    {
        ModelGroup group = new ModelGroup();
        group.Part = moving;
        group.Matter = GetMatterRow(moving);
        if (moving >= 0)
        {
            group.Origin = File.Parts[moving].Joint.Point;
            if (File.Parts[moving].Joint.Type == PropJointType.Slider)
            {
                group.Origin = File.Parts[moving].Place.Translation;
            }
        }

        Matrix4x4 back = Matrix4x4.CreateTranslation(-group.Origin);
        List<Solid> solids = new List<Solid>();
        List<int> looks = new List<int>();
        List<bool> touched = new List<bool>();
        Vector3 moment = Vector3.Zero;
        for (int i = 0; i < File.Parts.Length; i++)
        {
            if (File.FindMoving(i) != moving || Array.IndexOf(without, i) >= 0)
            {
                continue;
            }

            Matrix4x4 place = File.Parts[i].Place * back;
            Solid solid = File.Parts[i].Shape.Transform(in place);
            solids.Add(solid);
            looks.Add(File.Parts[i].Look);
            touched.Add(File.Parts[i].IsSolid);
            float mass;
            Vector3 middle;
            Weigh(solid, i, out mass, out middle);
            group.Mass += mass;
            group.Volume += GetWater(solid, i);
            moment += middle * mass;
        }

        group.Solids = solids.ToArray();
        Finish(group, looks.ToArray(), touched, _name + _made.Count);
        if (group.Mass > 0 && !group.Shape.IsNone)
        {
            group.CenterOffset = (moment / group.Mass) - _shapes.GetCenterOfMass(group.Shape);
        }

        return group;
    }

    private float GetWater(Solid solid, int part)
    {
        Vector2[] outline = File.Parts[part].Lathe;
        float volume = 0;
        if (File.Parts[part].Wall <= 0)
        {
            float area;
            Vector3 middle;
            PropShapes.Measure(solid, out volume, out area, out middle);
            return volume;
        }

        for (int i = 0; i + 1 < outline.Length; i++)
        {
            float low = outline[i].X;
            float high = outline[i + 1].X;
            volume += MathF.PI / 3 * ((low * low) + (low * high) + (high * high)) * (outline[i + 1].Y - outline[i].Y);
        }

        return volume;
    }

    private void Weigh(Solid solid, int part, out float mass, out Vector3 middle)
    {
        float volume;
        float area;
        PropShapes.Measure(solid, out volume, out area, out middle);
        PropMatter matter = GetMatter(part);
        mass = matter.Density * volume;
        bool isHollow = File.Parts[part].Wall > 0;
        if (matter.Thickness > 0 && !isHollow)
        {
            mass = MathF.Min(mass, matter.Density * area * matter.Thickness);
        }
    }

    // Its mesh, a run of triangles for each look, and its shape: a hull a solid.
    private void Finish(ModelGroup group, int[] looks, List<bool>? touched, string name)
    {
        List<ShapeHandle> hulls = new List<ShapeHandle>();
        for (int i = 0; i < group.Solids.Length; i++)
        {
            group.Bounds = group.Bounds.Include(group.Solids[i].GetBounds());
            if (touched is null || touched[i])
            {
                ShapeHandle hull = _shapes.AddHull(group.Solids[i].Points);
                hulls.Add(hull);
            }
        }

        if (hulls.Count == 1)
        {
            group.Shape = hulls[0];
        }
        else if (hulls.Count > 1)
        {
            Transform[] places = new Transform[hulls.Count];
            Array.Fill(places, Transform.Identity);
            group.Shape = _shapes.AddCompound(hulls.ToArray(), places);
            for (int i = 0; i < hulls.Count; i++)
            {
                _shapes.Release(hulls[i]);
            }
        }

        _made.Add(group);
        List<int> slots = new List<int>();
        for (int i = 0; i < looks.Length; i++)
        {
            if (!slots.Contains(looks[i]))
            {
                slots.Add(looks[i]);
            }
        }

        group.Slots = slots.ToArray();
        if (_meshes is null || group.Solids.Length == 0)
        {
            return;
        }

        _merge.Clear();
        for (int slot = 0; slot < group.Slots.Length; slot++)
        {
            for (int i = 0; i < group.Solids.Length; i++)
            {
                if (looks[i] == group.Slots[slot])
                {
                    _merge.Append(group.Solids[i]);
                }
            }

            _merge.EndRun();
        }

        MeshData data = _merge.ToMeshData();
        group.Mesh = _meshes.Add(name, in data);
    }

    private int GetMatterRow(int part)
    {
        if (part >= 0 && File.Parts[part].Matter >= 0)
        {
            return File.Parts[part].Matter;
        }

        return File.Matter;
    }

    private PropMatter GetMatter(int part)
    {
        int row = GetMatterRow(part);
        return _matter.Get(row);
    }
}
