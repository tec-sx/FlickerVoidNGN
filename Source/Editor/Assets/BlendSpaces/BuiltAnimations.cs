using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

using Straylight.Editor.Assets.Characters;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;

namespace Straylight.Editor.Assets.BlendSpaces;

/// <summary>
/// The clips and blend spaces a blend space is built from, as the content build left them: each clip's <c>.slclip.bin</c> beside it and
/// each blend space read from its file, each read once and kept until disposed.
/// </summary>
public sealed class BuiltAnimations : IAnimationAssets, IDisposable
{
    public static readonly AnimationTypes Types = new AnimationTypes();

    private const string BuiltSuffix = ".bin";

    private readonly IContentManager _content;
    private readonly Dictionary<string, Clip?> _clips = new Dictionary<string, Clip?>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, BlendSpace?> _spaces = new Dictionary<string, BlendSpace?>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _building = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public BuiltAnimations(IContentManager content)
    {
        _content = content;
    }

    public Clip? FindClip(string path)
    {
        Clip? clip;
        if (_clips.TryGetValue(path, out clip))
        {
            return clip;
        }

        clip = ReadClip(path);
        _clips[path] = clip;
        return clip;
    }

    public BlendSpace? FindBlendSpace(string path)
    {
        BlendSpace? space;
        if (_spaces.TryGetValue(path, out space))
        {
            return space;
        }

        // A blend space naming itself, or one that names it, is none.
        if (!_building.Add(path))
        {
            return null;
        }

        try
        {
            BlendSpaceFile file = AnimationFiles.ReadBlendSpace(_content, path);
            space = BlendSpace.Build(path, file, this, Types);
        }
        catch (IOException)
        {
            space = null;
        }
        catch (InvalidDataException)
        {
            space = null;
        }
        catch (JsonException)
        {
            space = null;
        }

        _building.Remove(path);
        _spaces[path] = space;
        return space;
    }

    public void Dispose()
    {
        _clips.Clear();
        _spaces.Clear();
    }

    private Clip? ReadClip(string path)
    {
        string built = _content.GetFullPath(path + BuiltSuffix);
        if (!File.Exists(built))
        {
            return null;
        }

        try
        {
            using FileStream stream = File.OpenRead(built);
            return ClipBinary.Read(stream);
        }
        catch (IOException)
        {
            return null;
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }
}
