using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Reading;

namespace Straylight.Framework.Presentation.Solids;

/// <summary>Reads and writes <c>.slsolid</c> files for the Resource Manager: one object of a solid's points and faces.</summary>
internal sealed class SolidLoader : IResourceLoader<Solid>
{
    public const string Extension = ".slsolid";

    public bool CanSave
    {
        get
        {
            return true;
        }
    }

    public Solid Load(Stream file, string path)
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(file, options);
        }
        catch (JsonException exception)
        {
            throw new ResourceException(path, path + " is not JSON: " + exception.Message, exception);
        }

        using (document)
        {
            Solid? solid;
            string problem;
            if (!SolidJson.TryRead(document.RootElement, out solid, out problem))
            {
                throw new ResourceException(path, path + ": " + problem, null);
            }

            List<string> problems = new List<string>();
            FieldReader fields = FieldReader.ForFile(document.RootElement, path, problems);
            fields.Skip("points"u8);
            fields.Skip("faces"u8);
            fields.TellUnread();
            if (problems.Count > 0)
            {
                throw new ResourceException(path, problems[0], null);
            }

            return solid!;
        }
    }

    public void Save(Solid resource, Stream file)
    {
        JsonWriterOptions options = new JsonWriterOptions();
        options.Indented = true;
        Utf8JsonWriter writer = new Utf8JsonWriter(file, options);
        writer.WriteStartObject();
        SolidJson.Write(writer, resource);
        writer.WriteEndObject();
        writer.Flush();
        writer.Dispose();
    }
}
