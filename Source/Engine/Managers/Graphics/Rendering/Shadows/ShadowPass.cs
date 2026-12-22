using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;
using Straylight.Engine.Managers.Graphics.Rendering.Geometry;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Engine.Managers.Graphics.Rendering.Skinning;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Rendering.Shadows;

/// <summary>
/// Draws the depth of the casters in each shadow view into its tile of the shadow atlas, leaving the atlas ready to sample; parts in
/// a cutout material leave out their holes. A tile keeps what it drew while its view and the casters in it stay the same: still
/// casters are drawn into a second atlas only when they change, and copied into the sampled one under the posed casters, which are
/// drawn anew each frame they are in the tile. A view that only slid sideways by whole texels, as the sun's does when it follows
/// the camera, scrolls its tile: what was drawn moves with it and only the newly shown strips are drawn.
/// </summary>
internal sealed class ShadowPass : IDisposable
{
    /// <summary>How far from a whole texel a view may slide and still scroll its tile.</summary>
    private const float ScrollSnap = 1f / 64;

    private const int TilesPerRow = ShadowAtlas.Size / ShadowAtlas.SmallestTileSize;
    private const int TileSlots = TilesPerRow * TilesPerRow;

    private readonly GpuPipeline _solid;
    private readonly GpuPipeline _cutout;
    private readonly GpuTexture _atlas;
    private readonly GpuTexture _still;
    private readonly GpuTexture _scratch;
    private readonly ColorTarget[] _noColors = Array.Empty<ColorTarget>();

    // What each tile holds, by the slot of its top left cell (a tile handed out anew says so, as its cells may have held others): whether it was drawn, the hash of the still casters it drew and the view it drew them from,
    // and whether posed casters were drawn over it this frame and the one before.
    private readonly bool[] _keptTile = new bool[TileSlots];
    private readonly int[] _keptCasters = new int[TileSlots];
    private readonly Matrix4x4[] _keptView = new Matrix4x4[TileSlots];
    private bool[] _posed = new bool[TileSlots];
    private bool[] _wasPosed = new bool[TileSlots];
    private TileWork[] _work = new TileWork[16];
    private int _workCount;

    public ShadowPass(GraphicsDevice device, ShaderLibrary shaders)
    {
        _solid = CreatePipeline(device, shaders, "PixelMain", "Shadow");
        _cutout = CreatePipeline(device, shaders, "CutoutMain", "Shadow cutout");
        TextureUsage kept = TextureUsage.DepthStencil | TextureUsage.CopySource | TextureUsage.CopyDestination;
        TextureDescription atlas = new TextureDescription(ShadowAtlas.Size, ShadowAtlas.Size, ScreenTargets.DepthFormat, TextureUsage.DepthStencil | TextureUsage.ShaderRead | TextureUsage.CopyDestination);
        atlas.Name = "Shadow atlas";
        _atlas = device.CreateTexture(atlas);
        TextureDescription still = new TextureDescription(ShadowAtlas.Size, ShadowAtlas.Size, ScreenTargets.DepthFormat, kept);
        still.Name = "Still shadow atlas";
        _still = device.CreateTexture(still);
        TextureDescription scratch = new TextureDescription(ShadowAtlas.SunTileSize, ShadowAtlas.SunTileSize, ScreenTargets.DepthFormat, kept);
        scratch.Name = "Shadow scroll scratch";
        _scratch = device.CreateTexture(scratch);
    }

    public GpuTexture Atlas
    {
        get { return _atlas; }
    }

    public void Execute(RenderContext context)
    {
        if (context.ShadowViewCount == 0)
        {
            return;
        }

        CommandList commands = context.Commands;
        PlanTiles(context);
        Scroll(commands);
        DrawStill(context);
        CopyStill(commands);
        DrawPosed(context);
        commands.Barrier(_atlas, ResourceState.ShaderRead);
        bool[] swapped = _wasPosed;
        _wasPosed = _posed;
        _posed = swapped;
    }

    public void Dispose()
    {
        _scratch.Dispose();
        _still.Dispose();
        _atlas.Dispose();
        _cutout.Dispose();
        _solid.Dispose();
    }

    private static GpuPipeline CreatePipeline(GraphicsDevice device, ShaderLibrary shaders, string pixelShader, string name)
    {
        ShaderBytecode vertex = shaders.Load("Shadow", "VertexMain");
        ShaderBytecode pixel = shaders.Load("Shadow", pixelShader);
        GraphicsPipelineDescription description = new GraphicsPipelineDescription(vertex, pixel, Array.Empty<PixelFormat>());
        description.DepthFormat = ScreenTargets.DepthFormat;
        description.Depth = new DepthState(true, true);

        // Rooms are often single-sided, so back faces cast shadows too.
        description.CullMode = CullMode.None;
        description.Name = name;
        return device.CreateGraphicsPipeline(description);
    }

    private static int SlotOf(in ShadowTile tile)
    {
        return ((tile.Y / ShadowAtlas.SmallestTileSize) * TilesPerRow) + (tile.X / ShadowAtlas.SmallestTileSize);
    }

    /// <summary>
    /// Which tiles draw their still casters again, which scroll, which are copied and which have posed casters, by what is in each
    /// view and how it moved.
    /// </summary>
    private void PlanTiles(RenderContext context)
    {
        Array.Clear(_posed);
        _workCount = 0;
        ReadOnlySpan<ShadowView> views = context.ShadowViews;
        RenderStatistics statistics = context.Statistics;
        for (int index = 0; index < views.Length; index++)
        {
            ShadowView view = views[index];
            int slot = SlotOf(view.Tile);
            Frustum frustum = new Frustum(view.ViewProjection);
            bool posed;
            int casters = Survey(context, view, frustum, out posed);
            bool stale = true;
            bool scrolled = false;
            int scrollX = 0;
            int scrollY = 0;
            if (_keptTile[slot] && !view.Fresh)
            {
                if (_keptView[slot] == view.ViewProjection)
                {
                    stale = _keptCasters[slot] != casters;
                }
                else if (TryScroll(_keptView[slot], view.ViewProjection, view.Tile.Size, out scrollX, out scrollY))
                {
                    // What was drawn holds only while the casters it showed are as they were.
                    Frustum before = new Frustum(_keptView[slot]);
                    bool posedBefore;
                    int castersBefore = Survey(context, view, before, out posedBefore);
                    scrolled = castersBefore == _keptCasters[slot];
                    stale = !scrolled;
                }
            }

            _keptTile[slot] = true;
            _keptCasters[slot] = casters;
            _keptView[slot] = view.ViewProjection;
            _posed[slot] = posed;
            TileWork work = new TileWork();
            work.View = index;
            work.Tile = view.Tile;
            work.Frustum = frustum;
            work.Stale = stale;
            work.Scrolled = scrolled;
            work.ScrollX = scrollX;
            work.ScrollY = scrollY;
            work.Copy = stale || scrolled || posed || _wasPosed[slot];
            work.Posed = posed;
            AddWork(work);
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

    private void AddWork(in TileWork work)
    {
        if (_workCount == _work.Length)
        {
            Array.Resize(ref _work, _work.Length * 2);
        }

        _work[_workCount] = work;
        _workCount++;
    }

    /// <summary>The hash of the still casters of the view's rows in the frustum, and whether a posed caster may reach into it.</summary>
    private static int Survey(RenderContext context, in ShadowView view, in Frustum frustum, out bool posed)
    {
        HashCode still = new HashCode();
        posed = false;
        DrawList draws = context.Draws;
        ReadOnlySpan<int> rows = context.CasterRows.Slice(view.FirstCaster, view.CasterCount);
        int[] firstDraw = context.RowFirstDraw;
        int[] drawCount = context.RowDrawCount;
        for (int index = 0; index < rows.Length; index++)
        {
            int row = rows[index];
            int end = firstDraw[row] + drawCount[row];
            for (int draw = firstDraw[row]; draw < end; draw++)
            {
                if (!draws.Casts[draw])
                {
                    continue;
                }

                if (draws.Posed[draw])
                {
                    posed = posed || frustum.Intersects(draws.Box[draw]);
                    continue;
                }

                if (frustum.Intersects(draws.Box[draw]))
                {
                    still.Add(draws.Mesh[draw].Value.Value);
                    still.Add(draws.Part[draw]);
                    still.Add(context.Scene.Meshes.World[row]);
                    still.Add(draws.Material[draw].Value.Value);
                }
            }
        }

        // Instanced skins move with their poses, so they are drawn every frame, as posed rows are.
        for (int draw = context.SkinDrawStart; draw < context.BatchDrawStart; draw++)
        {
            if (draws.Casts[draw])
            {
                posed = posed || frustum.Intersects(draws.Box[draw]);
            }
        }

        // Batches are still: their copies move only when their owner rewrites them, which moves their version on.
        InstanceBatches batches = context.Scene.InstanceBatches;
        ReadOnlySpan<BatchDraw> frameBatches = context.Batches;
        for (int draw = context.BatchDrawStart; draw < draws.Count; draw++)
        {
            if (!draws.Casts[draw] || !frustum.Intersects(draws.Box[draw]))
            {
                continue;
            }

            BatchDraw batch = frameBatches[draws.Batch[draw]];
            int row = batch.Row;
            still.Add(batches.Id[row]);
            still.Add(batches.Version[row]);
            still.Add(batch.CopyCount);
            still.Add(batch.Scales);
            still.Add(draws.Mesh[draw].Value.Value);
            still.Add(draws.Part[draw]);
            still.Add(draws.Material[draw].Value.Value);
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

    /// <summary>Moves what the scrolling tiles drew by their scroll, through the scratch texture, as a texture can't copy onto itself.</summary>
    private void Scroll(CommandList commands)
    {
        for (int index = 0; index < _workCount; index++)
        {
            TileWork work = _work[index];
            if (!work.Scrolled)
            {
                continue;
            }

            ShadowTile tile = work.Tile;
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

    private void DrawStill(RenderContext context)
    {
        CommandList commands = context.Commands;
        bool begun = false;
        for (int index = 0; index < _workCount; index++)
        {
            TileWork work = _work[index];
            if (!work.Stale && !work.Scrolled)
            {
                continue;
            }

            if (!begun)
            {
                commands.Barrier(_still, ResourceState.DepthWrite);
                DepthTarget depth = new DepthTarget(_still, LoadAction.Load);
                commands.BeginRendering(_noColors, depth);
                begun = true;
            }

            ShadowView view = context.ShadowViews[work.View];
            ShadowTile tile = view.Tile;
            if (work.Stale)
            {
                SetTile(commands, tile);
                commands.ClearDepth(tile.X, tile.Y, tile.Size, tile.Size);
                DrawCasters(context, view, work.Frustum, work.View, false);
                continue;
            }

            // The columns and rows the scroll uncovered, on the side the view slid toward.
            int columns = Math.Abs(work.ScrollX);
            int rows = Math.Abs(work.ScrollY);
            int column = tile.Size - columns;
            if (work.ScrollX > 0)
            {
                column = 0;
            }

            int row = tile.Size - rows;
            if (work.ScrollY > 0)
            {
                row = 0;
            }

            DrawStrip(context, view, work.View, column, 0, columns, tile.Size);
            DrawStrip(context, view, work.View, 0, row, tile.Size, rows);
        }

        if (begun)
        {
            commands.EndRendering();
        }
    }

    /// <summary>Clears and draws one strip of a tile, in texels from the tile's top left, drawing only the casters in it.</summary>
    private void DrawStrip(RenderContext context, in ShadowView view, int viewNumber, int x, int y, int width, int height)
    {
        if (width == 0 || height == 0)
        {
            return;
        }

        CommandList commands = context.Commands;
        ShadowTile tile = view.Tile;
        Viewport viewport = new Viewport(tile.X, tile.Y, tile.Size, tile.Size);
        commands.SetViewport(viewport);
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
        Matrix4x4 stripView = view.ViewProjection * stretch;
        Frustum strip = new Frustum(stripView);
        DrawCasters(context, view, strip, viewNumber, false);
    }

    private void CopyStill(CommandList commands)
    {
        bool begun = false;
        for (int index = 0; index < _workCount; index++)
        {
            TileWork work = _work[index];
            if (!work.Copy)
            {
                continue;
            }

            if (!begun)
            {
                commands.Barrier(_still, ResourceState.CopySource);
                commands.Barrier(_atlas, ResourceState.CopyDestination);
                begun = true;
            }

            ShadowTile tile = work.Tile;
            commands.CopyTextureRegion(_still, _atlas, tile.X, tile.Y, tile.Size, tile.Size);
        }
    }

    private void DrawPosed(RenderContext context)
    {
        CommandList commands = context.Commands;
        bool begun = false;
        for (int index = 0; index < _workCount; index++)
        {
            TileWork work = _work[index];
            if (!work.Posed)
            {
                continue;
            }

            if (!begun)
            {
                commands.Barrier(_atlas, ResourceState.DepthWrite);
                DepthTarget depth = new DepthTarget(_atlas, LoadAction.Load);
                commands.BeginRendering(_noColors, depth);
                begun = true;
            }

            ShadowView view = context.ShadowViews[work.View];
            SetTile(commands, view.Tile);
            DrawCasters(context, view, work.Frustum, work.View, true);
        }

        if (begun)
        {
            commands.EndRendering();
        }
    }

    private static void SetTile(CommandList commands, in ShadowTile tile)
    {
        Viewport viewport = new Viewport(tile.X, tile.Y, tile.Size, tile.Size);
        commands.SetViewport(viewport);
        commands.SetScissor(tile.X, tile.Y, tile.Size, tile.Size);
    }

    /// <summary>Draws the view's still casters or its posed ones, those in the frustum given.</summary>
    private void DrawCasters(RenderContext context, in ShadowView view, in Frustum frustum, int viewNumber, bool posed)
    {
        CommandList commands = context.Commands;
        DrawList draws = context.Draws;
        MeshInstances meshes = context.Scene.Meshes;
        RenderStatistics statistics = context.Statistics;
        ReadOnlySpan<int> rows = context.CasterRows.Slice(view.FirstCaster, view.CasterCount);
        int[] firstDraw = context.RowFirstDraw;
        int[] drawCount = context.RowDrawCount;
        GpuPipeline? current = null;
        GpuBuffer? boundIndices = null;
        for (int index = 0; index < rows.Length; index++)
        {
            int row = rows[index];
            int end = firstDraw[row] + drawCount[row];
            for (int draw = firstDraw[row]; draw < end; draw++)
            {
                if (!draws.Casts[draw] || draws.Posed[draw] != posed || !frustum.Intersects(draws.Box[draw]))
                {
                    continue;
                }

                GpuBuffer? indices = draws.Indices[draw];
                if (indices == null)
                {
                    continue;
                }

                statistics.ShadowDrawn++;
                GpuPipeline pipeline = _solid;
                if ((draws.MaterialFlags[draw] & MaterialFlags.Cutout) != 0)
                {
                    pipeline = _cutout;
                }

                if (!ReferenceEquals(pipeline, current))
                {
                    commands.SetPipeline(pipeline);
                    current = pipeline;
                }

                if (!ReferenceEquals(indices, boundIndices))
                {
                    commands.SetIndexBuffer(indices, IndexFormat.UInt32);
                    boundIndices = indices;
                }

                ShadowConstants constants = new ShadowConstants();
                constants.WorldViewProjection = meshes.World[row] * view.ViewProjection;
                constants.Vertices = draws.Positions[draw];
                constants.Frame = context.FrameBuffer;
                constants.Draw = (uint)draw;
                constants.Copies = GpuLight.None;
                constants.Attributes = draws.Attributes[draw];
                commands.PushConstants(constants);
                commands.DrawIndexed(draws.IndexCount[draw], 1, draws.FirstIndex[draw]);
            }
        }

        if (posed)
        {
            DrawSkinnedCasters(context, view, frustum, ref current, ref boundIndices);
            return;
        }

        // A batch's shadow draws every copy, placed by the vertex shader, as the view's cull kept only those the camera sees.
        ReadOnlySpan<BatchDraw> batches = context.Batches;
        for (int draw = context.BatchDrawStart; draw < draws.Count; draw++)
        {
            GpuBuffer? indices = draws.Indices[draw];
            if (!draws.Casts[draw] || indices == null || !frustum.Intersects(draws.Box[draw]))
            {
                continue;
            }

            statistics.ShadowDrawn++;
            GpuPipeline pipeline = _solid;
            if ((draws.MaterialFlags[draw] & MaterialFlags.Cutout) != 0)
            {
                pipeline = _cutout;
            }

            if (!ReferenceEquals(pipeline, current))
            {
                commands.SetPipeline(pipeline);
                current = pipeline;
            }

            if (!ReferenceEquals(indices, boundIndices))
            {
                commands.SetIndexBuffer(indices, IndexFormat.UInt32);
                boundIndices = indices;
            }

            BatchDraw batch = batches[draws.Batch[draw]];
            ShadowConstants constants = new ShadowConstants();
            constants.WorldViewProjection = view.ViewProjection;
            constants.Vertices = draws.Positions[draw];
            constants.Frame = context.FrameBuffer;
            constants.Draw = (uint)draw;
            constants.Copies = batch.Copies.BindlessIndex;
            constants.Attributes = draws.Attributes[draw];
            commands.PushConstants(constants);
            commands.DrawIndexed(draws.IndexCount[draw], batch.CopyCount, draws.FirstIndex[draw]);
        }
    }

    /// <summary>Draws every copy of the instanced skins in the frustum, each posed by the vertex shader, as shadows see past the view.</summary>
    private void DrawSkinnedCasters(RenderContext context, in ShadowView view, in Frustum frustum, ref GpuPipeline? current, ref GpuBuffer? boundIndices)
    {
        CommandList commands = context.Commands;
        DrawList draws = context.Draws;
        ReadOnlySpan<SkinnedCopyDraw> skinned = context.SkinnedCopies;
        for (int index = 0; index < skinned.Length; index++)
        {
            int draw = context.SkinDrawStart + index;
            GpuBuffer? indices = draws.Indices[draw];
            if (!draws.Casts[draw] || indices == null || !frustum.Intersects(draws.Box[draw]))
            {
                continue;
            }

            context.Statistics.ShadowDrawn++;
            GpuPipeline pipeline = _solid;
            if ((draws.MaterialFlags[draw] & MaterialFlags.Cutout) != 0)
            {
                pipeline = _cutout;
            }

            if (!ReferenceEquals(pipeline, current))
            {
                commands.SetPipeline(pipeline);
                current = pipeline;
            }

            if (!ReferenceEquals(indices, boundIndices))
            {
                commands.SetIndexBuffer(indices, IndexFormat.UInt32);
                boundIndices = indices;
            }

            ShadowConstants constants = new ShadowConstants();
            constants.WorldViewProjection = view.ViewProjection;
            constants.Vertices = draws.Positions[draw];
            constants.Frame = context.FrameBuffer;
            constants.Draw = (uint)draw;
            constants.Copies = skinned[index].Copies.BindlessIndex;
            constants.Attributes = draws.Attributes[draw];
            commands.PushConstants(constants);
            commands.DrawIndexed(draws.IndexCount[draw], skinned[index].Count, draws.FirstIndex[draw]);
        }
    }

    /// <summary>
    /// What a shadow view does this frame: draw its still casters again or scroll them (right and down by texels), copy them into the
    /// sampled atlas, draw posed casters over them.
    /// </summary>
    private struct TileWork
    {
        public int View;
        public ShadowTile Tile;
        public Frustum Frustum;
        public bool Stale;
        public bool Scrolled;
        public int ScrollX;
        public int ScrollY;
        public bool Copy;
        public bool Posed;
    }
}
