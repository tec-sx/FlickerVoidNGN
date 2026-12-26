using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Scenes;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Terrain;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics;
using Straylight.Framework.Graphics.Looks;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Editor.Core.Paint;

/// <summary>
/// Finds what the view shows under a ray or near a place by its own triangles: every look of the world but skinned ones, and the
/// terrain. What the cutaway hides is passed through, so what one looks into a house at is what one paints.
/// </summary>
public sealed class SurfacePicker
{
    // The renderer's margin of a room's box (Frame.hlsl).
    private const float IndoorMargin = 0.05f;

    // Over the height a house is cut at, so a floor that lies there isn't hidden by the last bit of its place.
    private const float OverTop = 0.002f;

    // What is read back is let go of once it takes more than this, and read again as it is met.
    private const long MostBytes = 512L * 1024 * 1024;

    private const MeshFlags Unseen = MeshFlags.ShadowOnly | MeshFlags.OutlineOnly;

    private readonly EditorScene _scene;
    private readonly Dictionary<Mesh, MeshShape> _shapes = new Dictionary<Mesh, MeshShape>();
    private readonly List<Entity> _met = new List<Entity>();
    private readonly List<Mesh> _unread = new List<Mesh>();
    private readonly List<int> _triangles = new List<int>();
    private bool[] _twoSided = new bool[16];
    private long _bytes;

    public SurfacePicker(EditorScene scene)
    {
        _scene = scene;
    }

    /// <summary>What a ray meets first; false when that is nothing.</summary>
    public bool TryPick(in Ray ray, out SurfaceHit hit)
    {
        hit = new SurfaceHit();
        hit.Distance = EditorCamera.FarPlane;
        SurfaceRay seen = FindHidden(in ray);
        TerrainTable? terrain = FindTerrain();
        if (terrain is not null)
        {
            PickGround(terrain, in seen, ref hit);
        }

        _met.Clear();
        ReadOnlySpan<Entity> looks = Graphics.Meshes.Entities;
        for (int index = 0; index < looks.Length; index++)
        {
            BoundingSphere ball;
            float entered;
            bool isMet = TryFindBall(looks[index], terrain, out ball) && ray.IntersectSphere(ball.Center, ball.Radius, out entered) && entered < hit.Distance;
            if (isMet)
            {
                _met.Add(looks[index]);
            }
        }

        Read(_met);
        for (int index = 0; index < _met.Count; index++)
        {
            PickLook(_met[index], in seen, ref hit);
        }

        return !hit.Entity.IsNone;
    }

    /// <summary>The file of the material of what a ray met; empty for the ground, which has many, and for what is drawn with the default one.</summary>
    public string FindMaterial(in SurfaceHit hit)
    {
        if (hit.Entity.IsNone || hit.IsGround)
        {
            return string.Empty;
        }

        ReadOnlySpan<Material?> materials = Graphics.Meshes.GetMaterials(hit.Entity);
        Material? material = hit.Part < materials.Length ? materials[hit.Part] : null;
        return material is null ? string.Empty : material.Name;
    }

    /// <summary>Adds every look there is to see; the terrain has none.</summary>
    public void CollectAll(List<Entity> looks)
    {
        CollectNear(Vector3.Zero, float.PositiveInfinity, looks);
    }

    /// <summary>Adds the looks there are to see that may touch a ball.</summary>
    public void CollectNear(Vector3 centre, float radius, List<Entity> looks)
    {
        TerrainTable? terrain = FindTerrain();
        ReadOnlySpan<Entity> all = Graphics.Meshes.Entities;
        for (int index = 0; index < all.Length; index++)
        {
            BoundingSphere ball;
            if (TryFindBall(all[index], terrain, out ball) && Vector3.Distance(ball.Center, centre) <= ball.Radius + radius)
            {
                looks.Add(all[index]);
            }
        }
    }

    /// <summary>Reads the meshes of looks back from the graphics card, all at once, where they weren't yet or changed since.</summary>
    public void Read(IReadOnlyList<Entity> looks)
    {
        if (_bytes > MostBytes)
        {
            _shapes.Clear();
            _bytes = 0;
        }

        _unread.Clear();
        for (int index = 0; index < looks.Count; index++)
        {
            Mesh mesh = Graphics.Meshes.GetMesh(looks[index])!;
            MeshShape? shape;
            bool isRead = _shapes.TryGetValue(mesh, out shape) && shape.Mesh.Version == mesh.Version;
            if (!isRead && !_unread.Contains(mesh))
            {
                _unread.Add(mesh);
            }
        }

        if (_unread.Count == 0)
        {
            return;
        }

        Mesh[] meshes = _unread.ToArray();
        MeshCopy[] copies = _scene.Game.Engine.Graphics!.Meshes.Read(meshes);
        for (int index = 0; index < meshes.Length; index++)
        {
            MeshShape shape = new MeshShape(copies[index]);
            _shapes[meshes[index]] = shape;
            _bytes += shape.Size;
        }
    }

    /// <summary>The shape of a look that <see cref="Read"/> was given.</summary>
    public MeshShape GetShape(Entity look)
    {
        Mesh mesh = Graphics.Meshes.GetMesh(look)!;
        return _shapes[mesh];
    }

    /// <summary>
    /// Adds the triangles of a look that <see cref="Read"/> was given that may touch a box, and tells which are seen from the eye, a place
    /// or, with a w of 0, a way.
    /// </summary>
    public void CollectTriangles(Entity look, in Bounds box, Vector4 eye, List<SurfaceTriangle> triangles)
    {
        MeshShape shape = GetShape(look);
        Matrix4x4 world = _scene.Game.Transforms.GetWorld(look);
        Matrix4x4 own;
        if (!Matrix4x4.Invert(world, out own))
        {
            return;
        }

        Bounds boxInside = box.Transform(in own);
        Vector4 eyeInside = Vector4.Transform(eye, own);
        bool isMirrored = world.GetDeterminant() < 0;
        ReadOnlySpan<bool> twoSided = FindTwoSided(look);
        _triangles.Clear();
        shape.CollectNear(in boxInside, _triangles);
        Matrix4x4 turn = Matrix4x4.Transpose(own);
        for (int index = 0; index < _triangles.Count; index++)
        {
            int triangle = _triangles[index];
            Vector3 a = shape.GetCorner(triangle);
            Vector3 b = shape.GetCorner(triangle + 1);
            Vector3 c = shape.GetCorner(triangle + 2);
            Vector3 middle = (a + b + c) / 3;
            Vector3 normal = shape.GetNormal(triangle, middle);
            normal = Vector3.TransformNormal(normal, turn);
            SurfaceTriangle near = new SurfaceTriangle();
            near.A = Vector3.Transform(a, world);
            near.B = Vector3.Transform(b, world);
            near.C = Vector3.Transform(c, world);
            near.Normal = Vector3.Normalize(normal);
            near.IsSeen = shape.IsSeen(triangle, eyeInside, isMirrored, twoSided);
            triangles.Add(near);
        }
    }

    private RenderManager Graphics
    {
        get { return _scene.Game.Graphics!; }
    }

    private TerrainTable? FindTerrain()
    {
        TerrainExtension? extension;
        _scene.Game.Modules.TryGet(out extension);
        return extension is null ? null : extension.Table;
    }

    // The ball round a look in the world; false for one there is nothing of to see, or whose triangles aren't where it is drawn.
    private bool TryFindBall(Entity look, TerrainTable? terrain, out BoundingSphere ball)
    {
        ball = default;
        MeshLookTable looks = Graphics.Meshes;
        Mesh? mesh = looks.GetMesh(look);
        if (mesh is null || mesh.JointCount > 0 || !looks.IsVisible(look) || looks.GetLayer(look) != RenderLayers.World)
        {
            return false;
        }

        if ((looks.GetFlags(look) & Unseen) != 0 || !_scene.Game.Entities.IsActive(look) || (terrain is not null && terrain.IsTile(look)))
        {
            return false;
        }

        Matrix4x4 world = _scene.Game.Transforms.GetWorld(look);
        ball = mesh.Sphere.Transform(in world);
        return true;
    }

    private void PickGround(TerrainTable terrain, in SurfaceRay seen, ref SurfaceHit hit)
    {
        // A hill before the room one looks into is cut away too.
        Vector3 start = seen.Ray.GetPoint(seen.RoomFrom);
        Ray beyond = new Ray(start, seen.Ray.Direction);
        Vector3 point;
        Vector3 normal;
        if (terrain.Raycast(in beyond, hit.Distance, out point, out normal))
        {
            hit.Entity = terrain.Ground;
            hit.Point = point;
            hit.Normal = normal;
            hit.Distance = seen.RoomFrom + Vector3.Distance(start, point);
            hit.IsGround = true;
        }
    }

    private void PickLook(Entity look, in SurfaceRay seen, ref SurfaceHit hit)
    {
        Matrix4x4 world = _scene.Game.Transforms.GetWorld(look);
        Matrix4x4 own;
        if (!Matrix4x4.Invert(world, out own))
        {
            return;
        }

        SurfaceRay inside = seen;
        inside.Ray = seen.Ray.Transform(in own);
        inside.IsMirrored = world.GetDeterminant() < 0;
        if ((Graphics.Meshes.GetFlags(look) & MeshFlags.Uncut) != 0)
        {
            inside.HideNothing();
        }

        MeshShape shape = GetShape(look);
        ReadOnlySpan<bool> twoSided = FindTwoSided(look);
        int triangle = shape.FindHit(in inside, twoSided, ref hit.Distance);
        if (triangle < 0)
        {
            return;
        }

        Vector3 place = inside.Ray.GetPoint(hit.Distance);
        Vector3 normal = shape.GetNormal(triangle, place);
        Matrix4x4 turn = Matrix4x4.Transpose(own);
        normal = Vector3.TransformNormal(normal, turn);
        hit.Entity = look;
        hit.Point = seen.Ray.GetPoint(hit.Distance);
        hit.Normal = Vector3.Normalize(normal);
        hit.Part = shape.GetPart(triangle);
        hit.IsGround = false;
    }

    // Whether each part of a look is drawn from both sides, until the next call.
    private ReadOnlySpan<bool> FindTwoSided(Entity look)
    {
        ReadOnlySpan<Material?> materials = Graphics.Meshes.GetMaterials(look);
        if (_twoSided.Length < materials.Length)
        {
            _twoSided = new bool[materials.Length * 2];
        }

        for (int part = 0; part < materials.Length; part++)
        {
            Material? material = materials[part];
            _twoSided[part] = material is not null && (material.Flags & MaterialFlags.TwoSided) != 0;
        }

        return new ReadOnlySpan<bool>(_twoSided, 0, materials.Length);
    }

    // The ray with what the cutaway hides along it, as the shader's IsCut has it.
    private SurfaceRay FindHidden(in Ray ray)
    {
        SurfaceRay seen = new SurfaceRay();
        seen.Ray = ray;
        seen.HideNothing();
        Cutaway cut = _scene.Game.Lighting.Indoors.Cutaway;
        Vector3 origin = IndoorVolumes.ToBox(cut.Turn, ray.Origin);
        Vector3 direction = IndoorVolumes.ToBox(cut.Turn, ray.Direction);
        Ray turned = new Ray(origin, direction);
        Vector3 margin = new Vector3(IndoorMargin);
        float entered;
        if (cut.OpensRoom && turned.IntersectBox(cut.RoomMin - margin, cut.RoomMax + margin, out entered))
        {
            seen.RoomFrom = entered;
        }

        Vector3 min = cut.HouseMin - margin;
        Vector3 max = cut.HouseMax + margin;
        min.Y = MathF.Max(min.Y, cut.Top + OverTop);
        if (cut.OpensHouse && min.Y < max.Y && turned.IntersectBox(min, max, out entered))
        {
            seen.HouseFrom = entered;
            seen.HouseTo = FindLeaving(in turned, min, max);
        }

        return seen;
    }

    // Where a ray that meets a box leaves it.
    private static float FindLeaving(in Ray ray, Vector3 min, Vector3 max)
    {
        Vector3 toMin = (min - ray.Origin) / ray.Direction;
        Vector3 toMax = (max - ray.Origin) / ray.Direction;
        Vector3 far = Vector3.Max(toMin, toMax);
        float across = MathF.Min(far.X, far.Z);
        return MathF.Min(across, far.Y);
    }
}
