using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Straylight.Editor.Music.Files;

/// <summary>A shot's block as files write it: the bar it starts on.</summary>
public sealed class MusicShotBlockConverter : JsonConverter<MusicShotBlock>
{
    public override MusicShotBlock Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        MusicShotBlock block = new MusicShotBlock();
        block.Bar = reader.GetDouble();
        return block;
    }

    public override void Write(Utf8JsonWriter writer, MusicShotBlock value, JsonSerializerOptions options)
    {
        writer.WriteNumberValue(value.Bar);
    }
}
