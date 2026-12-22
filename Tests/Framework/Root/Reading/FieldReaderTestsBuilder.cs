using System.Text.Json;
using Straylight.Framework.Reading;

namespace Straylight.Framework.Tests.Reading;

/// <summary>Builds a field reader over one JSON object of a file, keeping what it tells.</summary>
internal sealed class FieldReaderTestsBuilder : IDisposable
{
    private JsonDocument? _document;

    public List<string> Problems { get; } = new List<string>();

    public FieldReader Read(string json)
    {
        _document?.Dispose();
        _document = JsonDocument.Parse(json);
        return FieldReader.ForFile(_document.RootElement, "Moods/Dusk.slmood", Problems);
    }

    public FieldReader ReadSilently(string json)
    {
        _document?.Dispose();
        _document = JsonDocument.Parse(json);
        return FieldReader.Silent(_document.RootElement);
    }

    public FieldReader ReadRule(string json, string where)
    {
        _document?.Dispose();
        _document = JsonDocument.Parse(json);
        return FieldReader.ForRule(_document.RootElement, where);
    }

    public void Dispose()
    {
        _document?.Dispose();
    }
}
