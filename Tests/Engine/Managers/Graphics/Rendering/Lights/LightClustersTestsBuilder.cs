using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;

using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering.Lights;

/// <summary>
/// Builds light clusters for a camera at z = 5 looking down -Z on a 16:9 viewport, so each tile is square. By default the
/// camera is orthographic and 9 units high, which makes every tile one unit wide.
/// </summary>
internal sealed class LightClustersTestsBuilder
{
    public const float Near = 0.1f;
    public const float Far = 100;
    public const float CameraZ = 5;

    private readonly List<BoundingSphere> _lights = new List<BoundingSphere>();
    private CameraProjection _lens = CameraProjection.Orthographic(9, Near, Far);

    public LightClustersTestsBuilder WithPerspective(float fieldOfViewDegrees)
    {
        _lens = CameraProjection.Perspective(fieldOfViewDegrees, Near, Far);
        return this;
    }

    public LightClustersTestsBuilder WithLight(Vector3 position, float range)
    {
        _lights.Add(new BoundingSphere(position, range));
        return this;
    }

    /// <summary>Adds lights at random places in front of the camera, a few reaching behind it or past the view's sides.</summary>
    public LightClustersTestsBuilder WithScatteredLights(int count)
    {
        Random random = new Random(7);
        for (int index = 0; index < count; index++)
        {
            float x = (random.NextSingle() * 40) - 20;
            float y = (random.NextSingle() * 24) - 12;
            float z = CameraZ + 2 - (random.NextSingle() * 60);
            float range = 0.2f + (random.NextSingle() * 4);
            WithLight(new Vector3(x, y, z), range);
        }

        return this;
    }

    public LightClusters Build()
    {
        LightClusters clusters = new LightClusters();
        BuildInto(clusters);
        return clusters;
    }

    /// <summary>Moves one light and builds the same clusters again.</summary>
    public void Rebuild(LightClusters clusters, int light, Vector3 position)
    {
        _lights[light] = new BoundingSphere(position, _lights[light].Radius);
        BuildInto(clusters);
    }

    /// <summary>The lights whose sphere touches a cluster's box, tested one by one against every light.</summary>
    public uint[] Reaching(int cluster)
    {
        CameraView view = View();
        int tileX = cluster % LightClusters.TilesX;
        int tileY = (cluster / LightClusters.TilesX) % LightClusters.TilesY;
        int slice = cluster / (LightClusters.TilesX * LightClusters.TilesY);
        float sliceNear = SliceStart(slice);
        float sliceFar = SliceStart(slice + 1);
        Vector2 extent = new Vector2(1 / view.Projection.M11, 1 / view.Projection.M22);
        Vector2 low = new Vector2(-1 + (2f * tileX / LightClusters.TilesX), 1 - (2f * (tileY + 1) / LightClusters.TilesY)) * extent;
        Vector2 high = new Vector2(-1 + (2f * (tileX + 1) / LightClusters.TilesX), 1 - (2f * tileY / LightClusters.TilesY)) * extent;
        if (_lens.Kind == ProjectionKind.Perspective)
        {
            Vector2 lowNear = low * sliceNear;
            Vector2 lowFar = low * sliceFar;
            Vector2 highNear = high * sliceNear;
            Vector2 highFar = high * sliceFar;
            low = Vector2.Min(lowNear, lowFar);
            high = Vector2.Max(highNear, highFar);
        }

        Vector3 min = new Vector3(low, sliceNear);
        Vector3 max = new Vector3(high, sliceFar);
        List<uint> found = new List<uint>();
        for (int index = 0; index < _lights.Count; index++)
        {
            Vector3 center = Vector3.Transform(_lights[index].Center, view.View);
            center.Z = -center.Z;
            Vector3 closest = Vector3.Clamp(center, min, max);
            float radius = _lights[index].Radius;
            if (Vector3.DistanceSquared(closest, center) <= radius * radius)
            {
                found.Add((uint)index);
            }
        }

        return found.ToArray();
    }

    private void BuildInto(LightClusters clusters)
    {
        CameraView view = View();
        BoundingSphere[] lights = _lights.ToArray();
        clusters.Build(_lens, view, lights);
    }

    private CameraView View()
    {
        CameraSetup camera = CameraSetup.FromPose(_lens, new Vector3(0, 0, CameraZ), Quaternion.Identity);
        return CameraView.Create(camera, 1600, 900);
    }

    private float SliceStart(int slice)
    {
        float share = (float)slice / LightClusters.Slices;
        if (_lens.Kind == ProjectionKind.Perspective)
        {
            return Near * MathF.Pow(Far / Near, share);
        }

        return Near + ((Far - Near) * share);
    }
}
