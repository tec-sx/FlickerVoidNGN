using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Framework.Elements;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics;
using Straylight.Framework.Painting;

namespace Straylight.Framework.UI.Screens;

/// <summary>
/// What a screen in the world is drawn with: its views' drawing, copied with smaller sizes of it into a texture for the distance, the
/// material that shows it and the flat mesh it lies on, which comes into the scene once there is something to see.
/// </summary>
internal sealed class ScreenPicture : IDisposable
{
    private const string UsualMaterial = "Engine/Rendering/Masters/Glow.slmaster";

    // A white of the views is as bright as white paint in full light, a little more, so it shines at night and washes out by day.
    private const string UsualGlow = "1.5";

    private readonly GraphicsManager _graphics;
    private readonly RenderManager _render;
    private readonly string _name;
    private readonly GpuTexture _shown;
    private readonly Texture _texture;
    private readonly Mesh _mesh;
    private readonly Material _material;
    private PaintSurface? _surface;
    private bool _isDrawn;
    private bool _isInScene;

    /// <summary>Throws an <see cref="Services.Resources.ResourceException"/> when the material it is drawn as can't be read.</summary>
    public ScreenPicture(GraphicsManager graphics, RenderManager render, string name, string material, Vector2 size, int width, int height)
    {
        _graphics = graphics;
        _render = render;
        _name = name;
        int levels = TextureDescription.CountMipLevels(width, height);
        TextureUsage usage = TextureUsage.ShaderRead | TextureUsage.CopyDestination | TextureUsage.CopySource;
        TextureDescription description = new TextureDescription(width, height, PixelFormat.Rgba8UNormSrgb, usage, levels);
        description.Name = name;
        _shown = graphics.Device.CreateTexture(description);
        _texture = graphics.Textures.Add(name, _shown);
        MaterialFile values = new MaterialFile();
        values.Parent = material;
        if (material.Length == 0)
        {
            values.Parent = UsualMaterial;
            values.Parameters.Add("glow", JsonElement.Parse(UsualGlow));
        }

        values.Parameters.Add("texture", JsonElement.Parse("\"" + name + "\""));
        try
        {
            _material = graphics.Materials.Add(name + MaterialFile.Extension, values);
        }
        catch
        {
            _texture.Dispose();
            throw;
        }

        _mesh = AddMesh(size);
    }

    /// <summary>Draws the views again where they look different, in the frame's commands, before the world is drawn; whether anything was.</summary>
    public bool Draw(CommandList commands, PaintRenderer renderer, ViewScreen views, int slot)
    {
        if (_surface == null)
        {
            _surface = new PaintSurface(renderer, _name);
        }

        TextureDescription size = _shown.Description;
        GpuTexture drawing = _surface.Draw(commands, size.Width, size.Height, views.List, views.Live, slot);
        if (!_surface.Drew)
        {
            return false;
        }

        // The same colours read as what they are, so the smaller sizes and the light mix them rightly.
        commands.Barrier(drawing, ResourceState.CopySource);
        commands.Barrier(_shown, ResourceState.CopyDestination);
        commands.CopyTexture(drawing, _shown);
        commands.FillMipLevels(_shown);
        commands.Barrier(drawing, ResourceState.ShaderRead);
        commands.Barrier(_shown, ResourceState.ShaderRead);
        _isDrawn = true;
        return true;
    }

    /// <summary>Puts the mesh into the scene once its picture was drawn.</summary>
    public void Show(Entity entity)
    {
        if (_isDrawn && !_isInScene)
        {
            _isInScene = true;
            Material[] materials = new Material[] { _material };
            _render.Meshes.AddOwned(entity, _mesh, materials, MeshFlags.None);
        }
    }

    /// <summary>Takes the mesh out of the scene again.</summary>
    public void Hide(Entity entity)
    {
        if (_isInScene)
        {
            _isInScene = false;
            _render.Meshes.Remove(entity);
        }
    }

    public void Dispose()
    {
        if (_surface != null)
        {
            _surface.Dispose();
        }

        _mesh.Dispose();
        _material.Dispose();
        _texture.Dispose();
    }

    // Two triangles across and up from the entity's middle, facing the way it does.
    private Mesh AddMesh(Vector2 size)
    {
        Vector2 half = size * 0.5f;
        Vector3[] positions = new Vector3[4];
        positions[0] = new Vector3(-half.X, half.Y, 0);
        positions[1] = new Vector3(half.X, half.Y, 0);
        positions[2] = new Vector3(half.X, -half.Y, 0);
        positions[3] = new Vector3(-half.X, -half.Y, 0);
        VertexAttributes[] attributes = new VertexAttributes[4];
        attributes[0] = new VertexAttributes(Vector3.UnitZ, new Vector2(0, 0));
        attributes[1] = new VertexAttributes(Vector3.UnitZ, new Vector2(1, 0));
        attributes[2] = new VertexAttributes(Vector3.UnitZ, new Vector2(1, 1));
        attributes[3] = new VertexAttributes(Vector3.UnitZ, new Vector2(0, 1));
        uint[] indices = new uint[] { 0, 1, 2, 0, 2, 3 };
        MeshPart[] parts = new MeshPart[1];
        parts[0] = new MeshPart(0, 6, 0, 4);
        MeshData data = default;
        data.Positions = positions;
        data.Attributes = attributes;
        data.Indices = indices;
        data.Parts = parts;
        return _graphics.Meshes.Add(_name, in data);
    }
}
