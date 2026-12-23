using System;
using System.Numerics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Rendering.Probes;
using Straylight.Engine.Graphics.Rendering.Shadows;
using Straylight.Engine.Graphics.Rendering.Sky;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Rendering.Lights;

/// <summary>
/// Turns the scene's point and spot lights that can light the picture into the lights the shaders read, with the ball each
/// reaches, in scene order: points, then spots. A lamp is kept when its ball touches the view, or the box of the probes the frame
/// traces. Then hands out their shadows: the sun's first, then the traced shadows' lamp channels (while the frame traces rays)
/// and shadow atlas tiles to the shadow-casting lamps nearest the camera's focus, else the camera. A lamp that had a shadow the
/// frame before counts as a fifth nearer, so two lamps do not swap each frame, and keeps its channel and its tiles, so what was
/// drawn into them is kept. A tile is as large as the lamp's ball is on screen (512, 256 or 128 texels), six for a point light, one
/// for a spot; when the room runs out, the lamps farther off get smaller tiles, then none. While the frame traces rays, the sun and
/// the lamps with a channel draw no shadow map unless the air needs one. A lamp with a number that is none, or a range not above 0,
/// is left out, and one too small for a shadow's view is lit without a shadow.
/// </summary>
internal sealed class LightGatherPass
{
    // A point light shines all round: its cone's cosines lie below -1, so every direction is inside it.
    private const float PointCosOuter = -3;
    private const float PointCosInner = -2;

    // How far beyond the view toward the sun shadow casters are still drawn, in world units.
    private const float SunCasterReach = 50;

    // Texels between a filtered shadow lookup and its tile's edge, so filtering never reads a neighbouring tile.
    private const float TileInset = 2;

    // How far the sun turns before its shadow is drawn again: a quarter of a degree moves the edge of a 10 unit caster's shadow by
    // 4 hundredths of a unit, under a texel of the sun's map at street sizes.
    // The cosine of a quarter of a degree.
    private const float SunTurnCosine = 0.99999048f;

    // The light tables take any number the level above writes (a slider dragged to 0, a range animated down for a flicker), and a
    // frame must be drawn whatever they hold. A lamp is left out when one of its numbers is not a number or its range is not above 0:
    // the sum of them all is finite only when each is, which is one test a lamp. A lamp gets a shadow only when its range is above
    // twice its shadow views' near plane, as no view fits into less, and a spot only when its cone is above 0.
    private const float MinShadowRange = 2 * ShadowProjections.LocalNearPlane;

    // A lamp that had a shadow the frame before is taken as this much nearer than it is, so another has to be clearly nearer
    // (a fifth) to take its shadow.
    private const float HeldShare = 0.8f;

    // A lamp keeps the tile size it has while its ball on screen is between these shares of it, so a size does not flip at a border.
    private const float GrowShare = 1.25f;
    private const float ShrinkShare = 0.4f;

    private const int PointKind = 0;
    private const int SpotKind = 1;

    private readonly ShadowAtlas _atlas = new ShadowAtlas();
    private bool _followsSun;
    private Vector3 _sunShadowDirection;

    // What each lamp held the frame before, by its kind and row: the size of its tiles (0 for none), the tiles (six a point light's
    // row, one a spot's) and its traced channel (0 for none).
    private readonly int[][] _heldSize = new int[][] { Array.Empty<int>(), Array.Empty<int>() };
    private readonly ShadowTile[][] _heldTiles = new ShadowTile[][] { Array.Empty<ShadowTile>(), Array.Empty<ShadowTile>() };
    private readonly byte[][] _heldChannel = new byte[][] { Array.Empty<byte>(), Array.Empty<byte>() };

    // The size of the tiles each lamp gets this frame, by its kind and row.
    private readonly int[][] _size = new int[][] { Array.Empty<int>(), Array.Empty<int>() };

    // The frame's shadow-casting lamps that were kept, and the order they are served in.
    private ShadowCaster[] _casters = new ShadowCaster[16];
    private float[] _keys = new float[16];
    private int[] _order = new int[16];
    private int _casterCount;

    public void Prepare(RenderContext context)
    {
        _casterCount = 0;
        LightingMood mood = context.Mood;
        DirectionalLight directional = DirectionalLight.Of(mood);
        bool sunShines = directional.Light.X > 0 || directional.Light.Y > 0 || directional.Light.Z > 0;
        if (mood.SunShadowDistance > 0 && sunShines)
        {
            Vector3 travel = Vector3.Normalize(directional.Direction);
            Vector3 sunDirection = FollowSun(travel);
            Matrix4x4 sun;
            if (ShadowProjections.TryFitSun(context.Camera.Projection, context.View, sunDirection, mood.SunShadowDistance, SunCasterReach, context.World, out sun))
            {
                context.SunReach = sun;
                context.HasSunReach = context.RayTracing;
                if (MapsShadows(context, false))
                {
                    context.SunShadow = AddShadow(context, sun, ShadowAtlas.Sun, true, false);
                }
            }
        }

        if (context.LocalLights)
        {
            Bounds probes;
            bool hasProbes = TryGetTracedProbes(context, out probes);
            Frustum frustum = new Frustum(context.View.ViewProjection);
            AddPointLights(context, frustum, hasProbes, probes);
            AddSpotLights(context, frustum, hasProbes, probes);
        }

        HandOutChannels(context);
        HandOutTiles(context);
    }

    /// <summary>The texture's bindless index, or <see cref="GpuLight.None"/> for no texture, as the shaders tell an empty slot.</summary>
    internal static uint GetIndexOrNone(TextureTable textures, TextureHandle texture)
    {
        if (texture.IsNone)
        {
            return GpuLight.None;
        }

        return textures.GetIndex(texture);
    }

    private void AddPointLights(RenderContext context, in Frustum frustum, bool hasProbes, in Bounds probes)
    {
        PointLights points = context.Scene.PointLights;
        for (int row = 0; row < points.Count; row++)
        {
            Vector3 position = new Vector3(points.X[row], points.Y[row], points.Z[row]);
            float range = points.Range[row];
            Vector3 color = points.Color[row] * points.Intensity[row];
            float numbers = position.X + position.Y + position.Z + range + color.X + color.Y + color.Z + points.SourceRadius[row];
            if (!Finite.Is(numbers))
            {
                context.Odd.Lights++;
                continue;
            }

            if (!(range > 0))
            {
                continue;
            }

            if (!IsKept(frustum, hasProbes, probes, position, range))
            {
                continue;
            }

            if (points.CastsShadows[row] && range > MinShadowRange)
            {
                float diameter = GetDiameterOnScreen(context, position, range);
                AddCaster(context, PointKind, row, position, diameter);
            }

            GpuLight light = new GpuLight();
            light.Position = position;
            light.Range = range;
            light.Color = color;
            light.CosOuter = PointCosOuter;
            light.Direction = -Vector3.UnitZ;
            light.CosInner = PointCosInner;
            light.Right = Vector3.UnitX;
            light.Cookie = GpuLight.None;
            light.Shadow = GpuLight.None;
            light.SourceRadius = points.SourceRadius[row];
            light.RayShadow = GpuLight.None;
            BoundingSphere sphere = new BoundingSphere(position, range);
            context.AddLight(light, sphere);
        }
    }

    private void AddSpotLights(RenderContext context, in Frustum frustum, bool hasProbes, in Bounds probes)
    {
        SpotLights spots = context.Scene.SpotLights;
        for (int row = 0; row < spots.Count; row++)
        {
            Vector3 position = new Vector3(spots.X[row], spots.Y[row], spots.Z[row]);
            Quaternion rotation = spots.Rotation[row];
            float range = spots.Range[row];
            Vector3 color = spots.Color[row] * spots.Intensity[row];
            float cones = spots.InnerConeAngle[row] + spots.OuterConeAngle[row];
            float turn = rotation.X + rotation.Y + rotation.Z + rotation.W;
            float numbers = position.X + position.Y + position.Z + range + color.X + color.Y + color.Z + spots.SourceRadius[row] + cones + turn;
            if (!Finite.Is(numbers))
            {
                context.Odd.Lights++;
                continue;
            }

            if (!(range > 0))
            {
                continue;
            }

            if (!IsKept(frustum, hasProbes, probes, position, range))
            {
                continue;
            }

            if (spots.CastsShadows[row] && range > MinShadowRange && spots.OuterConeAngle[row] > 0)
            {
                // A spot's tile shows its cone, which is narrower than its ball when it opens less than a right angle.
                float coneRadians = float.DegreesToRadians(spots.OuterConeAngle[row]);
                float widest = float.DegreesToRadians(45);
                float spread = MathF.Tan(MathF.Min(coneRadians, widest));
                float diameter = GetDiameterOnScreen(context, position, range) * spread;
                AddCaster(context, SpotKind, row, position, diameter);
            }

            float outer = float.DegreesToRadians(spots.OuterConeAngle[row]);
            float inner = float.DegreesToRadians(spots.InnerConeAngle[row]);
            GpuLight light = new GpuLight();
            light.Position = position;
            light.Range = range;
            light.Color = color;
            light.CosOuter = MathF.Cos(outer);
            light.Direction = Vector3.Transform(-Vector3.UnitZ, rotation);
            light.CosInner = MathF.Cos(inner);
            light.Right = Vector3.Transform(Vector3.UnitX, rotation);
            light.Cookie = GetIndexOrNone(context.Textures, spots.Cookie[row]);
            light.Shadow = GpuLight.None;
            light.SourceRadius = spots.SourceRadius[row];
            light.RayShadow = GpuLight.None;
            BoundingSphere sphere = new BoundingSphere(position, range);
            context.AddLight(light, sphere);
        }
    }

    /// <summary>
    /// Whether a light's shadow is drawn into the atlas: always while it isn't traced, and while it is, still for the fog, the sun's
    /// beams and an eye under water, which read the atlas as they walk through the air or the water.
    /// </summary>
    private static bool MapsShadows(RenderContext context, bool untraced)
    {
        return untraced || !context.RayTracing || FogVolumePass.HasFog(context) || context.Mood.BeamIntensity > 0 || context.EyeInWater;
    }

    /// <summary>The box of the probes this frame traces, whose rays meet what lamps outside the view light.</summary>
    private static bool TryGetTracedProbes(RenderContext context, out Bounds box)
    {
        box = Bounds.Empty;
        ProbeVolumes volumes = context.Scene.ProbeVolumes;
        if (!context.RayTracing || !context.LiveProbes || !context.LightsByProbes || volumes.Count == 0 || !ProbePass.IsWhole(volumes, 0))
        {
            return false;
        }

        Vector3 half = volumes.Size[0] / 2;
        box = new Bounds(volumes.Center[0] - half, volumes.Center[0] + half);
        return true;
    }

    /// <summary>Whether a lamp can light the picture: its ball touches the view, or the box of the traced probes.</summary>
    private static bool IsKept(in Frustum frustum, bool hasProbes, in Bounds probes, Vector3 position, float range)
    {
        if (frustum.Intersects(position, range))
        {
            return true;
        }

        if (!hasProbes)
        {
            return false;
        }

        Vector3 nearest = Vector3.Clamp(position, probes.Min, probes.Max);
        return Vector3.DistanceSquared(nearest, position) <= range * range;
    }

    /// <summary>How many pixels of the picture's height the lamp's ball is across, which is how many texels across its shadow needs.</summary>
    private static float GetDiameterOnScreen(RenderContext context, Vector3 position, float range)
    {
        CameraProjection lens = context.Camera.Projection;
        float height = context.Height;
        if (lens.Kind == ProjectionKind.Orthographic)
        {
            return 2 * range * height / lens.OrthographicHeight;
        }

        float distance = Vector3.Distance(context.Camera.Position, position);
        if (distance <= range)
        {
            return float.MaxValue;
        }

        float halfAngle = float.DegreesToRadians(lens.FieldOfView) / 2;
        return range * height / (distance * MathF.Tan(halfAngle));
    }

    private void AddCaster(RenderContext context, int kind, int row, Vector3 position, float diameter)
    {
        if (_casterCount == _casters.Length)
        {
            Array.Resize(ref _casters, _casterCount * 2);
            Array.Resize(ref _keys, _casterCount * 2);
            Array.Resize(ref _order, _casterCount * 2);
        }

        Vector3 focus = context.Camera.Position;
        if (context.HasFocus)
        {
            focus = context.Focus;
        }

        ShadowCaster caster = new ShadowCaster();
        caster.Kind = kind;
        caster.Row = row;
        caster.Light = context.LightCount;
        caster.Distance = Vector3.Distance(focus, position);
        caster.Diameter = diameter;
        _casters[_casterCount] = caster;
        _casterCount++;
    }

    /// <summary>Puts the frame's casters in the order they are served: the nearest first, one that held (by the table given) a fifth nearer.</summary>
    private void Order(bool byChannel)
    {
        for (int index = 0; index < _casterCount; index++)
        {
            ShadowCaster caster = _casters[index];
            bool held;
            if (byChannel)
            {
                held = caster.Row < _heldChannel[caster.Kind].Length && _heldChannel[caster.Kind][caster.Row] != 0;
            }
            else
            {
                held = caster.Row < _heldSize[caster.Kind].Length && _heldSize[caster.Kind][caster.Row] != 0;
            }

            float key = caster.Distance;
            if (held)
            {
                key *= HeldShare;
            }

            _keys[index] = key;
            _order[index] = index;
        }

        Array.Sort(_keys, _order, 0, _casterCount);
    }

    /// <summary>
    /// Gives the traced shadows' lamp channels to the nearest casters while the frame traces rays; one that held a channel keeps the
    /// same one, as the channel's history is its shadow's.
    /// </summary>
    private void HandOutChannels(RenderContext context)
    {
        int winners = 0;
        if (context.RayTracing)
        {
            winners = Math.Min(_casterCount, ShadowRayPass.LampSlots);
            Order(true);
        }

        Span<bool> taken = stackalloc bool[ShadowRayPass.LampSlots + 1];
        taken.Clear();
        for (int place = 0; place < winners; place++)
        {
            ref ShadowCaster caster = ref _casters[_order[place]];
            byte[] held = _heldChannel[caster.Kind];
            if (caster.Row < held.Length && held[caster.Row] != 0 && !taken[held[caster.Row]])
            {
                caster.Channel = held[caster.Row];
                taken[caster.Channel] = true;
            }
        }

        int next = 1;
        for (int place = 0; place < winners; place++)
        {
            ref ShadowCaster caster = ref _casters[_order[place]];
            if (caster.Channel == 0)
            {
                while (taken[next])
                {
                    next++;
                }

                caster.Channel = next;
                taken[next] = true;
            }

            context.SetRayShadowLamp(caster.Channel, (uint)caster.Light);
            context.GetLight(caster.Light).RayShadow = (uint)caster.Channel;
        }

        Array.Clear(_heldChannel[PointKind]);
        Array.Clear(_heldChannel[SpotKind]);
        for (int place = 0; place < winners; place++)
        {
            ShadowCaster caster = _casters[_order[place]];
            EnsureRows(caster.Kind, caster.Row + 1);
            _heldChannel[caster.Kind][caster.Row] = (byte)caster.Channel;
        }
    }

    /// <summary>
    /// Gives atlas tiles to the nearest casters that draw a shadow map, each as large as its ball on screen while the room lasts,
    /// then smaller, then none. A lamp that keeps its size keeps its tiles; the others' are freed first and handed out anew.
    /// </summary>
    private void HandOutTiles(RenderContext context)
    {
        Array.Clear(_size[PointKind]);
        Array.Clear(_size[SpotKind]);
        Order(false);
        int room = ShadowAtlas.CellsOf(ShadowAtlas.Size) - ShadowAtlas.CellsOf(ShadowAtlas.SunTileSize);
        for (int place = 0; place < _casterCount; place++)
        {
            ref ShadowCaster caster = ref _casters[_order[place]];
            if (!MapsShadows(context, caster.Channel == 0))
            {
                continue;
            }

            EnsureRows(caster.Kind, caster.Row + 1);
            int faces = FacesOf(caster.Kind);
            int size = ChooseSize(caster.Diameter, _heldSize[caster.Kind][caster.Row]);
            while (size >= ShadowAtlas.SmallestTileSize && faces * ShadowAtlas.CellsOf(size) > room)
            {
                size /= 2;
            }

            if (size < ShadowAtlas.SmallestTileSize)
            {
                continue;
            }

            room -= faces * ShadowAtlas.CellsOf(size);
            caster.Size = size;
            _size[caster.Kind][caster.Row] = size;
        }

        FreeLost(PointKind);
        FreeLost(SpotKind);
        for (int place = 0; place < _casterCount; place++)
        {
            ref ShadowCaster caster = ref _casters[_order[place]];
            if (caster.Size == 0)
            {
                continue;
            }

            bool fresh = _heldSize[caster.Kind][caster.Row] == 0;
            if (fresh && !TryTakeTiles(ref caster))
            {
                continue;
            }

            AddShadows(context, caster, fresh);
        }
    }

    private static int FacesOf(int kind)
    {
        if (kind == PointKind)
        {
            return ShadowProjections.PointFaces;
        }

        return 1;
    }

    /// <summary>The tile size for a ball that many pixels across: the one held while it still fits, else the next size up from the ball.</summary>
    internal static int ChooseSize(float diameter, int held)
    {
        if (held != 0 && diameter > held * ShrinkShare && diameter <= held * GrowShare)
        {
            return held;
        }

        if (diameter > ShadowAtlas.TileSize / 2)
        {
            return ShadowAtlas.TileSize;
        }

        if (diameter > ShadowAtlas.SmallestTileSize)
        {
            return ShadowAtlas.TileSize / 2;
        }

        return ShadowAtlas.SmallestTileSize;
    }

    /// <summary>Frees the tiles of every lamp of the kind that gets none this frame, or another size.</summary>
    private void FreeLost(int kind)
    {
        int[] held = _heldSize[kind];
        int[] size = _size[kind];
        ShadowTile[] tiles = _heldTiles[kind];
        int faces = FacesOf(kind);
        for (int row = 0; row < held.Length; row++)
        {
            if (held[row] == 0 || held[row] == size[row])
            {
                continue;
            }

            for (int face = 0; face < faces; face++)
            {
                _atlas.Free(tiles[(row * faces) + face]);
            }

            held[row] = 0;
        }
    }

    /// <summary>Takes the caster's tiles from the atlas, at its size or, where the free room is in pieces too small, the next ones down.</summary>
    private bool TryTakeTiles(ref ShadowCaster caster)
    {
        int faces = FacesOf(caster.Kind);
        ShadowTile[] tiles = _heldTiles[caster.Kind];
        int first = caster.Row * faces;
        for (int size = caster.Size; size >= ShadowAtlas.SmallestTileSize; size /= 2)
        {
            int taken = 0;
            while (taken < faces && _atlas.TryAllocate(size, out tiles[first + taken]))
            {
                taken++;
            }

            if (taken == faces)
            {
                caster.Size = size;
                _heldSize[caster.Kind][caster.Row] = size;
                return true;
            }

            for (int face = 0; face < taken; face++)
            {
                _atlas.Free(tiles[first + face]);
            }
        }

        caster.Size = 0;
        return false;
    }

    private void AddShadows(RenderContext context, in ShadowCaster caster, bool fresh)
    {
        ShadowTile[] tiles = _heldTiles[caster.Kind];
        ref GpuLight light = ref context.GetLight(caster.Light);
        if (caster.Kind == SpotKind)
        {
            SpotLights spots = context.Scene.SpotLights;
            int row = caster.Row;
            Vector3 position = new Vector3(spots.X[row], spots.Y[row], spots.Z[row]);
            Matrix4x4 spotView = ShadowProjections.Spot(position, spots.Rotation[row], spots.OuterConeAngle[row], spots.Range[row]);
            light.Shadow = AddShadow(context, spotView, tiles[row], false, fresh);
            return;
        }

        light.Shadow = (uint)context.ShadowCount;
        int first = caster.Row * ShadowProjections.PointFaces;
        for (int face = 0; face < ShadowProjections.PointFaces; face++)
        {
            Matrix4x4 faceView = ShadowProjections.PointFace(light.Position, face, light.Range, tiles[first + face].Size);
            AddShadow(context, faceView, tiles[first + face], false, fresh);
        }
    }

    /// <summary>Makes the per-row arrays of a kind hold that many rows.</summary>
    private void EnsureRows(int kind, int rows)
    {
        if (_heldSize[kind].Length >= rows)
        {
            return;
        }

        int room = Math.Max(rows, _heldSize[kind].Length * 2);
        Array.Resize(ref _heldSize[kind], room);
        Array.Resize(ref _heldTiles[kind], room * FacesOf(kind));
        Array.Resize(ref _heldChannel[kind], room);
        Array.Resize(ref _size[kind], room);
    }

    /// <summary>The direction the sun's shadow is drawn along: the sun's own once it has turned far enough from the last one.</summary>
    private Vector3 FollowSun(Vector3 direction)
    {
        if (!_followsSun || Vector3.Dot(_sunShadowDirection, direction) < SunTurnCosine)
        {
            _followsSun = true;
            _sunShadowDirection = direction;
        }

        return _sunShadowDirection;
    }

    private static uint AddShadow(RenderContext context, in Matrix4x4 viewProjection, in ShadowTile tile, bool orthographic, bool fresh)
    {
        Matrix4x4 toTile = ShadowProjections.ToAtlasTile(tile);
        float inset = TileInset / ShadowAtlas.Size;
        float start = (float)tile.X / ShadowAtlas.Size;
        float top = (float)tile.Y / ShadowAtlas.Size;
        float size = (float)tile.Size / ShadowAtlas.Size;

        // The projection's x scale is 1 / half the view's width (orthographic) or 1 / tan(half the field of view) (perspective).
        Vector3 xAxis = new Vector3(viewProjection.M11, viewProjection.M21, viewProjection.M31);
        float texel = 2 / (xAxis.Length() * tile.Size);
        GpuShadow shadow = new GpuShadow();
        shadow.WorldToAtlas = viewProjection * toTile;
        shadow.Rect = new Vector4(start + inset, top + inset, start + size - inset, top + size - inset);
        if (orthographic)
        {
            shadow.TexelPerDistance = 0;
            shadow.TexelConstant = texel;
        }
        else
        {
            shadow.TexelPerDistance = texel;
            shadow.TexelConstant = 0;
        }

        ShadowView view = new ShadowView(viewProjection, tile);
        view.Fresh = fresh;
        return context.AddShadow(view, shadow);
    }
}
