using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>
/// Cameras in scene files: <c>"camera": { "projection": "perspective", "fieldOfView": 50, "near": 0.1, "far": 200, "lens":
/// "Cameras/Main.sllens", "shake": { ... }, "punch": { ... }, "limits": { "min": [...], "max": [...] } }</c>, each value left out for
/// its default (an orthographic one names its <c>height</c>). Saves keep a zoom once it was set.
/// </summary>
internal sealed class CameraKind : ComponentKind
{
    public const string Key = "camera";

    private readonly CameraTable _cameras;

    public CameraKind(CameraTable cameras)
        : base(Key, 60)
    {
        SetChoices("projection", new string[] { "perspective", "orthographic" });
        _cameras = cameras;
    }

    public override bool IsSaved
    {
        get
        {
            return true;
        }
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        CameraDescription defaults = CameraDescription.CreateDefault();
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its camera is not an object.");
                continue;
            }

            FieldReader fields = FieldReader.ForRow(row, this, context, i);

            Entity entity = entities[i];

            CameraDescription description = defaults;
            string projection = fields.Text("projection"u8, "perspective");
            float near = fields.Number("near"u8, 0.1f, 0.001f, float.MaxValue);
            float far = fields.Number("far"u8, 200, near * 2, float.MaxValue);
            if (string.Equals(projection, "orthographic", StringComparison.OrdinalIgnoreCase))
            {
                float height = fields.Number("height"u8, 10, 0.01f, float.MaxValue);
                description.Projection = CameraProjection.Orthographic(height, near, far);
            }
            else
            {
                if (!string.Equals(projection, "perspective", StringComparison.OrdinalIgnoreCase))
                {
                    context.Problem(i, "its camera's projection is " + projection + ", not perspective or orthographic, so it is perspective.");
                }

                float field = fields.Number("fieldOfView"u8, 50, 1, 179);
                description.Projection = CameraProjection.Perspective(field, near, far);
            }

            description.Lens = fields.Text("lens"u8, "");
            FieldReader part = fields.Inside("shake"u8);
            if (part.IsObject)
            {
                description.ShakePosition = part.Number("position"u8, defaults.ShakePosition, 0, float.MaxValue);
                description.ShakeRotation = part.Number("rotation"u8, defaults.ShakeRotation, 0, float.MaxValue);
                description.ShakeFrequency = part.Number("frequency"u8, defaults.ShakeFrequency, 0, float.MaxValue);
                description.ShakeFalloff = part.Number("falloff"u8, defaults.ShakeFalloff, 0.01f, float.MaxValue);
                description.ShakeConstant = part.Number("constant"u8, defaults.ShakeConstant, 0, 1);
            }

            part = fields.Inside("punch"u8);
            if (part.IsObject)
            {
                description.PunchAmount = part.Number("amount"u8, defaults.PunchAmount);
                description.PunchAttack = part.Number("attack"u8, defaults.PunchAttack, 0.001f, float.MaxValue);
                description.PunchRelease = part.Number("release"u8, defaults.PunchRelease, 0.001f, float.MaxValue);
            }

            part = fields.Inside("limits"u8);
            if (part.IsObject)
            {
                Vector3 min = part.Vector("min"u8, defaults.LimitMin);
                Vector3 max = part.Vector("max"u8, defaults.LimitMax);
                description.HasLimits = true;
                description.LimitMin = Vector3.Min(min, max);
                description.LimitMax = Vector3.Max(min, max);
            }

            _cameras.Add(entity, in description);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        ref readonly CameraDescription description = ref _cameras.GetDescription(entity);
        CameraDescription defaults = CameraDescription.CreateDefault();
        CameraProjection projection = description.Projection;
        writer.WriteStartObject();
        if (projection.Kind == ProjectionKind.Orthographic)
        {
            writer.WriteString("projection", "orthographic");
            if (projection.OrthographicHeight != 10)
            {
                writer.WriteNumber("height", projection.OrthographicHeight);
            }
        }
        else if (projection.FieldOfView != 50)
        {
            writer.WriteNumber("fieldOfView", projection.FieldOfView);
        }

        if (projection.NearPlane != 0.1f)
        {
            writer.WriteNumber("near", projection.NearPlane);
        }

        if (projection.FarPlane != 200)
        {
            writer.WriteNumber("far", projection.FarPlane);
        }

        if (description.Lens.Length > 0)
        {
            writer.WriteString("lens", description.Lens);
        }

        bool shaken = description.ShakePosition != defaults.ShakePosition || description.ShakeRotation != defaults.ShakeRotation
            || description.ShakeFrequency != defaults.ShakeFrequency || description.ShakeFalloff != defaults.ShakeFalloff
            || description.ShakeConstant != defaults.ShakeConstant;
        if (shaken)
        {
            writer.WriteStartObject("shake");
            writer.WriteNumber("position", description.ShakePosition);
            writer.WriteNumber("rotation", description.ShakeRotation);
            writer.WriteNumber("frequency", description.ShakeFrequency);
            writer.WriteNumber("falloff", description.ShakeFalloff);
            writer.WriteNumber("constant", description.ShakeConstant);
            writer.WriteEndObject();
        }

        bool punched = description.PunchAmount != defaults.PunchAmount || description.PunchAttack != defaults.PunchAttack
            || description.PunchRelease != defaults.PunchRelease;
        if (punched)
        {
            writer.WriteStartObject("punch");
            writer.WriteNumber("amount", description.PunchAmount);
            writer.WriteNumber("attack", description.PunchAttack);
            writer.WriteNumber("release", description.PunchRelease);
            writer.WriteEndObject();
        }

        if (description.HasLimits)
        {
            writer.WriteStartObject("limits");
            DirectionReading.WriteVector(writer, "min", description.LimitMin);
            DirectionReading.WriteVector(writer, "max", description.LimitMax);
            writer.WriteEndObject();
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _cameras.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _cameras.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _cameras.RemoveDestroyed(destroyed);
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!_cameras.Has(entity) || !_cameras.WasZoomed(entity))
            {
                continue;
            }

            writer.Write(names.GetId(entity));
            writer.Write(_cameras.GetZoom(entity));
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            float zoom = reader.ReadNumber();
            Entity entity = names.Find(id);
            if (!entity.IsNone && _cameras.Has(entity))
            {
                _cameras.SetZoom(entity, zoom);
            }
        }
    }
}
