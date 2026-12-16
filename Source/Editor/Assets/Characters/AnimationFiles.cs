using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Editor.Assets.Characters;

/// <summary>Reads the Framework's animation files the Character Tool shows: skeletons and blend spaces, by content path or from JSON as edited.</summary>
public static class AnimationFiles
{
    private static readonly AnimationTypes Types = new AnimationTypes();

    /// <summary>The skeleton at the content path; throws <see cref="IOException"/> or <see cref="InvalidDataException"/> when it can't be read.</summary>
    public static SkeletonFile ReadSkeleton(IContentManager content, string path)
    {
        string fullPath = content.GetFullPath(path);
        using FileStream stream = File.OpenRead(fullPath);
        return SkeletonFile.Read(stream, path);
    }

    /// <summary>The skeleton at the content path; null when it can't be read.</summary>
    public static SkeletonFile? FindSkeleton(IContentManager content, string path)
    {
        try
        {
            return ReadSkeleton(content, path);
        }
        catch (IOException)
        {
            return null;
        }
        catch (InvalidDataException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The blend space at the content path as edited; throws <see cref="IOException"/> or <see cref="InvalidDataException"/> when it can't be read.</summary>
    public static BlendSpaceFile ReadBlendSpace(UnsavedContent content, string path)
    {
        byte[] bytes = content.Read(path);
        return ReadBlendSpace(bytes, path);
    }

    /// <summary>The blend space at the content path as saved; throws <see cref="IOException"/> or <see cref="InvalidDataException"/> when it can't be read.</summary>
    public static BlendSpaceFile ReadBlendSpace(IContentManager content, string path)
    {
        string fullPath = content.GetFullPath(path);
        byte[] bytes = File.ReadAllBytes(fullPath);
        return ReadBlendSpace(bytes, path);
    }

    /// <summary>The blend space the JSON holds, as edited; throws <see cref="InvalidDataException"/> when it can't be read.</summary>
    public static BlendSpaceFile ReadBlendSpace(JsonNode json, string path)
    {
        string text = json.ToJsonString();
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        return ReadBlendSpace(bytes, path);
    }

    /// <summary>A blend space's file, of which anything of the wrong shape makes it unreadable, as the editor edits it.</summary>
    private static BlendSpaceFile ReadBlendSpace(byte[] bytes, string path)
    {
        using MemoryStream stream = new MemoryStream(bytes);
        AnimationReader reader = new AnimationReader(path, null, null, Types);
        BlendSpaceFile file = BlendSpaceFile.Read(stream, reader);
        if (reader.Problems.Count > 0)
        {
            throw new InvalidDataException(path + ": " + reader.Problems[0]);
        }

        return file;
    }
}
