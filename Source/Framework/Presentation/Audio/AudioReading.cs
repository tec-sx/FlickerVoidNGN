using System;
using System.IO;
using System.Text.Json;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Reading;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>What Audio's files and the extensions that read the same way share beyond <see cref="FieldReader"/>: parsing and buses.</summary>
public static class AudioReading
{
    private static readonly JsonDocumentOptions Options = CreateOptions();

    private static readonly string[] BusNames = new string[] { "master", "music", "ambience", "effects", "dialogue", "interface" };

    /// <summary>Parses a whole file, comments and trailing commas allowed; a file that is not JSON throws <see cref="InvalidDataException"/>.</summary>
    public static JsonDocument Parse(Stream file, string path)
    {
        try
        {
            return JsonDocument.Parse(file, Options);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(path + " is not valid JSON: " + exception.Message, exception);
        }
    }

    /// <summary>A bus by its name (<c>music</c>, <c>ambience</c>, <c>effects</c>, <c>dialogue</c>, <c>interface</c>), the fallback when left out; false for a name that is none of them.</summary>
    public static bool TryReadBus(FieldReader fields, ReadOnlySpan<byte> name, AudioBusType fallback, out AudioBusType bus)
    {
        bus = fallback;
        string text = fields.Text(name, "");
        if (text.Length == 0)
        {
            return true;
        }

        for (int i = 0; i < BusNames.Length; i++)
        {
            if (string.Equals(BusNames[i], text, StringComparison.OrdinalIgnoreCase))
            {
                bus = (AudioBusType)i;
                return true;
            }
        }

        return false;
    }

    public static string GetBusName(AudioBusType bus)
    {
        return BusNames[(int)bus];
    }

    private static JsonDocumentOptions CreateOptions()
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        return options;
    }
}
