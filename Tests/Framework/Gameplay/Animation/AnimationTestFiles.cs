using System.IO;
using System.Text;

using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Tests;

/// <summary>Reads animation files from JSON text as a game reads them, with the built-in kinds and the tags given.</summary>
internal static class AnimationTestFiles
{
    public static AnimationReader CreateReader(TagRegistry? tags = null)
    {
        TagRegistry registry = tags ?? new TagRegistry();
        return new AnimationReader("Test", registry, new RuleTypes(registry), new AnimationTypes());
    }

    public static MemoryStream ToStream(string json)
    {
        return new MemoryStream(Encoding.UTF8.GetBytes(json));
    }

    /// <summary>The setup file the text holds, which must read without problems.</summary>
    public static PoseGraphFile ReadGraph(string json, TagRegistry? tags = null)
    {
        AnimationReader reader = CreateReader(tags);
        using MemoryStream stream = ToStream(json);
        PoseGraphFile file = PoseGraphFile.Read(stream, reader);
        reader.Problems.Should().BeEmpty();
        return file;
    }

    public static BlendSpaceFile ReadBlendSpace(string json)
    {
        AnimationReader reader = CreateReader();
        using MemoryStream stream = ToStream(json);
        BlendSpaceFile file = BlendSpaceFile.Read(stream, reader);
        reader.Problems.Should().BeEmpty();
        return file;
    }
}
