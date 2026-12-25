using System;
using System.Text.Json;
using Straylight.Extensions.Props.Files;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Props;

/// <summary>
/// Props in scene files: <c>"prop": { "file": "Extensions/Props/Crate.slprop", "variant": "Red", "wear": 0.7, "body": "loose",
/// "on": true, "broken": true, "broke": [effects] }</c>, standing where its entity is placed, or lying there in pieces. It is its own look and body, so its entity takes no
/// <c>solid</c>, <c>rigidBody</c> or <c>meshLook</c>. Read before joints, so one finds its body.
/// </summary>
public sealed class PropKind : ComponentKind
{
    public const string Key = "prop";

    private static readonly string[] BodyNames = new string[] { "", "still", "loose" };

    private readonly PropTable _props;
    private readonly PropLibrary _library;
    private readonly RuleTypes _rules;

    internal PropKind(PropTable props, PropLibrary library, RuleTypes rules)
        : base(Key, 11)
    {
        BelongsToWorld = true;
        Exclude("solid");
        Exclude("rigidBody");
        Exclude("meshLook");
        SetFiles("file", new string[] { PropFile.Extension });
        SetRange("wear", 0, 1);
        SetDefaults("{ \"file\": \"\", \"variant\": \"\", \"wear\": 0 }");
        SetStart("{ \"file\": \"" + PropsExtension.Crate + "\" }");
        _props = props;
        _library = library;
        _rules = rules;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            string path = fields.Text("file"u8, string.Empty);
            PropPlacement placement = PropPlacement.Default();
            placement.Variant = fields.Text("variant"u8, string.Empty);
            placement.Wear = fields.Number("wear"u8, 0, 0, 1);
            int body = fields.Word("body"u8, BodyNames, 0);
            if (body > 0)
            {
                placement.Body = (PropBodyType)(body - 1);
            }

            JsonElement on;
            if (fields.TryGet("on"u8, out on))
            {
                placement.On = fields.Switch("on"u8, false);
            }

            placement.IsBroken = fields.Switch("broken"u8, false);
            placement.Broke = fields.Effects("broke"u8, _rules, out placement.BrokeJson);
            PropFile? file = null;
            if (path.Length > 0)
            {
                file = _library.Find(path);
            }

            if (file is null)
            {
                fields.Tell("file"u8, "names no prop that can be read.");
                continue;
            }

            try
            {
                _props.Add(entities[i], file, in placement);
            }
            catch (ArgumentException exception)
            {
                context.Problem(i, exception.Message);
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        ref PropRow row = ref _props.Get(entity);
        writer.WriteStartObject();
        writer.WriteString("file", row.Model.File.Path);
        if (row.Placed.Variant.Length > 0)
        {
            writer.WriteString("variant", row.Placed.Variant);
        }

        if (row.Placed.Wear > 0)
        {
            writer.WriteNumber("wear", row.Placed.Wear);
        }

        if (row.Placed.Body.HasValue)
        {
            writer.WriteString("body", BodyNames[(int)row.Placed.Body.Value + 1]);
        }

        if (row.Placed.On.HasValue)
        {
            writer.WriteBoolean("on", row.Placed.On.Value);
        }

        if (row.Placed.IsBroken)
        {
            writer.WriteBoolean("broken", true);
        }

        if (row.Placed.BrokeJson is not null)
        {
            writer.WritePropertyName("broke");
            writer.WriteRawValue(row.Placed.BrokeJson);
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _props.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _props.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _props.RemoveDestroyed(destroyed);
    }
}
