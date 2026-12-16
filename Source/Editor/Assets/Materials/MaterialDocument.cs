using System.Text.Json;

using Straylight.Engine.Managers.Graphics.Materials;

namespace Straylight.Editor.Assets.Materials;

/// <summary>
/// A material file being edited: each change is held unsaved in the content, so everything that draws the material
/// picks it up, until it is saved or discarded.
/// </summary>
public sealed class MaterialDocument
{
    private readonly UnsavedContent _content;

    /// <summary>Reads the file as it stands, unsaved edits included; throws <see cref="InvalidDataException"/> when it can't be read.</summary>
    public MaterialDocument(UnsavedContent content, string path)
    {
        _content = content;
        Path = path;
        byte[] contents = content.Read(path);
        Material = MaterialFiles.ReadMaterial(contents, path);
    }

    public string Path { get; }

    /// <summary>The values as edited; a parameter it leaves out keeps its parent's value, or the default without one.</summary>
    public MaterialFile Material { get; }

    /// <summary>Keeps the material as the file's unsaved contents, one undo step in its history.</summary>
    public void Hold()
    {
        byte[] contents = MaterialFiles.Write(Material);
        _content.Edit(Path, contents);
    }

    public event Action? Changed;

    public void Set(string parameter, JsonElement value)
    {
        Material.Parameters[parameter] = value;
        Hold();
        Changed?.Invoke();
    }

    /// <summary>Takes the parameter's value out, so the material keeps its parent's or the default again.</summary>
    public void Remove(string parameter)
    {
        if (!Material.Parameters.Remove(parameter))
        {
            return;
        }

        Hold();
        Changed?.Invoke();
    }

    /// <summary>Makes the material an instance of another material or a master, or of none.</summary>
    public void SetParent(string? parent)
    {
        if (string.IsNullOrEmpty(parent))
        {
            parent = null;
        }

        if (Material.Parent == parent)
        {
            return;
        }

        Material.Parent = parent;
        Hold();
        Changed?.Invoke();
    }
}
