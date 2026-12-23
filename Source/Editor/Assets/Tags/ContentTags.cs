using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Straylight.Editor.Assets.Tags;

/// <summary>
/// The tags a content file holds: the text values under a key that names tags (tags, tag, requiredTags...), alone or in a list, and
/// anywhere else those that are one of the known tags and have a dot, such as a definition's id and what names it.
/// Renames and removals give the file's new contents, or null when the file holds none of the tags.
/// </summary>
public sealed class ContentTags
{
    private static readonly JsonDocumentOptions ParseOptions = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private static readonly JsonSerializerOptions WriteOptions = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly IReadOnlySet<string> _known;
    private readonly List<string> _found = new List<string>();
    private string _from = "";
    private string? _to;

    public ContentTags(IReadOnlySet<string> known)
    {
        _known = known;
    }

    /// <summary>Whether the property holds tags by its name: <c>tag</c>, <c>requiredTags</c>, and not <c>stage</c>.</summary>
    public static bool IsTagKey(string key)
    {
        return key.StartsWith("tag", StringComparison.OrdinalIgnoreCase) || key.Contains("Tag", StringComparison.Ordinal);
    }

    /// <summary>Every tag the file holds, in the order they appear, as often as they appear.</summary>
    public IReadOnlyList<string> Find(byte[] json)
    {
        List<string> found = new List<string>();
        JsonNode? root = Parse(json);
        if (root is null)
        {
            return found;
        }

        _found.Clear();
        _from = "";
        _to = "";
        Walk(root, false);
        found.AddRange(_found);
        return found;
    }

    /// <summary>The file with <paramref name="from"/> and every tag below it renamed to start with <paramref name="to"/>.</summary>
    public byte[]? Rename(byte[] json, string from, string to)
    {
        return Change(json, from, to);
    }

    /// <summary>The file with <paramref name="name"/> and every tag below it taken out of lists, and emptied where a value holds one tag.</summary>
    public byte[]? Remove(byte[] json, string name)
    {
        return Change(json, name, null);
    }

    private byte[]? Change(byte[] json, string from, string? to)
    {
        JsonNode? root = Parse(json);
        if (root is null)
        {
            return null;
        }

        _found.Clear();
        _from = from;
        _to = to;
        bool changed = Walk(root, false);
        if (!changed)
        {
            return null;
        }

        string text = root.ToJsonString(WriteOptions) + Environment.NewLine;
        return Encoding.UTF8.GetBytes(text);
    }

    /// <summary>Visits the node's values; inside a tag key every text is a tag. Returns whether anything changed.</summary>
    private bool Walk(JsonNode node, bool holdsTags)
    {
        bool changed = false;
        JsonObject? container = node as JsonObject;
        if (container is not null)
        {
            List<string> keys = new List<string>();
            foreach (KeyValuePair<string, JsonNode?> property in container)
            {
                keys.Add(property.Key);
            }

            foreach (string key in keys)
            {
                bool tagKey = IsTagKey(key);
                JsonNode? child = container[key];
                if (child is null)
                {
                    continue;
                }

                if (child.GetValueKind() == JsonValueKind.String)
                {
                    string tag = child.GetValue<string>();
                    if (!tagKey && !IsKnown(tag))
                    {
                        continue;
                    }

                    string? kept = Visit(tag);
                    if (kept != tag)
                    {
                        container[key] = kept ?? "";
                        changed = true;
                    }

                    continue;
                }

                if (Walk(child, tagKey))
                {
                    changed = true;
                }
            }

            return changed;
        }

        JsonArray? list = node as JsonArray;
        if (list is null)
        {
            return false;
        }

        bool finding = _from.Length == 0;
        int total = list.Count;
        for (int step = 0; step < total; step++)
        {
            int index = total - 1 - step;
            if (finding)
            {
                index = step;
            }

            JsonNode? item = list[index];
            if (item is null)
            {
                continue;
            }

            if (item.GetValueKind() == JsonValueKind.String)
            {
                string tag = item.GetValue<string>();
                if (!holdsTags && !IsKnown(tag))
                {
                    continue;
                }

                string? kept = Visit(tag);
                if (kept is null)
                {
                    list.RemoveAt(index);
                    changed = true;
                }
                else if (kept != tag)
                {
                    list[index] = kept;
                    changed = true;
                }

                continue;
            }

            if (Walk(item, holdsTags))
            {
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>Whether a text outside a tag key is a tag: one word alone may be anything, such as a kind.</summary>
    public bool IsKnown(string text)
    {
        return text.Contains('.') && _known.Contains(text);
    }

    /// <summary>The tag's new name: the same to keep it, null to remove it; while finding, it is only counted.</summary>
    private string? Visit(string tag)
    {
        if (_from.Length == 0)
        {
            _found.Add(tag);
            return tag;
        }

        bool below = tag.Length > _from.Length && tag.StartsWith(_from, StringComparison.Ordinal) && tag[_from.Length] == '.';
        if (tag != _from && !below)
        {
            return tag;
        }

        if (_to is null)
        {
            return null;
        }

        return _to + tag.Substring(_from.Length);
    }

    private static JsonNode? Parse(byte[] json)
    {
        try
        {
            return JsonNode.Parse(json, null, ParseOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
