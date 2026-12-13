using System.Numerics;

using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Pipelines;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.Materials;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;
using FlickerVoid.EngineLegacy.Runtime.Geometry;

namespace FlickerVoid.EngineLegacy.Rendering.Shadows;

/// <summary>
/// Draws the depth of every mesh into the shadow atlas, once per shadow view it is in, leaving the atlas ready to sample; parts in a
/// cutout material leave out their holes, and a batch's part in a view draws all its copies at once. A tile keeps what it drew while
/// its view and the casters in it stay the same: still casters are drawn into a second atlas only when they change, and copied into
/// the sampled one under the posed casters, which move with their pose and are drawn anew each frame they are in the tile. A view
/// that only slid sideways by whole texels, as the sun's does when it follows the camera, scrolls its tile: what was drawn moves
/// with it and only the newly shown strips are drawn.
/// </summary>
internal sealed class ShadowRenderer : IDisposable
{
    private const string ShaderName = "Shadow";

    /// <summary>How far from a whole texel a view may slide and still scroll its tile.</summary>
    private const float ScrollSnap = 1f / 64;

    private readonly IPipeline _solid;
    private readonly IPipeline _cutout;
    private readonly ITexture _still;
    private readonly ITexture _scratch;
    private readonly Dictionary<ShadowTile, KeptTile> _kept = [];
    private HashSet<ShadowTile> _posed = [];
    private HashSet<ShadowTile> _wasPosed = [];
    private readonly List<TileWork> _work = [];

    public ShadowRenderer(IGraphicsDevice device, ShaderLibrary shaders)
    {
        _solid = CreatePipeline(device, shaders, "PixelMain", "Shadow");
        _cutout = CreatePipeline(device, shaders, "CutoutMain", "Shadow cutout");
        TextureDescription atlasDescription = new(ShadowAtlas.Size, ShadowAtlas.Size, SceneRenderer.DepthFormat, TextureUsage.DepthStencil | TextureUsage.ShaderRead | TextureUsage.CopyDestination)
        {
            Name = "Shadow atlas",
        };
        Atlas = device.CreateTexture(atlasDescription);
        TextureDescription stillDescription = atlasDescription with { Usage = TextureUsage.DepthStencil | TextureUsage.CopySource | TextureUsage.CopyDestination, Name = "Still shadow atlas" };
        _still = device.CreateTexture(stillDescription);
        TextureDescription scratchDescription = atlasDescription with
        {
            Width = ShadowAtlas.SunTileSize,
            Height = ShadowAtlas.SunTileSize,
            Usage = TextureUsage.DepthStencil | TextureUsage.CopySource | TextureUsage.CopyDestination,
            Name = "Shadow scroll scratch",
        };
        _scratch = device.CreateTexture(scratchDescription);
    }

    public ITexture Atlas { get; }

    /// <summary>
    /// The box a posed part stays in, as it has none of its own: its rest pose's box grown by the box's own size on every side, as a
    /// pose bends a part about its joints.
    /// </summary>
    public static Bounds PosedBounds(in MeshDraw draw)
    {
        Bounds rest = draw.Part.Bounds.Transform(draw.World);
        return PosedBounds(rest);
    }

    /// <summary>The box a posed part stays in, from its rest pose's box in the world, grown by its own size on every side.</summary>
    public static Bounds PosedBounds(in Bounds rest)
    {
        Vector3 size = rest.Max - rest.Min;
        float reach = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
        Vector3 grow = new(reach);
        return new Bounds(rest.Min - grow, rest.Max + grow);
    }

    /// <summary>Draws the views' depth; <paramref name="frameBuffer"/> holds the draws' records, which cutout parts read.</summary>
    public void Draw(ICommandList commands, uint frameBuffer, IReadOnlyList<ShadowView> views, IReadOnlyList<MeshDraw> draws, RenderStatistics statistics)
    {
        PlanTiles(views, draws, statistics);
        Scroll(commands);
        DrawStill(commands, frameBuffer, draws, statistics);
        CopyStill(commands);
        DrawPosed(commands, frameBuffer, draws, statistics);
        commands.Barrier(Atlas, ResourceState.ShaderRead);
        (_wasPosed, _posed) = (_posed, _wasPosed);
    }

    public void Dispose()
    {
        _scratch.Dispose();
        _still.Dispose();
        Atlas.Dispose();
        _cutout.Dispose();
        _solid.Dispose();
    }

    private static IPipeline CreatePipeline(IGraphicsDevice device, ShaderLibrary shaders, string pixelShader, string name)
    {
        GraphicsPipelineDescription description = new()
        {
            VertexShader = shaders.Load(ShaderName, "VertexMain"),
            PixelShader = shaders.Load(ShaderName, pixelShader),
            ColorFormats = [],
            DepthFormat = SceneRenderer.DepthFormat,
            Depth = new DepthState(Test: true, Write: true),

            // Rooms are often single-sided, so back faces cast shadows too.
            CullMode = CullMode.None,
            Name = name,
        };
        return device.CreateGraphicsPipeline(description);
    }

    /// <summary>Whether the caster is drawn anew in every frame, over the still ones: a posed part, or one without a box.</summary>
    private static bool IsPosed(in MeshDraw draw) => draw.Posed || draw.Bounds is null;

    private static bool Casts(in MeshDraw draw)
    {
        // Light passes through glass, and a batch with a shadow mesh casts through that alone.
        if ((draw.Flags & MeshFlags.OutlineOnly) != 0 || draw.Material.Transparent)
        {
            return false;
        }

        bool replaced = draw.Instanced is { Batch.ShadowMesh.Length: > 0 } && (draw.Flags & MeshFlags.ShadowMap) == 0;
        return !replaced;
    }

    /// <summary>
    /// Which tiles draw their still casters again, which scroll, which are copied and which have posed casters, by what is in each
    /// view and how it moved.
    /// </summary>
    private void PlanTiles(IReadOnlyList<ShadowView> views, IReadOnlyList<MeshDraw> draws, RenderStatistics statistics)
    {
        _work.Clear();
        _posed.Clear();
        foreach (ShadowView view in views)
        {
            Frustum frustum = new(view.ViewProjection);
            int casters = Survey(frustum, draws, out bool posed);
            bool stale = true;
            bool scrolled = false;
            int scrollX = 0;
            int scrollY = 0;
            if (_kept.TryGetValue(view.Tile, out KeptTile kept))
            {
                if (kept.ViewProjection == view.ViewProjection)
                {
                    stale = kept.Casters != casters;
                }
                else if (TryScroll(kept.ViewProjection, view.ViewProjection, view.Tile.Size, out scrollX, out scrollY))
                {
                    // What was drawn holds only while the casters it showed are as they were.
                    Frustum before = new(kept.ViewProjection);
                    scrolled = Survey(before, draws, out _) == kept.Casters;
                    stale = !scrolled;
                }
            }

            _kept[view.Tile] = new KeptTile(casters, view.ViewProjection);
            if (posed)
            {
                _posed.Add(view.Tile);
            }

            bool copy = stale || scrolled || posed || _wasPosed.Contains(view.Tile);
            _work.Add(new TileWork(view, frustum, stale, scrolled, scrollX, scrollY, copy, posed));
            if (stale)
            {
                statistics.ShadowTilesDrawn++;
            }
            else if (scrolled)
            {
                statistics.ShadowTilesScrolled++;
            }
            else
            {
                statistics.ShadowTilesKept++;
            }
        }
    }

    /// <summary>The hash of the still casters in the frustum, and whether a posed caster may reach into it.</summary>
    private static int Survey(in Frustum frustum, IReadOnlyList<MeshDraw> draws, out bool posed)
    {
        HashCode still = new();
        posed = false;
        for (int index = 0; index < draws.Count; index++)
        {
            MeshDraw draw = draws[index];
            if (!Casts(draw))
            {
                continue;
            }

            if (IsPosed(draw))
            {
                Bounds reach = draw.Bounds ?? PosedBounds(draw);
                posed |= frustum.Intersects(reach);
                continue;
            }

            if (frustum.Intersects(draw.Bounds!.Value))
            {
                AddCaster(ref still, draw);
            }
        }

        return still.ToHashCode();
    }

    /// <summary>
    /// How many texels the tile's contents move, right and down, when an orthographic view only slid sideways by whole texels; false
    /// for any other change, which draws the tile anew.
    /// </summary>
    private static bool TryScroll(in Matrix4x4 before, in Matrix4x4 after, int size, out int x, out int y)
    {
        x = 0;
        y = 0;
        Matrix4x4 slid = after;
        slid.M41 = before.M41;
        slid.M42 = before.M42;
        bool orthographic = before.M14 == 0 && before.M24 == 0 && before.M34 == 0 && before.M44 == 1;
        if (!orthographic || slid != before)
        {
            return false;
        }

        // Clip x runs right across the tile and clip y up it, while texels count down.
        float half = size / 2f;
        float shiftX = (after.M41 - before.M41) * half;
        float shiftY = (before.M42 - after.M42) * half;
        x = (int)MathF.Round(shiftX);
        y = (int)MathF.Round(shiftY);
        bool whole = MathF.Abs(shiftX - x) <= ScrollSnap && MathF.Abs(shiftY - y) <= ScrollSnap;
        return whole && Math.Abs(x) < size && Math.Abs(y) < size;
    }

    private static void AddCaster(ref HashCode still, in MeshDraw draw)
    {
        still.Add(draw.Mesh);
        still.Add(draw.Part);
        still.Add(draw.World);
        still.Add(draw.Material);
        if (draw.Instanced is { } instanced)
        {
            still.Add(instanced.Batch);
            still.Add(instanced.Batch.Version);
            still.Add(instanced.Batch.Count);
            still.Add(instanced.Batch.MinScale);
            still.Add(instanced.Batch.MaxScale);
        }
    }

    /// <summary>Moves what the scrolling tiles drew by their scroll, through the scratch texture, as a texture can't copy onto itself.</summary>
    private void Scroll(ICommandList commands)
    {
        foreach (TileWork work in _work)
        {
            if (!work.Scrolled)
            {
                continue;
            }

            ShadowTile tile = work.View.Tile;
            int width = tile.Size - Math.Abs(work.ScrollX);
            int height = tile.Size - Math.Abs(work.ScrollY);
            int fromX = tile.X + Math.Max(0, -work.ScrollX);
            int fromY = tile.Y + Math.Max(0, -work.ScrollY);
            int toX = tile.X + Math.Max(0, work.ScrollX);
            int toY = tile.Y + Math.Max(0, work.ScrollY);
            commands.Barrier(_still, ResourceState.CopySource);
            commands.Barrier(_scratch, ResourceState.CopyDestination);
            commands.CopyTextureRegion(_still, fromX, fromY, _scratch, 0, 0, width, height);
            commands.Barrier(_scratch, ResourceState.CopySource);
            commands.Barrier(_still, ResourceState.CopyDestination);
            commands.CopyTextureRegion(_scratch, 0, 0, _still, toX, toY, width, height);
        }
    }

    private void DrawStill(ICommandList commands, uint frameBuffer, IReadOnlyList<MeshDraw> draws, RenderStatistics statistics)
    {
        bool begun = false;
        foreach (TileWork work in _work)
        {
            if (!work.Stale && !work.Scrolled)
            {
                continue;
            }

            if (!begun)
            {
                commands.Barrier(_still, ResourceState.DepthWrite);
                commands.BeginRendering([], new DepthTarget(_still, LoadAction.Load));
                begun = true;
            }

            ShadowTile tile = work.View.Tile;
            if (work.Stale)
            {
                SetTile(commands, tile);
                commands.ClearDepth(tile.X, tile.Y, tile.Size, tile.Size);
                DrawCasters(commands, frameBuffer, work.View, work.Frustum, draws, statistics, posed: false);
                continue;
            }

            // The columns and rows the scroll uncovered, on the side the view slid toward.
            int columns = Math.Abs(work.ScrollX);
            int rows = Math.Abs(work.ScrollY);
            int column = work.ScrollX > 0 ? 0 : tile.Size - columns;
            int row = work.ScrollY > 0 ? 0 : tile.Size - rows;
            DrawStrip(commands, frameBuffer, work.View, column, 0, columns, tile.Size, draws, statistics);
            DrawStrip(commands, frameBuffer, work.View, 0, row, tile.Size, rows, draws, statistics);
        }

        if (begun)
        {
            commands.EndRendering();
        }
    }

    /// <summary>Clears and draws one strip of a tile, in texels from the tile's top left, drawing only the casters in it.</summary>
    private void DrawStrip(ICommandList commands, uint frameBuffer, ShadowView view, int x, int y, int width, int height, IReadOnlyList<MeshDraw> draws, RenderStatistics statistics)
    {
        if (width == 0 || height == 0)
        {
            return;
        }

        ShadowTile tile = view.Tile;
        commands.SetViewport(new Viewport(tile.X, tile.Y, tile.Size, tile.Size));
        commands.SetScissor(tile.X + x, tile.Y + y, width, height);
        commands.ClearDepth(tile.X + x, tile.Y + y, width, height);

        // The strip's own frustum: its rectangle of clip space stretched over the whole of it.
        float size = tile.Size;
        float left = (2 * x / size) - 1;
        float right = (2 * (x + width) / size) - 1;
        float bottom = 1 - (2 * (y + height) / size);
        float top = 1 - (2 * y / size);
        Matrix4x4 stretch = Matrix4x4.Identity;
        stretch.M11 = 2 / (right - left);
        stretch.M41 = -(right + left) / (right - left);
        stretch.M22 = 2 / (top - bottom);
        stretch.M42 = -(top + bottom) / (top - bottom);
        Frustum strip = new(view.ViewProjection * stretch);
        DrawCasters(commands, frameBuffer, view, strip, draws, statistics, posed: false);
    }

    private void CopyStill(ICommandList commands)
    {
        bool begun = false;
        foreach (TileWork work in _work)
        {
            if (!work.Copy)
            {
                continue;
            }

            if (!begun)
            {
                commands.Barrier(_still, ResourceState.CopySource);
                commands.Barrier(Atlas, ResourceState.CopyDestination);
                begun = true;
            }

            ShadowTile tile = work.View.Tile;
            commands.CopyTextureRegion(_still, Atlas, tile.X, tile.Y, tile.Size, tile.Size);
        }
    }

    private void DrawPosed(ICommandList commands, uint frameBuffer, IReadOnlyList<MeshDraw> draws, RenderStatistics statistics)
    {
        bool begun = false;
        foreach (TileWork work in _work)
        {
            if (!work.Posed)
            {
                continue;
            }

            if (!begun)
            {
                commands.Barrier(Atlas, ResourceState.DepthWrite);
                commands.BeginRendering([], new DepthTarget(Atlas, LoadAction.Load));
                begun = true;
            }

            SetTile(commands, work.View.Tile);
            DrawCasters(commands, frameBuffer, work.View, work.Frustum, draws, statistics, posed: true);
        }

        if (begun)
        {
            commands.EndRendering();
        }
    }

    private static void SetTile(ICommandList commands, ShadowTile tile)
    {
        commands.SetViewport(new Viewport(tile.X, tile.Y, tile.Size, tile.Size));
        commands.SetScissor(tile.X, tile.Y, tile.Size, tile.Size);
    }

    /// <summary>Draws the view's still casters or its posed ones, those in the frustum given.</summary>
    private void DrawCasters(ICommandList commands, uint frameBuffer, ShadowView view, in Frustum frustum, IReadOnlyList<MeshDraw> draws, RenderStatistics statistics, bool posed)
    {
        IPipeline? current = null;
        for (int index = 0; index < draws.Count; index++)
        {
            MeshDraw draw = draws[index];
            if (!Casts(draw) || IsPosed(draw) != posed)
            {
                continue;
            }

            Bounds bounds = draw.Bounds ?? PosedBounds(draw);
            if (!frustum.Intersects(bounds))
            {
                statistics.ShadowCulled++;
                continue;
            }

            statistics.ShadowDrawn++;
            IPipeline pipeline = draw.Material.Cutout ? _cutout : _solid;
            if (!ReferenceEquals(pipeline, current))
            {
                commands.SetPipeline(pipeline);
                current = pipeline;
            }

            uint copies = SceneConstants.None;
            int instances = 1;
            if (draw.Instanced is { } instanced)
            {
                copies = instanced.Copies.BindlessIndex;
                instances = instanced.Batch.Count;
            }
            else if (draw.SkinnedCopies is { } skinnedCopies)
            {
                copies = skinnedCopies.Copies.BindlessIndex;
                instances = skinnedCopies.Count;
            }

            ShadowConstants constants = new(draw.World * view.ViewProjection, draw.Vertices.BindlessIndex, frameBuffer, (uint)index, copies);
            commands.SetIndexBuffer(draw.Part.Indices, IndexFormat.UInt32);
            commands.PushConstants(constants);
            commands.DrawIndexed(draw.Part.IndexCount, instances);
        }
    }

    /// <summary>
    /// What a shadow view does this frame: draw its still casters again or scroll them (right and down by texels), copy them into the
    /// sampled atlas, draw posed casters over them.
    /// </summary>
    private readonly record struct TileWork(ShadowView View, Frustum Frustum, bool Stale, bool Scrolled, int ScrollX, int ScrollY, bool Copy, bool Posed);

    /// <summary>What a tile holds: the hash of the still casters it drew, and the view it drew them from.</summary>
    private readonly record struct KeptTile(int Casters, Matrix4x4 ViewProjection);
}
