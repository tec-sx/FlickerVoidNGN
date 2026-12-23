using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Matter;

/// <summary>
/// The matters by name, read from <c>.slmatter</c> files: <c>{ "matter": [ { "name": "Glass", "density": 2500, "thickness": 0.004,
/// "breakSpeed": 2.5, ... } ] }</c>. A later file's row takes the place of an earlier one's of the same name.
/// </summary>
public sealed class PropMatterTable
{
    public const string Extension = ".slmatter";

    private readonly List<PropMatter> _rows = new List<PropMatter>();
    private readonly TagRegistry _tags;
    private readonly LogCategory _log;

    internal PropMatterTable(TagRegistry tags, LogCategory log)
    {
        _tags = tags;
        _log = log;
        PropMatter plain = new PropMatter();
        plain.Surface = tags.Declare("Surface.Wood");
        _rows.Add(plain);
    }

    public int Count
    {
        get
        {
            return _rows.Count;
        }
    }

    public PropMatter Get(int row)
    {
        return _rows[row];
    }

    /// <summary>The row of the name; -1 for none.</summary>
    public int Find(string name)
    {
        for (int i = 1; i < _rows.Count; i++)
        {
            if (string.Equals(_rows[i].Name, name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Lays a file's rows over those there are; false, and told, when it can't be read.</summary>
    internal bool Read(ResourceManager resources, string path)
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        List<string> problems = new List<string>();
        bool isRead = false;
        try
        {
            using Stream stream = resources.Open(path);
            using JsonDocument document = JsonDocument.Parse(stream, options);
            FieldReader fields = FieldReader.ForFile(document.RootElement, path, problems);
            JsonElement list;
            if (fields.TryGetList("matter"u8, out list))
            {
                foreach (JsonElement data in list.EnumerateArray())
                {
                    FieldReader row = fields.Over(data, path + "'s matter");
                    ReadRow(row);
                }

                fields.TellUnread();

                isRead = true;
            }
        }
        catch (Exception exception) when (exception is JsonException || exception is IOException || exception is ResourceException)
        {
            problems.Add(path + " can't be read: " + exception.Message);
        }

        for (int i = 0; i < problems.Count; i++)
        {
            _log.Write(LogLevel.Warning, problems[i]);
        }

        return isRead;
    }

    private void ReadRow(FieldReader fields)
    {
        PropMatter matter = new PropMatter();
        matter.Name = fields.Text("name"u8, string.Empty);
        if (matter.Name.Length == 0)
        {
            fields.TellWhole("has no name, so it is left out.");
            return;
        }

        matter.Density = fields.Number("density"u8, 600, 10, 20000);
        matter.Thickness = fields.Number("thickness"u8, 0, 0, 0.2f);
        matter.Friction = fields.Number("friction"u8, 0.5f, 0, 2);
        matter.Bounce = fields.Number("bounce"u8, 0.05f, 0, 0.9f);
        matter.BreakSpeed = fields.Number("breakSpeed"u8, 0, 0, 50);
        matter.Soft = fields.Text("soft"u8, string.Empty);
        matter.Hard = fields.Text("hard"u8, matter.Soft);
        matter.HardSpeed = fields.Number("hardSpeed"u8, 3, 0.5f, 20);
        matter.Scrape = fields.Text("scrape"u8, string.Empty);
        matter.Break = fields.Text("break"u8, string.Empty);
        matter.Loudness = fields.Number("loudness"u8, 1, 0, 3);
        matter.BurnSeconds = fields.Number("burnSeconds"u8, 0, 0, 600);
        matter.Mark = fields.Text("mark"u8, string.Empty);
        string surface = fields.Text("surface"u8, "Surface." + matter.Name);
        matter.Surface = _tags.Declare(surface);
        int before = Find(matter.Name);
        if (before >= 0)
        {
            _rows[before] = matter;
        }
        else
        {
            _rows.Add(matter);
        }
    }
}
