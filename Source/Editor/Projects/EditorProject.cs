using System;
using System.IO;
using System.Text.Json;

namespace Straylight.Editor.Projects;

/// <summary>A game as the editor opens it, read from its <c>.slproject</c> file: its name, the game's project, its content folder and its first scene.</summary>
public sealed class EditorProject
{
    public const string Extension = ".slproject";

    public readonly string FilePath;
    public readonly string Name;

    /// <summary>The game's C# project, which the editor builds and loads to make the game it shows.</summary>
    public readonly string GameProject;

    /// <summary>The content folder the editor reads and saves source files in.</summary>
    public readonly string ContentFolder;

    /// <summary>The scene opened first, as a path in the content folder.</summary>
    public readonly string StartScene;

    public EditorProject(string filePath, string name, string gameProject, string contentFolder, string startScene)
    {
        FilePath = filePath;
        Name = name;
        GameProject = gameProject;
        ContentFolder = contentFolder;
        StartScene = startScene;
    }

    /// <summary>The project's folder.</summary>
    public string Folder
    {
        get
        {
            string? folder = Path.GetDirectoryName(FilePath);
            return folder ?? string.Empty;
        }
    }

    /// <summary>Reads a project file; paths in it are relative to its folder. A missing or broken file throws <see cref="InvalidDataException"/>.</summary>
    public static EditorProject Read(string filePath)
    {
        string fullPath = Path.GetFullPath(filePath);
        if (!File.Exists(fullPath))
        {
            throw new InvalidDataException("There is no project file at " + fullPath + ".");
        }

        string folder = Path.GetDirectoryName(fullPath) ?? string.Empty;
        byte[] bytes = File.ReadAllBytes(fullPath);
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.AllowTrailingCommas = true;
        options.CommentHandling = JsonCommentHandling.Skip;
        try
        {
            using JsonDocument document = JsonDocument.Parse(bytes, options);
            JsonElement root = document.RootElement;
            string defaultName = Path.GetFileNameWithoutExtension(fullPath);
            string name = ReadText(root, "name", defaultName);
            string game = ReadText(root, "game", string.Empty);
            string content = ReadText(root, "content", "Content");
            string startScene = ReadText(root, "startScene", string.Empty);
            if (game.Length == 0)
            {
                throw new InvalidDataException(fullPath + " names no game project (\"game\").");
            }

            string gamePath = Path.GetFullPath(Path.Combine(folder, game));
            string contentPath = Path.GetFullPath(Path.Combine(folder, content));
            return new EditorProject(fullPath, name, gamePath, contentPath, startScene);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(fullPath + " is not a project file: " + exception.Message, exception);
        }
    }

    private static string ReadText(JsonElement root, string property, string fallback)
    {
        JsonElement value;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(property, out value) || value.ValueKind != JsonValueKind.String)
        {
            return fallback;
        }

        string? text = value.GetString();
        if (text is null)
        {
            return fallback;
        }

        return text;
    }
}
