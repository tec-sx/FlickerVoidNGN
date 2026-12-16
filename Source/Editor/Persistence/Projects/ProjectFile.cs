using System.Text.Json.Serialization;

namespace Straylight.Editor.Persistence.Projects;

/// <summary>A project file (<c>Name.slproject</c>): the game that builds the project's content, the scene the editor opens first and its splash.</summary>
public sealed class ProjectFile
{
    /// <summary>The schema the file names for text editors; the editor ignores it.</summary>
    [JsonPropertyName("$schema")]
    public string? Schema { get; set; }

    /// <summary>The project's name; none takes the file's.</summary>
    public string? Name { get; set; }

    /// <summary>The game's C# project, relative to the project file; building it builds the content.</summary>
    public string? Game { get; set; }

    /// <summary>The content folder the game is built from, relative to the project file; none is Content.</summary>
    public string? Content { get; set; }

    /// <summary>The scene to open, as a content path; none opens an empty world.</summary>
    public string? StartScene { get; set; }

    /// <summary>The image the editor's splash shows while the project builds, relative to the project file; none shows a star.</summary>
    public string? Splash { get; set; }
}
