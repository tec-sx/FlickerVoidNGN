using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Graphics.Batches;

/// <summary>
/// Batches standing on entities in scene files: <c>"instanceBatch": { "mesh": "Models/Tuft.glb", "materials": [ ... ], "minScale": 0.8,
/// "maxScale": 1.2, "visible": true, "layer": 0, "copies": [ [x, y, z, turn, scale, variant, windPhase], ... ] }</c>, each copy in the entity's space, its turn
/// about the vertical in degrees, its scale from 0 (the smallest) to 1 (the largest), the last two left out at will. Not saved.
/// </summary>
internal sealed class InstanceBatchKind : ComponentKind
{
    public const string Key = "instanceBatch";

    private readonly RenderManager _graphics;
    private readonly GraphicsScenes _scenes;
    private readonly List<Instance> _read = new List<Instance>();

    public InstanceBatchKind(RenderManager graphics, GraphicsScenes scenes)
        : base(Key, 46)
    {
        _graphics = graphics;
        _scenes = scenes;
        SetRange("minScale", 0.001, 1000);
        SetRange("maxScale", 0.001, 1000);
        SetWhole("layer");
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);

            Mesh? mesh;
            if (!_scenes.TryReadMesh(fields, context, i, out mesh))
            {
                continue;
            }

            int layer;
            if (!GraphicsScenes.TryReadLayer(fields, context, i, out layer))
            {
                continue;
            }

            Material[] materials = _scenes.ReadMaterials(fields, context, i);
            float minScale = fields.Number("minScale"u8, 1);
            float maxScale = fields.Number("maxScale"u8, 1);
            ReadCopies(fields, context, i);
            Span<Instance> copies = CollectionsMarshal.AsSpan(_read);
            BatchHandle batch = _graphics.Batches.AddTo(entities[i], mesh!, materials, copies, minScale, maxScale);
            _graphics.Batches.SetLayer(batch, layer);
            _graphics.Batches.SetVisible(batch, fields.Switch("visible"u8, true));
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        InstanceBatchTable batches = _graphics.Batches;
        BatchHandle batch = batches.Get(entity);
        writer.WriteStartObject();
        _scenes.WriteMesh(writer, batches.GetMesh(batch));
        GraphicsScenes.WriteMaterials(writer, "materials", batches.GetMaterials(batch));
        writer.WriteNumber("minScale", batches.GetMinScale(batch));
        writer.WriteNumber("maxScale", batches.GetMaxScale(batch));
        if (!batches.IsVisible(batch))
        {
            writer.WriteBoolean("visible", false);
        }

        GraphicsScenes.WriteLayer(writer, batches.GetLayer(batch));
        writer.WriteStartArray("copies");
        ReadOnlySpan<Instance> copies = batches.GetCopies(batch);
        for (int i = 0; i < copies.Length; i++)
        {
            Instance copy = copies[i];
            writer.WriteStartArray();
            writer.WriteNumberValue(copy.Position.X);
            writer.WriteNumberValue(copy.Position.Y);
            writer.WriteNumberValue(copy.Position.Z);
            writer.WriteNumberValue(MathF.Round(copy.Turn * 180 / MathF.PI, 2));
            writer.WriteNumberValue(MathF.Round(copy.Scale, 3));
            writer.WriteNumberValue(copy.Variant);
            writer.WriteNumberValue(copy.WindPhase);
            writer.WriteEndArray();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _graphics.Batches.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _graphics.Batches.Remove(entity);
    }

    // The Render Manager forgets destroyed entities in all its tables at once.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }

    private void ReadCopies(FieldReader fields, SceneContext context, int index)
    {
        _read.Clear();
        JsonElement value;
        if (!fields.TryGetList("copies"u8, out value))
        {
            context.Problem(index, "its batch has no copies.");
            return;
        }

        Span<float> numbers = stackalloc float[7];
        foreach (JsonElement copy in value.EnumerateArray())
        {
            if (copy.ValueKind != JsonValueKind.Array || copy.GetArrayLength() < 5 || copy.GetArrayLength() > 7)
            {
                context.Problem(index, "a copy of its batch is not [x, y, z, turn, scale] with its variant and wind phase at will.");
                continue;
            }

            int count = copy.GetArrayLength();
            numbers.Clear();
            if (!FieldReader.TryReadNumbers(copy, numbers.Slice(0, count)))
            {
                context.Problem(index, "a copy of its batch holds something other than numbers.");
                continue;
            }

            Vector3 position = new Vector3(numbers[0], numbers[1], numbers[2]);
            float turn = numbers[3] * MathF.PI / 180;
            _read.Add(new Instance(position, turn, numbers[4], (byte)numbers[5], (byte)numbers[6]));
        }
    }
}
