using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Reading;

namespace Straylight.Framework;

/// <summary>
/// A game's project file, <c>Name.slproject</c> in the Game project's <c>Config</c> folder: what the game is called, its version, the scene
/// it starts in and the editor's splash. The files beside it that carry its name are the game's too, each found by its extension: its
/// settings (<c>.slsettings</c>), its input map (<c>.slinput</c>) and its tags (<c>.sltags</c>).
/// </summary>
public sealed class ProjectFile
{
    public const string Extension = ".slproject";
    public const string SettingsExtension = ".slsettings";
    public const string InputExtension = ".slinput";
    public const string TagsExtension = ".sltags";

    /// <summary>The project's folder of what is no content: beside the C# project, and among the built content.</summary>
    public const string Folder = "Config";

    /// <summary>The project's name; none given takes the file's.</summary>
    public readonly string Name;
    public readonly string Version;

    /// <summary>The scene the game starts in and the editor opens, a content path; none starts in an empty world.</summary>
    public readonly string? StartScene;

    /// <summary>The picture the editor shows while the project builds, relative to the file; none shows a star.</summary>
    public readonly string? Splash;

    private ProjectFile(in FieldReader fields, string path)
    {
        Name = fields.Text("name"u8, Path.GetFileNameWithoutExtension(path));
        Version = fields.Text("version"u8, string.Empty);
        StartScene = fields.Text("startScene"u8);
        Splash = fields.Text("splash"u8);
        fields.TellUnread();
    }

    /// <summary>Reads a project file; a broken one throws a <see cref="ResourceException"/> that names it.</summary>
    public static ProjectFile Read(Stream file, string path)
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        try
        {
            using JsonDocument document = JsonDocument.Parse(file, options);
            List<string> problems = new List<string>();
            FieldReader fields = FieldReader.ForFile(document.RootElement, path, problems);
            if (!fields.IsObject)
            {
                throw new ResourceException(path, path + " is not an object.", null);
            }

            ProjectFile project = new ProjectFile(in fields, path);
            if (problems.Count > 0)
            {
                throw new ResourceException(path, problems[0], null);
            }

            return project;
        }
        catch (JsonException exception)
        {
            throw new ResourceException(path, path + " is not JSON: " + exception.Message, exception);
        }
    }

    /// <summary>The path of the one project file in the built content's <see cref="Folder"/>, or null where there is none.</summary>
    public static string? Find(IFileSource content)
    {
        List<string> found = new List<string>();
        content.List(Folder, "*" + Extension, found);
        if (found.Count == 0)
        {
            return null;
        }

        if (found.Count > 1)
        {
            throw new ResourceException(found[1], "A game has one project file, and this one has " + found[0] + " and " + found[1] + ".", null);
        }

        return found[0];
    }
}
