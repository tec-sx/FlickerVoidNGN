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
/// Volumes in scene files, one kind each: <c>"fogVolume": { "shape": "box", "size": [4, 3, 4], "density": 0.2, "color": [1, 1, 1],
/// "edgeSoftness": 0.3, "heightFalloff": 0, "noise": 0 }</c> (shape <c>box</c> or <c>ball</c>), <c>"indoorVolume": { "size": [6, 3, 6],
/// "ambient": 0.2, "outsideMuted": 0.8 }</c> and <c>"probeVolume": { "size": [6, 3, 6], "counts": [3, 2, 3], "baked": "Light/Hall.slprobes" }</c>,
/// each with a <c>layer</c> at will. Not saved: nothing about a volume changes while playing.
/// </summary>
internal sealed class VolumeKind : ComponentKind
{
    public const int Fog = 0;
    public const int Indoor = 1;
    public const int Probes = 2;

    internal static readonly string[] Keys = new string[] { "fogVolume", "indoorVolume", "probeVolume" };

    private readonly RenderManager _graphics;
    private readonly ResourceManager _resources;
    private readonly int _volume;
    private readonly Dictionary<IrradianceProbes, string> _baked = new Dictionary<IrradianceProbes, string>();

    public VolumeKind(RenderManager graphics, ResourceManager resources, int volume)
        : base(Keys[volume], 43 + volume)
    {
        SetChoices("shape", new string[] { "box", "ball" });
        _graphics = graphics;
        _resources = resources;
        _volume = volume;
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
            if (_volume == Fog)
            {
                FogVolume fog = ReadFog(row, context, i);
                volumes.AddFog(entity, in fog);
            }
            else if (_volume == Indoor)
            {
                IndoorDescription indoor = new IndoorDescription(Vector3.One, 0.2f, 0.8f);
                indoor.Size = GraphicsScenes.ReadVector(row, "size"u8, indoor.Size);
                indoor.Ambient = GraphicsScenes.ReadNumber(row, "ambient"u8, indoor.Ambient);
                indoor.OutsideMuted = GraphicsScenes.ReadNumber(row, "outsideMuted"u8, indoor.OutsideMuted);
                volumes.AddIndoor(entity, in indoor);
            }
            else
            {
                ProbeDescription probes = ReadProbes(row, context, i);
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
            string shape = "box";
            if (fog.Shape == FogShape.Ball)
            {
                shape = "ball";
            }

            writer.WriteString("shape", shape);
            GraphicsScenes.WriteVector(writer, "size", fog.Size);
            writer.WriteNumber("density", fog.Density);
            GraphicsScenes.WriteVector(writer, "color", fog.Color);
            writer.WriteNumber("edgeSoftness", fog.EdgeSoftness);
            writer.WriteNumber("heightFalloff", fog.HeightFalloff);
            writer.WriteNumber("noise", fog.Noise);
        }
        else if (_volume == Indoor)
        {
            IndoorDescription indoor = volumes.GetIndoor(entity);
            GraphicsScenes.WriteVector(writer, "size", indoor.Size);
            writer.WriteNumber("ambient", indoor.Ambient);
            writer.WriteNumber("outsideMuted", indoor.OutsideMuted);
        }
        else
        {
            ProbeDescription probes = volumes.GetProbes(entity);
            GraphicsScenes.WriteVector(writer, "size", probes.Size);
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

    private static FogVolume ReadFog(JsonElement row, SceneContext context, int index)
    {
        FogVolume fog = FogVolume.Default();
        string shape = GraphicsScenes.ReadText(row, "shape"u8, "box");
        if (shape == "ball")
        {
            fog.Shape = FogShape.Ball;
        }
        else if (shape != "box")
        {
            context.Problem(index, "its fog's shape " + shape + " is neither box nor ball; it is a box.");
        }

        fog.Size = GraphicsScenes.ReadVector(row, "size"u8, fog.Size);
        fog.Density = GraphicsScenes.ReadNumber(row, "density"u8, fog.Density);
        fog.Color = GraphicsScenes.ReadVector(row, "color"u8, fog.Color);
        fog.EdgeSoftness = GraphicsScenes.ReadNumber(row, "edgeSoftness"u8, fog.EdgeSoftness);
        fog.HeightFalloff = GraphicsScenes.ReadNumber(row, "heightFalloff"u8, fog.HeightFalloff);
        fog.Noise = GraphicsScenes.ReadNumber(row, "noise"u8, fog.Noise);
        return fog;
    }

    // Baked probes that can't be read, or were baked with other counts, are told and left out.
    private ProbeDescription ReadProbes(JsonElement row, SceneContext context, int index)
    {
        ProbeDescription probes = new ProbeDescription(Vector3.One, 1, 1, 1);
        probes.Size = GraphicsScenes.ReadVector(row, "size"u8, probes.Size);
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
