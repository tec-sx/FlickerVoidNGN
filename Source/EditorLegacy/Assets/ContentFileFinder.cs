using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Data;

namespace FlickerVoid.EditorLegacy.Assets;

/// <summary>Finds the content files with given extensions, by content path, for fields that name a file.</summary>
public sealed class ContentFileFinder(IContentManager content)
{
    /// <summary>
    /// The visible files ending in one of the extensions, ignoring case, owned ones too, sorted; the folders are read on every call.
    /// With a data type, <c>.fvdata</c> files are listed only when they hold it; with a kind, only files of the asset type of that
    /// name (<c>Music</c> or <c>Ambience</c>).
    /// </summary>
    public IReadOnlyList<string> Find(IReadOnlyList<string> extensions, string? dataType = null, string? kind = null)
    {
        List<string> found = [];
        List<AssetCatalog> catalogs = AssetCatalog.ForContent(content);
        foreach (AssetCatalog catalog in catalogs)
        {
            IReadOnlyList<AssetEntry> groups = catalog.Find(catalog.Prefix, recursive: true, type: null, text: "");
            IEnumerable<AssetEntry> entries = groups.SelectMany(static group => group.Owned.Prepend(group));
            foreach (AssetEntry entry in entries)
            {
                if (!extensions.Any(extension => entry.Path.EndsWith(extension, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                if (dataType is not null && !HoldsType(entry.Path, dataType))
                {
                    continue;
                }

                if (kind is not null && entry.Type.Name != kind)
                {
                    continue;
                }

                found.Add(entry.Path);
            }
        }

        found.Sort(StringComparer.OrdinalIgnoreCase);
        return found;
    }

    private bool HoldsType(string path, string dataType)
    {
        if (!path.EndsWith(".fvdata", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string fullPath = content.GetFullPath(path);
        string? type = DataFileType.Read(fullPath);
        return string.Equals(type, dataType, StringComparison.Ordinal);
    }
}
