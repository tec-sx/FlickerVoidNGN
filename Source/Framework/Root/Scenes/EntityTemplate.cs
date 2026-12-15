using System;
using System.IO;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Scenes;

/// <summary>
/// A small scene with one root, placed as often as wanted (<c>.fventity</c>). Its entries carry local ids: a placed copy's root takes
/// the placement's id, and each other part the placement's id combined with its local one, so a copy's parts keep the same ids on
/// every run. Pattern: Prototype.
/// </summary>
public sealed class EntityTemplate
{
    public readonly SceneFile File;

    /// <summary>The root's local id.</summary>
    public readonly EntityId Root;

    /// <summary>The root's place among the file's entries.</summary>
    public readonly int RootEntry;

    private EntityTemplate(SceneFile file, int rootEntry)
    {
        File = file;
        RootEntry = rootEntry;
        Root = file.Ids[rootEntry];
    }

    public string Path
    {
        get
        {
            return File.Path;
        }
    }

    /// <summary>Reads a template file; one that has no entry, or more than one at the top, throws <see cref="InvalidDataException"/>.</summary>
    public static EntityTemplate Read(ReadOnlyMemory<byte> json, string path)
    {
        SceneFile file = SceneFile.Read(json, path);
        int root = -1;
        ReadOnlySpan<EntityId> parents = file.Parents;
        for (int i = 0; i < parents.Length; i++)
        {
            if (!parents[i].IsNone)
            {
                continue;
            }

            if (root >= 0)
            {
                throw new InvalidDataException("A template has one entity at the top; this one has more.");
            }

            root = i;
        }

        if (root < 0)
        {
            throw new InvalidDataException("A template has one entity at the top; this one has none.");
        }

        return new EntityTemplate(file, root);
    }
}
