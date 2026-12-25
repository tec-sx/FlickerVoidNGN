using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Water.Bodies;
using Straylight.Extensions.Water.Looks;
using Straylight.Framework;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Extensions.Water;

/// <summary>Hands each body's surface to the renderer: its mesh, the picture of its flow, foam and depth, its look and its waves.</summary>
internal sealed class WaterDrawing
{
    // The sea's finest cells carry waves a quarter of the shortest of the look's: half its median length.
    private const float CellsAWavelength = 8;
    private const float LeastSeaCell = 0.25f;
    private const float MostSeaCell = 2;
    private const float SeaReach = 30000;

    private readonly GraphicsManager _graphics;
    private readonly RenderScene _scene;
    private readonly MeshPart[] _part = new MeshPart[1];

    public WaterDrawing(Game game)
    {
        _graphics = game.Engine.Graphics!;
        _scene = game.Graphics!.GetScene(RenderLayers.World);
    }

    /// <summary>The clock the renderer moves the water by.</summary>
    public double Time
    {
        get
        {
            return _scene.Time;
        }
    }

    public static float GetSeaCell(WaterLook look)
    {
        return Math.Clamp(look.Wavelength / CellsAWavelength, LeastSeaCell, MostSeaCell);
    }

    /// <summary>Shows what was baked of the body.</summary>
    public void Take(WaterBody body, ReadOnlySpan<WaterBody> bodies)
    {
        WaterBakeJob job = body.Job;
        WaterMesh? mesh = job.Mesh;
        bool isSea = body.Shape.Type == WaterShapeType.Sea;
        float cell = GetSeaCell(body.Look);
        if (isSea && cell != body.MeshCell)
        {
            mesh = WaterMesh.OfSea(cell);
            body.MeshCell = cell;
        }

        job.Mesh = null;
        if (!isSea && (mesh is null || mesh.Indices.Length == 0))
        {
            // A lake with no hollow to stand in.
            Hide(body, bodies);
            return;
        }

        if (mesh is not null)
        {
            SendMesh(body, mesh);
        }

        SendMap(body, job);
        WaterSurfaces surfaces = _scene.Waters;
        if (body.SurfaceRow < 0)
        {
            WaterSurfaceType type = WaterSurfaceType.Sheet;
            if (body.Course is not null)
            {
                type = WaterSurfaceType.Ribbon;
            }
            else if (isSea)
            {
                type = WaterSurfaceType.Following;
            }

            body.SurfaceRow = surfaces.Add(type, body.Mesh!.Handle, in body.Box);
            if (body.SurfaceRow < 0)
            {
                return;
            }
        }

        int row = body.SurfaceRow;
        surfaces.Box[row] = body.Box;
        if (isSea)
        {
            Vector3 low = new Vector3(-SeaReach, body.Level - body.Reach, -SeaReach);
            Vector3 high = new Vector3(SeaReach, body.Level + body.Reach, SeaReach);
            surfaces.Box[row] = new Bounds(low, high);
        }

        surfaces.Level[row] = body.Level;
        surfaces.Waves[row] = body.Waves;
        surfaces.Look[row] = body.Look.Values;
        surfaces.Map[row] = body.Map!.Handle;
        surfaces.MapPlace[row] = PlaceMap(body);
    }

    public void Show(WaterBody body, float share, Vector2 drift)
    {
        int row = body.SurfaceRow;
        if (row >= 0)
        {
            _scene.Waters.Share[row] = share;
            _scene.Waters.Drift[row] = drift;
        }
    }

    public void Hide(WaterBody body, ReadOnlySpan<WaterBody> bodies)
    {
        if (body.SurfaceRow >= 0)
        {
            int moved = _scene.Waters.Remove(body.SurfaceRow);
            for (int i = 0; i < bodies.Length; i++)
            {
                if (moved >= 0 && bodies[i].SurfaceRow == moved)
                {
                    bodies[i].SurfaceRow = body.SurfaceRow;
                    break;
                }
            }
        }

        body.SurfaceRow = -1;
        body.Mesh?.Dispose();
        body.Map?.Dispose();
        body.Mesh = null;
        body.MeshCell = 0;
        body.Map = null;
    }

    private void SendMesh(WaterBody body, WaterMesh mesh)
    {
        _part[0] = new MeshPart(0, mesh.Indices.Length, 0, mesh.Positions.Length);
        _part[0].BaseColor = Vector4.One;
        MeshData data = new MeshData();
        data.Positions = mesh.Positions;
        data.Attributes = mesh.Attributes;
        data.Indices = mesh.Indices;
        data.Parts = _part;
        if (body.Mesh is null)
        {
            body.Mesh = _graphics.Meshes.Add(NameOf(body), in data);
            return;
        }

        _graphics.Meshes.Update(body.Mesh, in data);
    }

    private void SendMap(WaterBody body, WaterBakeJob job)
    {
        TextureDescription description = new TextureDescription(body.Bed!.Columns, body.Bed.Rows, PixelFormat.Rgba16Float, TextureUsage.ShaderRead);
        description.Name = NameOf(body);
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(job.Texels.AsSpan());
        GpuTexture contents = _graphics.Device.CreateTexture(in description, bytes);
        if (body.Map is null)
        {
            body.Map = _graphics.Textures.Add(NameOf(body), contents);
            return;
        }

        _graphics.Textures.Update(body.Map, contents);
    }

    // Each place of the grid stands in the middle of its texel.
    private static Vector4 PlaceMap(WaterBody body)
    {
        WaterBed bed = body.Bed!;
        if (body.Course is not null)
        {
            float step = body.Course.Step;
            float share = 2f / (bed.Rows - 1);
            return new Vector4(-step / 2, -1 - (share / 2), 1 / (step * bed.Columns), 1 / (share * bed.Rows));
        }

        WaterGrid grid = body.Grid!;
        return new Vector4(grid.X, grid.Z, 1 / (grid.Cell * grid.Columns), 1 / (grid.Cell * grid.Rows));
    }

    private static string NameOf(WaterBody body)
    {
        return "Water/" + body.Entity.Index.ToString(CultureInfo.InvariantCulture);
    }
}
