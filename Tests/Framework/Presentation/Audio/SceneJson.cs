using System.IO;
using System.Text;
using System.Text.Json;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Presentation.Audio.Tests;

/// <summary>Writes one row of a kind as its scene file holds it.</summary>
internal static class SceneJson
{
    public static string Write(Game game, Entity entity, string kind)
    {
        ComponentKind? found = game.Components.Find(kind);
        found.Should().NotBeNull();
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            found!.Write(entity, writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
