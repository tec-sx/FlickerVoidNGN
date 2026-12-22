using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Kits.Dialogue;

/// <summary>
/// The scene kind <c>"dialogue": { "speaker": "Speaker.Keeper", "conversation": "Flows/Keeper.slflow" }</c>: who the entity speaks as
/// and the conversation talking to it starts. Its rows never change while playing, so saves leave it out.
/// </summary>
public sealed class DialogueKind : ComponentKind
{
    public const string Key = "dialogue";

    public readonly ComponentTable<Participant> Table = new ComponentTable<Participant>(8);

    private readonly DefinitionLibrary _definitions;
    private readonly TagRegistry _tags;

    public DialogueKind(DefinitionLibrary definitions, TagRegistry tags)
        : base(Key, 77)
    {
        SetFiles("conversation", new string[] { ".slflow" });
        SetDefaults("{ \"speaker\": \"\", \"conversation\": \"\" }");
        _definitions = definitions;
        _tags = tags;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement item = data[i];
            if (item.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its dialogue is not an object.");
                continue;
            }

            FieldReader fields = FieldReader.ForRow(item, this, context, i);
            SpeakerDefinition? speaker = null;
            string? name = fields.Text("speaker"u8);
            if (name is not null && name.Length > 0)
            {
                speaker = fields.Definition<SpeakerDefinition>("speaker"u8, _definitions, _tags);
                if (speaker is null)
                {
                    continue;
                }
            }

            Table.Remove(entities[i]);
            ref Participant row = ref Table.Add(entities[i]);
            row.Speaker = speaker;
            row.Conversation = fields.Text("conversation"u8, string.Empty);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        int at;
        if (Table.TryGetRow(entity, out at))
        {
            Participant row = Table.Rows[at];
            if (row.Speaker is not null)
            {
                writer.WriteString("speaker", _tags.GetName(row.Speaker.Id));
            }

            if (row.Conversation.Length > 0)
            {
                writer.WriteString("conversation", row.Conversation);
            }
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return Table.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        Table.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        if (Table.Count == 0)
        {
            return;
        }

        for (int i = 0; i < destroyed.Length; i++)
        {
            Table.Remove(destroyed[i]);
        }
    }
}
