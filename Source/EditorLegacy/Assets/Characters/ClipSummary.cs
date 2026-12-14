using System.Globalization;
using System.Text.Json;

using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>What a list of animations shows of a clip or blend space: whether it loops, and its length or how many clips it blends.</summary>
public readonly record struct ClipSummary(bool IsLoop, string Detail)
{
    /// <summary>Reads the file, and the built clip's header beside it for its length; a file that can't be read shows nothing.</summary>
    public static ClipSummary Read(IContentManager content, string path)
    {
        try
        {
            if (path.EndsWith(BlendSpaceFile.Extension, StringComparison.OrdinalIgnoreCase))
            {
                BlendSpaceFile blend = content.Load(path, AnimationJsonContext.Default.BlendSpaceFile);
                return new ClipSummary(true, $"{blend.Examples.Count} clips");
            }

            ClipFile clip = content.Load(path, AnimationJsonContext.Default.ClipFile);
            return new ClipSummary(clip.Loop, ReadLength(content, path));
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException)
        {
            return new ClipSummary(false, "");
        }
    }

    /// <summary>The clip's length from the built clip beside it in the content, or empty when it isn't built there.</summary>
    public static string ReadLength(IContentManager content, string path)
    {
        string built = content.GetFullPath(path + ".bin");
        if (!File.Exists(built))
        {
            return "";
        }

        using FileStream stream = File.OpenRead(built);
        float duration = ClipBinary.ReadDuration(stream);
        return string.Create(CultureInfo.InvariantCulture, $"{duration:0.00} s");
    }
}
