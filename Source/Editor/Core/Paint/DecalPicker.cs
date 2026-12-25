using System;
using System.Numerics;

using Straylight.Editor.Core.Scenes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Graphics.Volumes;

using SceneEntity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Paint;

/// <summary>Finds which of the scene's decals is seen under a ray: those that lie where it meets what the view shows, as the last frame drew them.</summary>
public sealed class DecalPicker
{
    // How much a surface has to turn its way for a decal to lie on it (DecalFacing in Laying.hlsl).
    private const float Facing = 0.2f;

    private readonly EditorScene _scene;
    private readonly SurfacePicker _surfaces;

    public DecalPicker(EditorScene scene, SurfacePicker surfaces)
    {
        _scene = scene;
        _surfaces = surfaces;
    }

    /// <summary>
    /// The topmost one, or null for none. Where the selected one lies too it stays, or the pick goes on from it: to the next beneath, and
    /// from the lowest to none, so that what they lie on comes after them.
    /// </summary>
    public SceneEntity? Pick(in Ray ray, SceneEntity? selected, bool goesOn)
    {
        RenderManager graphics = _scene.Game.Graphics!;
        DecalInstances rows = graphics.GetScene(RenderLayers.World).Decals;
        SurfaceHit hit;

        // The surfaces are searched only where a decal may lie, as the first search among thousands takes a while.
        if (!MeetsAny(rows, in ray) || !_surfaces.TryPick(in ray, out hit))
        {
            return null;
        }

        // What is seen from its back turns that way.
        if (Vector3.Dot(hit.Normal, ray.Direction) > 0)
        {
            hit.Normal = -hit.Normal;
        }

        Entity carrier = _scene.Game.Transforms.GetCarrier(hit.Entity);
        int over = -1;
        if (selected is not null)
        {
            Entity held = _scene.FindShown(selected);
            over = FindRow(graphics.Decals, held);
            if (over >= 0 && !Lies(rows, over, in hit, carrier))
            {
                over = -1;
            }

            if (over >= 0 && !goesOn)
            {
                return selected;
            }
        }

        SceneEntity? best = null;
        int bestRow = -1;
        ReadOnlySpan<Entity> decals = graphics.Decals.Entities;
        for (int index = 0; index < decals.Length; index++)
        {
            int row = FindRow(graphics.Decals, decals[index]);
            bool isBeneath = row >= 0 && (over < 0 || IsOver(rows, over, row));
            if (!isBeneath || (bestRow >= 0 && !IsOver(rows, row, bestRow)) || !Lies(rows, row, in hit, carrier))
            {
                continue;
            }

            SceneEntity? placed = _scene.FindPlaced(decals[index]);
            if (placed is not null)
            {
                best = placed;
                bestRow = row;
            }
        }

        return best;
    }

    // The decal's row among those the view shows; -1 for none.
    private static int FindRow(DecalTable decals, Entity entity)
    {
        return decals.Has(entity) && decals.GetLayer(entity) == RenderLayers.World ? decals.GetRow(entity) : -1;
    }

    private static bool MeetsAny(DecalInstances rows, in Ray ray)
    {
        for (int row = 0; row < rows.Count; row++)
        {
            Vector3 middle = new Vector3(rows.X[row], rows.Y[row], rows.Z[row]);
            float entered;
            if (ray.IntersectSphere(middle, rows.Reach[row], out entered))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsOver(DecalInstances rows, int row, int other)
    {
        if (rows.Order[row] != rows.Order[other])
        {
            return rows.Order[row] > rows.Order[other];
        }

        return rows.Added[row] > rows.Added[other];
    }

    private static bool Lies(DecalInstances rows, int row, in SurfaceHit hit, Entity carrier)
    {
        if (rows.Carrier[row] != (int)carrier.Value || !(rows.Opacity[row] > 0))
        {
            return false;
        }

        Quaternion back = Quaternion.Inverse(rows.Rotation[row]);
        Vector3 away = hit.Point - new Vector3(rows.X[row], rows.Y[row], rows.Z[row]);
        away = Vector3.Transform(away, back);
        Vector3 inside = Vector3.Abs(away) * 2;
        Vector3 size = rows.Size[row];
        if (inside.X > size.X || inside.Y > size.Y || inside.Z > size.Z)
        {
            return false;
        }

        Vector3 outward = Vector3.Transform(Vector3.UnitZ, rows.Rotation[row]);
        return Vector3.Dot(outward, hit.Normal) > Facing;
    }
}
