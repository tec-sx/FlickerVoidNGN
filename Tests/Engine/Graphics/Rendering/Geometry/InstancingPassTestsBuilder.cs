using System.Numerics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Scene;

namespace Straylight.Engine.Graphics.Tests.Rendering.Geometry;

/// <summary>
/// A batch of posts a metre high seen level from the south by a camera 4 metres high and wide whose middle is half a metre up, 16
/// pixels a metre, drawn with the master that sways; a post is one card a fifth of a metre wide of as many levels of detail as are asked for.
/// </summary>
internal sealed class InstancingPassTestsBuilder : IDisposable
{
    public const float PixelsPerMetre = RendererTestsBuilder.Size / 4f;

    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();
    private readonly List<Material> _materials = new List<Material>();

    public Renderer Renderer { get; private set; } = null!;

    public InstanceBatches Batches
    {
        get
        {
            return _builder.Scene.InstanceBatches;
        }
    }

    public RenderScene Scene
    {
        get
        {
            return _builder.Scene;
        }
    }

    public InstancingPassTestsBuilder Build()
    {
        Renderer = _builder.Build();
        Renderer.Mood.Ambient = 1;
        Renderer.Mood.FogWind = Vector3.UnitX;
        Renderer.Mood.Wind = 0;
        Renderer.Mood.WindGust = 0;
        Look(4);
        return this;
    }

    /// <summary>Looks north at the posts through a view so many metres high.</summary>
    public void Look(float height)
    {
        CameraSetup camera = CameraSetup.FromPose(CameraProjection.Orthographic(height, 0.1f, 50), new Vector3(0, 0.5f, 10), Quaternion.Identity);
        _builder.Scene.CameraCount = 0;
        _builder.Scene.AddCamera(camera);
    }

    /// <summary>A post at each place, whose top goes along with the wind whole.</summary>
    public int AddPosts(int levels, params Vector3[] places)
    {
        Vector3[] corners = new Vector3[] { new Vector3(-0.1f, 0, 0), new Vector3(-0.1f, 1, 0), new Vector3(0.1f, 1, 0), new Vector3(0.1f, 0, 0) };
        VertexAttributes[] attributes = new VertexAttributes[4];
        VertexSway[] sway = new VertexSway[4];
        for (int corner = 0; corner < 4; corner++)
        {
            attributes[corner] = new VertexAttributes(Vector3.UnitZ, new Vector2(corner / 2, corner % 2));
            sway[corner] = new VertexSway(corners[corner].Y, 0, 0, 1);
        }

        MeshPart[] parts = new MeshPart[levels];
        int[] levelParts = new int[levels];
        int[] starts = new int[levels + 1];
        for (int level = 0; level < levels; level++)
        {
            parts[level] = new MeshPart(0, 6, 0, 4);
            levelParts[level] = level;
            starts[level + 1] = level + 1;
        }

        MeshData data = new MeshData();
        data.Positions = corners;
        data.Attributes = attributes;
        data.Sway = sway;
        data.Indices = new uint[] { 0, 1, 2, 0, 2, 3 };
        data.Parts = parts;
        data.LevelParts = levelParts;
        data.LevelStarts = starts;
        Mesh mesh = _builder.Graphics.Meshes.Add("Posts " + Batches.Count, data);
        Material material = _builder.Resources.Load<Material>("Engine/Rendering/Materials/Leaves.slmat");
        _materials.Add(material);
        int row = _builder.AddBatch(mesh.Handle, Batches.Count + 1, 1, places);
        MaterialHandle[] handles = new MaterialHandle[levels];
        Array.Fill(handles, material.Handle);
        Batches.SetMaterials(row, handles);
        return row;
    }

    /// <summary>Draws the scene and gives the mean column, in metres from the middle, of the pixels drawn at a height; NaN for none.</summary>
    public float DrawAndFind(float height)
    {
        uint[] pixels = _builder.Render();
        int row = (int)((RendererTestsBuilder.Size / 2) - ((height - 0.5f) * PixelsPerMetre));
        float sum = 0;
        int count = 0;
        for (int x = 0; x < RendererTestsBuilder.Size; x++)
        {
            if (RendererTestsBuilder.Green(RendererTestsBuilder.Pixel(pixels, x, row)) > 20)
            {
                sum += x + 0.5f;
                count++;
            }
        }

        return ((sum / count) - (RendererTestsBuilder.Size / 2)) / PixelsPerMetre;
    }

    /// <summary>The pixels drawn in all.</summary>
    public int DrawAndCount()
    {
        uint[] pixels = _builder.Render();
        int count = 0;
        for (int index = 0; index < pixels.Length; index++)
        {
            if (RendererTestsBuilder.Green(pixels[index]) > 20)
            {
                count++;
            }
        }

        return count;
    }

    public void Render()
    {
        _builder.Render();
    }

    public void Dispose()
    {
        for (int index = 0; index < _materials.Count; index++)
        {
            _materials[index].Dispose();
        }

        _builder.Dispose();
    }
}
