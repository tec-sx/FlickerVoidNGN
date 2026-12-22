using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;
using Straylight.Engine.Managers.Graphics.Rendering.Geometry;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Engine.Managers.Graphics.Rendering.Skinning;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Rendering.Shadows;

/// <summary>
/// Draws the depth of the casters in each shadow view into its tile of the shadow atlas, leaving the atlas ready to sample; parts in
/// a cutout material leave out their holes. A tile keeps what it drew while its view and the casters in it stay the same: still
/// casters are drawn into a second atlas only when one of them changes (<see cref="CasterChanges"/>), and copied into the sampled one
/// under the moving ones, which are drawn anew each frame they are in the tile. A view that only slid sideways by whole texels, as
/// the sun's does when it follows the camera, scrolls its tile: what was drawn moves with it and only the newly shown strips are
/// drawn.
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

    private readonly CasterChanges _changes = new CasterChanges();

    // What each tile holds, by the slot of its top left cell (a tile handed out anew says so, as its cells may have held others): the
    // plan it was last in, as one missed since has missed changes too, the view it was drawn from, and whether moving casters
    // were drawn over it this frame and the one before.
    private readonly int[] _keptPlan = new int[TileSlots];
    private readonly Matrix4x4[] _keptView = new Matrix4x4[TileSlots];
    private bool[] _moving = new bool[TileSlots];
    private bool[] _wasMoving = new bool[TileSlots];
    private int _plan = 1;
    private bool _planDrawn;
    private int[] _cutouts = new int[16];
    private int _cutoutCount;
    private TileWork[] _work = new TileWork[16];
    private int _workCount;

    public ShadowPass(GraphicsDevice device, ShaderLibrary shaders)
    {
        ShaderBytecode holes = shaders.Load("Shadow", "CutoutMain");
        _solid = CreatePipeline(device, shaders, null, "Shadow");
        _cutout = CreatePipeline(device, shaders, holes, "Shadow cutout");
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
        Scroll(commands);
        DrawStill(context);
        CopyStill(commands);
        DrawMoving(context);
        commands.Barrier(_atlas, ResourceState.ShaderRead);
        _planDrawn = true;
    }

    public void Dispose()
    {
        _scratch.Dispose();
        _still.Dispose();
        _atlas.Dispose();
        _cutout.Dispose();
        _solid.Dispose();
    }

    private static GpuPipeline CreatePipeline(GraphicsDevice device, ShaderLibrary shaders, ShaderBytecode? pixel, string name)
    {
        ShaderBytecode vertex = shaders.Load("Shadow", "VertexMain");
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
    /// Before the frame's draws are gathered: which tiles draw their still casters again, which scroll and which have moving casters, by
    /// what changed in each view and how it moved. Only the rows a tile draws are listed and marked for it, so a tile that keeps
    /// what it holds costs a look at what changed.
    /// </summary>
    public void Plan(RenderContext context)
    {
        _workCount = 0;
        if (context.ShadowViewCount == 0)
        {
            return;
        }

        bool[] swapped = _wasMoving;
        _wasMoving = _moving;
        _moving = swapped;
        Array.Clear(_moving);

        // A frame that failed before its shadows were drawn leaves its plan undone, so no tile holds what it says.
        int before = -1;
        if (_planDrawn)
        {
            before = _plan;
        }

        _plan++;
        _planDrawn = false;
        _changes.Find(context);
        ReadOnlySpan<ShadowView> views = context.ShadowViews;
        RenderStatistics statistics = context.Statistics;
        for (int index = 0; index < views.Length; index++)
        {
            ShadowView view = views[index];
            int slot = SlotOf(view.Tile);
            TileWork work = new TileWork();
            work.View = index;
            work.Tile = view.Tile;
            work.Frustum = new Frustum(view.ViewProjection);
            work.Stale = true;
            if (_keptPlan[slot] == before && !view.Fresh)
            {
                if (_keptView[slot] == view.ViewProjection)
                {
                    work.Stale = _changes.ReachInto(work.Frustum);
                }
                else if (TryScroll(_keptView[slot], view.ViewProjection, view.Tile.Size, out work.ScrollX, out work.ScrollY))
                {
                    // What was drawn holds only while the casters it showed are as they were.
                    Frustum shown = new Frustum(_keptView[slot]);
                    work.Scrolled = !_changes.ReachInto(shown);
                    work.Stale = !work.Scrolled;
                }
            }

            ListCasters(context, ref work);
            _keptPlan[slot] = _plan;
            _keptView[slot] = view.ViewProjection;
            _moving[slot] = work.Moving;
            work.Copy = work.Stale || work.Scrolled || work.Moving || _wasMoving[slot];
            AddWork(work);
            if (work.Stale)
            {
                statistics.ShadowTilesDrawn++;
            }
            else if (work.Scrolled)
            {
                statistics.ShadowTilesScrolled++;
            }
            else
            {
                statistics.ShadowTilesKept++;
            }
        }
    }

    /// <summary>Lists the rows the tile draws: its moving casters, and with them every other in it when it draws its still ones.</summary>
    private void ListCasters(RenderContext context, ref TileWork work)
    {
        MeshInstances meshes = context.Scene.Meshes;
        int count = meshes.Count;
        ReadOnlySpan<int> moving = _changes.CullMoving(work.Frustum);
        Span<int> rows = context.GetCasterRoom(count);
        int found = moving.Length;
        work.Moving = found > 0;
        moving.CopyTo(rows);
        if (work.Stale || work.Scrolled)
        {
            ReadOnlySpan<float> x = new ReadOnlySpan<float>(meshes.BoundsX, 0, count);
            ReadOnlySpan<float> y = new ReadOnlySpan<float>(meshes.BoundsY, 0, count);
            ReadOnlySpan<float> z = new ReadOnlySpan<float>(meshes.BoundsZ, 0, count);
            ReadOnlySpan<float> radius = new ReadOnlySpan<float>(meshes.BoundsRadius, 0, count);
            found = work.Frustum.CullSpheres(x, y, z, radius, rows);
        }

        work.FirstCaster = context.CasterRowCount;
        work.CasterCount = found;
        context.CasterRowCount += found;
        byte[] use = context.RowUse;
        for (int index = 0; index < found; index++)
        {
            int row = rows[index];
            use[row] = (byte)(use[row] | RenderContext.InShadow);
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

            ShadowTile tile = work.Tile;
            if (work.Stale)
            {
                SetTile(commands, tile);
                commands.ClearDepth(tile.X, tile.Y, tile.Size, tile.Size);
                DrawCasters(context, work, work.Frustum, false);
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

            DrawStrip(context, work, column, 0, columns, tile.Size);
            DrawStrip(context, work, 0, row, tile.Size, rows);
        }

        if (begun)
        {
            commands.EndRendering();
        }
    }

    /// <summary>Clears and draws one strip of a tile, in texels from the tile's top left, drawing only the casters in it.</summary>
    private void DrawStrip(RenderContext context, in TileWork work, int x, int y, int width, int height)
    {
        if (width == 0 || height == 0)
        {
            return;
        }

        CommandList commands = context.Commands;
        ShadowTile tile = work.Tile;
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
        Matrix4x4 stripView = context.ShadowViews[work.View].ViewProjection * stretch;
        Frustum strip = new Frustum(stripView);
        DrawCasters(context, work, strip, false);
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

    private void DrawMoving(RenderContext context)
    {
        CommandList commands = context.Commands;
        bool begun = false;
        for (int index = 0; index < _workCount; index++)
        {
            TileWork work = _work[index];
            if (!work.Moving)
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

            SetTile(commands, work.Tile);
            DrawCasters(context, work, work.Frustum, true);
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

    /// <summary>Draws the tile's still casters or its moving ones, those in the frustum given.</summary>
    private void DrawCasters(RenderContext context, in TileWork work, in Frustum frustum, bool moving)
    {
        CommandList commands = context.Commands;
        DrawList draws = context.Draws;
        DrawRuns runs = context.Runs;
        ReadOnlySpan<int> rows = context.CasterRows.Slice(work.FirstCaster, work.CasterCount);
        int[] firstDraw = context.RowFirstDraw;
        int[] drawCount = context.RowDrawCount;
        ShadowConstants constants = new ShadowConstants();
        constants.ViewProjection = context.ShadowViews[work.View].ViewProjection;
        constants.Frame = context.FrameBuffer;
        constants.Copies = GpuLight.None;
        commands.PushConstants(constants);
        _cutoutCount = 0;
        for (int index = 0; index < rows.Length; index++)
        {
            int row = rows[index];
            if (_changes.IsMoving(row) != moving)
            {
                continue;
            }

            int end = firstDraw[row] + drawCount[row];
            for (int draw = firstDraw[row]; draw < end; draw++)
            {
                if (!draws.Casts[draw] || !frustum.Intersects(draws.Box[draw]))
                {
                    continue;
                }

                context.Statistics.ShadowDrawn++;
                if ((draws.MaterialFlags[draw] & MaterialFlags.Cutout) != 0)
                {
                    KeepCutout(draw);
                    continue;
                }

                runs.Add(draws, draw);
            }
        }

        commands.SetPipeline(_solid);
        runs.Send(commands);
        if (_cutoutCount > 0)
        {
            for (int index = 0; index < _cutoutCount; index++)
            {
                runs.Add(draws, _cutouts[index]);
            }

            commands.SetPipeline(_cutout);
            runs.Send(commands);
        }

        // Every copy of the posed instanced skins, each posed by the vertex shader, or of the batches, which stand still: shadows see
        // past the view, whose cull kept only those the camera sees.
        int first = context.BatchDrawStart;
        int last = draws.Count;
        if (moving)
        {
            first = context.SkinDrawStart;
            last = context.BatchDrawStart;
        }

        for (int draw = first; draw < last; draw++)
        {
            if (!draws.Casts[draw] || !frustum.Intersects(draws.Box[draw]))
            {
                continue;
            }

            context.Statistics.ShadowDrawn++;
            GpuPipeline pipeline = _solid;
            if ((draws.MaterialFlags[draw] & MaterialFlags.Cutout) != 0)
            {
                pipeline = _cutout;
            }

            GpuBuffer copies;
            int count;
            if (moving)
            {
                SkinnedCopyDraw skinned = context.SkinnedCopies[draw - first];
                copies = skinned.Copies;
                count = skinned.Count;
            }
            else
            {
                BatchDraw batch = context.Batches[draws.Batch[draw]];
                copies = batch.Copies;
                count = batch.CopyCount;
            }

            constants.Draw = (uint)draw;
            constants.Copies = copies.BindlessIndex;
            commands.SetPipeline(pipeline);
            commands.PushConstants(constants);
            commands.SetIndexBuffer(draws.Indices[draw]!, IndexFormat.UInt32);
            commands.DrawIndexed(draws.IndexCount[draw], count, draws.FirstIndex[draw]);
        }
    }

    private void KeepCutout(int draw)
    {
        if (_cutoutCount == _cutouts.Length)
        {
            Array.Resize(ref _cutouts, _cutoutCount * 2);
        }

        _cutouts[_cutoutCount] = draw;
        _cutoutCount++;
    }

    /// <summary>
    /// What a shadow view does this frame: draw its still casters again or scroll them (right and down by texels), copy them into the
    /// sampled atlas, draw moving casters over them, and the run of the frame's caster rows it draws from.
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
        public bool Moving;
        public int FirstCaster;
        public int CasterCount;
    }
}
