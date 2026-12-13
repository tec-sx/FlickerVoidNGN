using FlickerVoid.EngineLegacy.Animation.Compression;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Compression;

/// <summary>Makes the preset file under test and names the joints of a skeleton's masks.</summary>
public sealed class CompressionPresetFileTestsBuilder
{
    private readonly Dictionary<string, string[]> _masks = new(StringComparer.Ordinal);

    public CompressionPresetFileTestsBuilder WithMask(string mask, params string[] joints)
    {
        _masks[mask] = joints;
        return this;
    }

    public IReadOnlyCollection<string> MaskJoints(string mask) => _masks.GetValueOrDefault(mask) ?? [];

    public CompressionPresetFile Build(Action<CompressionPresetFile>? set = null)
    {
        CompressionPresetFile file = new();
        set?.Invoke(file);
        return file;
    }
}
