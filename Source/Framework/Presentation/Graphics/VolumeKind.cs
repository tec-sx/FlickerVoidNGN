using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Presentation.Graphics;

/// <summary>
/// What a volume means to graphics, one kind each, on an entity with a <c>volume</c> whose shape and size it takes: <c>"fog":
/// { "density": 0.2, "color": [1, 1, 1], "edgeSoftness": 0.3, "heightFalloff": 0, "noise": 0, "noiseScale": 4, "windSpeed": 0.4 }</c>
/// (centred on the entity, a ball's fog round; numbers kept within the ranges the kind names),
/// <c>"indoor": { "ambient": 0.2, "outsideMuted": 0.8 }</c> and <c>"probes": { "counts": [3, 2, 3], "baked": "Light/Hall.slprobes" }</c>,
/// each with a <c>layer</c> at will. Not saved: nothing about a volume changes while playing.
/// </summary>
internal sealed class VolumeKind : ComponentKind
{
    public const int Fog = 0;
    public const int Indoor = 1;
    public const int Probes = 2;

    // The thickest a fog volume is, a metre of it hiding nearly nine tenths of what lies behind.
    private const float MaximumDensity = 2;

    // The smallest blobs the fog's noise makes, in world units.
    private const float MinimumNoiseScale = 0.1f;

    internal static readonly string[] Keys = new string[] { "fog", "indoor", "probes" };

    private readonly RenderManager _graphics;
    private readonly VolumeShapes _shapes;
    private readonly ResourceManager _resources;
    private readonly int _volume;
    private readonly Dictionary<IrradianceProbes, string> _baked = new Dictionary<IrradianceProbes, string>();

    public VolumeKind(RenderManager graphics, VolumeShapes shapes, ResourceManager resources, int volume)
        : base(Keys[volume], 43 + volume)
    {
        _graphics = graphics;
        _shapes = shapes;
        _resources = resources;
        _volume = volume;
        if (volume == Fog)
        {
            SetRange("density", 0, MaximumDensity);
            SetRange("edgeSoftness", 0, 1);
            SetMinimum("heightFalloff", 0);
            SetMinimum("noise", 0);
            SetMinimum("noiseScale", MinimumNoiseScale);
            SetMinimum("windSpeed", 0);
        }
        else if (volume == Indoor)
        {
            SetMinimum("ambient", 0);
            SetRange("outsideMuted", 0, 1);
        }
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        VolumeTable volumes = _graphics.Volumes;
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (!GraphicsScenes.IsObject(row, context, i, "volume"))
            {
                continue;
            }

            int layer;
            if (!GraphicsScenes.TryReadLayer(row, context, i, out layer))
            {
                continue;
            }

            Entity entity = entities[i];
            VolumeShape shape;
            if (!_shapes.TryGet(entity, out shape))
            {
                context.Problem(i, "its " + Keys[_volume] + " has no volume to fill: give the entity a volume.");
                continue;
            }

            if (_volume == Fog)
            {
                FogVolume fog = ReadFog(row);
                fog.Size = shape.Size;
                if (shape.Type == VolumeShapeType.Ball)
                {
                    fog.Shape = FogShape.Ball;
                }

                volumes.AddFog(entity, in fog);
            }
            else if (_volume == Indoor)
            {
                IndoorDescription indoor = new IndoorDescription(shape.Size, 0.2f, 0.8f);
                indoor.Ambient = GraphicsScenes.ReadNumber(row, "ambient"u8, indoor.Ambient);
                indoor.OutsideMuted = GraphicsScenes.ReadNumber(row, "outsideMuted"u8, indoor.OutsideMuted);
                volumes.AddIndoor(entity, in indoor);
            }
            else
            {
                ProbeDescription probes = ReadProbes(row, shape.Size, context, i);
                volumes.AddProbes(entity, in probes);
            }

            volumes.SetLayer(entity, layer);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        VolumeTable volumes = _graphics.Volumes;
        writer.WriteStartObject();
        if (_volume == Fog)
        {
            FogVolume fog = volumes.GetFog(entity);
            writer.WriteNumber("density", fog.Density);
            GraphicsScenes.WriteVector(writer, "color", fog.Color);
            writer.WriteNumber("edgeSoftness", fog.EdgeSoftness);
            writer.WriteNumber("heightFalloff", fog.HeightFalloff);
            writer.WriteNumber("noise", fog.Noise);
            writer.WriteNumber("noiseScale", fog.NoiseScale);
            writer.WriteNumber("windSpeed", fog.WindSpeed);
        }
        else if (_volume == Indoor)
        {
            IndoorDescription indoor = volumes.GetIndoor(entity);
            writer.WriteNumber("ambient", indoor.Ambient);
            writer.WriteNumber("outsideMuted", indoor.OutsideMuted);
        }
        else
        {
            ProbeDescription probes = volumes.GetProbes(entity);
            writer.WriteStartArray("counts");
            writer.WriteNumberValue(probes.CountX);
            writer.WriteNumberValue(probes.CountY);
            writer.WriteNumberValue(probes.CountZ);
            writer.WriteEndArray();
            string? baked;
            if (probes.Baked is not null && _baked.TryGetValue(probes.Baked, out baked))
            {
                writer.WriteString("baked", baked);
            }
        }

        GraphicsScenes.WriteLayer(writer, volumes.GetLayer(entity));
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        VolumeTable volumes = _graphics.Volumes;
        return volumes.Has(entity) && volumes.GetKind(entity) == _volume;
    }

    public override void Remove(Entity entity)
    {
        if (Has(entity))
        {
            _graphics.Volumes.Remove(entity);
        }
    }

    // The Render Manager forgets destroyed entities in all its tables at once.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }

    private static FogVolume ReadFog(JsonElement row)
    {
        FogVolume fog = FogVolume.Default();
        fog.Density = GraphicsScenes.ReadNumber(row, "density"u8, fog.Density);
        fog.Color = GraphicsScenes.ReadVector(row, "color"u8, fog.Color);
        fog.EdgeSoftness = GraphicsScenes.ReadNumber(row, "edgeSoftness"u8, fog.EdgeSoftness);
        fog.HeightFalloff = GraphicsScenes.ReadNumber(row, "heightFalloff"u8, fog.HeightFalloff);
        fog.Noise = GraphicsScenes.ReadNumber(row, "noise"u8, fog.Noise);
        fog.NoiseScale = GraphicsScenes.ReadNumber(row, "noiseScale"u8, fog.NoiseScale);
        fog.WindSpeed = GraphicsScenes.ReadNumber(row, "windSpeed"u8, fog.WindSpeed);
        fog.Density = Math.Clamp(fog.Density, 0, MaximumDensity);
        fog.EdgeSoftness = Math.Clamp(fog.EdgeSoftness, 0, 1);
        fog.HeightFalloff = MathF.Max(fog.HeightFalloff, 0);
        fog.Noise = MathF.Max(fog.Noise, 0);
        fog.NoiseScale = MathF.Max(fog.NoiseScale, MinimumNoiseScale);
        fog.WindSpeed = MathF.Max(fog.WindSpeed, 0);
        return fog;
    }

    // Baked probes that can't be read, or were baked with other counts, are told and left out.
    private ProbeDescription ReadProbes(JsonElement row, Vector3 size, SceneContext context, int index)
    {
        ProbeDescription probes = new ProbeDescription(size, 1, 1, 1);
        Span<float> counts = stackalloc float[3];
        JsonElement value;
        if (row.TryGetProperty("counts"u8, out value) && GraphicsScenes.ReadNumbers(value, counts))
        {
            probes.CountX = (int)counts[0];
            probes.CountY = (int)counts[1];
            probes.CountZ = (int)counts[2];
        }

        string baked = GraphicsScenes.ReadText(row, "baked"u8, "");
        if (baked.Length == 0)
        {
            return probes;
        }

        IrradianceProbes? read;
        string? problem;
        if (!_resources.TryLoad<IrradianceProbes>(baked, out read, out problem))
        {
            context.Problem(index, "its baked probes " + baked + " can't be read: " + problem);
            return probes;
        }

        if (read!.CountX != probes.CountX || read.CountY != probes.CountY || read.CountZ != probes.CountZ)
        {
            context.Problem(index, "its baked probes " + baked + " were baked with other counts; bake them again.");
            return probes;
        }

        probes.Baked = read;
        _baked[read] = baked;
        return probes;
    }
}
