using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;

using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Undo;

namespace Straylight.Editor.Creations;

/// <summary>
/// The panel of a creation's file, whatever is made: every edit is in the file's unsaved contents at once and one undo step, and what
/// an undo, a discard or another panel puts back is read again. A creator adds its rows, and the parts it lists in the outliner.
/// </summary>
public abstract class CreationViewModel : ObservableObject, IDisposable
{
    private readonly List<string> _files = new List<string>();
    private CreationDocument _document;
    private IReadOnlyList<CreationPart> _parts = Array.Empty<CreationPart>();
    private CreationPart? _part;

    protected CreationViewModel(UnsavedContent content, string path, Geometry icon, string kind)
    {
        Content = content;
        Path = path;
        Icon = icon;
        Kind = kind;
        Name = System.IO.Path.GetFileNameWithoutExtension(path);
        _files.Add(path);
        _document = new CreationDocument(content, path);
        content.Restored += HandleRestored;
    }

    public string Path { get; }

    public string Name { get; }

    public Geometry Icon { get; }

    /// <summary>What it is, such as Plant, beside its name.</summary>
    public string Kind { get; }

    /// <summary>The creation's parts as the outliner lists them.</summary>
    public IReadOnlyList<CreationPart> Parts
    {
        get { return _parts; }
        protected set { SetProperty(ref _parts, value); }
    }

    /// <summary>The part chosen, in the outliner or in the view; null for none.</summary>
    public CreationPart? Part
    {
        get { return _part; }
        set
        {
            if (SetProperty(ref _part, value))
            {
                ShowPart();
            }
        }
    }

    protected UnsavedContent Content { get; }

    /// <summary>The file's fields, changed in place and then kept by <see cref="Hold"/>.</summary>
    protected JsonObject Fields
    {
        get { return _document.Fields; }
    }

    protected UndoHistory History
    {
        get { return Content.GetHistory(Path); }
    }

    /// <summary>Whether the file, or one made beside it, has edits that are not saved.</summary>
    public bool IsUnsaved
    {
        get
        {
            for (int i = 0; i < _files.Count; i++)
            {
                if (Content.IsUnsaved(_files[i]))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Saves the file and those made beside it.</summary>
    public bool Save()
    {
        for (int i = 0; i < _files.Count; i++)
        {
            Content.Save(_files[i]);
        }

        return true;
    }

    /// <summary>Chooses the part of the id; none when it has no such part.</summary>
    public void Choose(string id)
    {
        CreationPart? found = null;
        for (int i = 0; i < Parts.Count; i++)
        {
            if (Parts[i].Id == id)
            {
                found = Parts[i];
            }
        }

        Part = found;
    }

    public virtual void Dispose()
    {
        Content.Restored -= HandleRestored;
    }

    /// <summary>Reads the file's fields into the panel's rows.</summary>
    protected abstract void Read();

    /// <summary>Tells the rows of the part chosen that they show another.</summary>
    protected virtual void ShowPart()
    {
    }

    /// <summary>Keeps the fields as the file's unsaved contents, one undo step, and shows them.</summary>
    protected void Hold()
    {
        _document.Hold();
        Read();
    }

    /// <summary>Puts other fields in the file's place, one undo step, and shows them.</summary>
    protected void Hold(JsonObject fields)
    {
        _document.Replace(fields);
        Hold();
    }

    /// <summary>
    /// Keeps a file made beside the creation's own, such as a material of its colour: saved with it, and a step of its undo.
    /// </summary>
    protected void HoldBeside(string path, JsonObject fields)
    {
        byte[]? before = null;
        if (Content.IsUnsaved(path) || File.Exists(Content.GetFullPath(path)))
        {
            before = Content.Read(path);
        }

        string text = fields.ToJsonString();
        byte[] contents = Encoding.UTF8.GetBytes(text);
        Content.Keep(path, contents);
        byte[] kept = Content.Read(path);
        ContentStep step = new ContentStep(Content, path, before, kept);
        History.Record(step);
        if (!_files.Contains(path))
        {
            _files.Add(path);
        }
    }

    private void HandleRestored(string fullPath)
    {
        bool own = false;
        for (int i = 0; i < _files.Count; i++)
        {
            string file = Content.GetFullPath(_files[i]);
            own |= ContentManager.PathComparer.Equals(file, fullPath);
        }

        // A file taken away is no longer there to be read.
        string first = Content.GetFullPath(Path);
        if (!own || (!File.Exists(first) && !Content.IsUnsaved(Path)))
        {
            return;
        }

        _document = new CreationDocument(Content, Path);
        Read();
    }
}
