using System.Text.Json;
using Straylight.Engine.Services.Resources;

namespace Straylight.Editor.Assets;

/// <summary>Reads the type a data file names (its <c>type</c>) without reading the rest, for pickers and checks that want one type.</summary>
public static class DataFileType
{
    /// <summary>The property naming a data file's type.</summary>
    public const string TypeProperty = "type";

    /// <summary>The <c>type</c> of the data file's object; null when it names none or can't be read.</summary>
    public static string? Read(string fullPath)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(fullPath);
            return Read(bytes);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static string? Read(ReadOnlySpan<byte> json)
    {
        Utf8JsonReader reader = new(json, JsonFiles.ReaderOptions);
        try
        {
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            {
                return null;
            }

            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                bool isType = reader.ValueTextEquals(TypeProperty);
                reader.Read();
                if (isType)
                {
                    return reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
                }

                reader.Skip();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}
