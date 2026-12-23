using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Assets;
using Straylight.Editor.Assets.Data;
using Straylight.Editor.Assets.Textures;
using Straylight.Editor.Core.Data;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Documents;
using Straylight.Framework.Rules;

namespace Straylight.Editor;

/// <summary>The Data tab, which edits a definition file, and the texture editor's tab for an image's settings.</summary>
public sealed partial class MainWindowViewModel
{
    /// <summary>The context panel's Data tab, shown while a definition file is open.</summary>
    public const int DataTab = 1;

    private string? _dataPath;

    /// <summary>The preview of the definition opened last, whose stand-in the next one is tried on too.</summary>
    private DefinitionPreviewViewModel? _preview;
    private string _previewKind = "";

    /// <summary>Raised to show an image's settings in a document tab.</summary>
    public event Action<TextureEditorViewModel>? TextureRequested;

    /// <summary>Raised to show the definitions of a kind as a table in a document tab.</summary>
    public event Action<string>? TableRequested;

    public bool ShowsData
    {
        get
        {
            return _contextTabs.Contains(DataTab);
        }
    }

    /// <summary>Whether the keyboard is in the context panel, which makes the top bar's undo and redo work on the Data tab's file.</summary>
    public bool SidePanelFocused
    {
        get { return Focus == EditorFocus.SidePanel; }
        set
        {
            if (value || SidePanelFocused)
            {
                Focus = value ? EditorFocus.SidePanel : EditorFocus.Document;
            }
        }
    }

    /// <summary>What the Data tab edits: the form of the definition last opened in the content browser, until it is closed.</summary>
    [ObservableProperty]
    public partial object? DataContent { get; private set; }

    /// <summary>The open definition's path, marked with an asterisk when it has unsaved edits.</summary>
    public string DataHeading
    {
        get
        {
            if (_dataPath is null)
            {
                return "Open a data asset in the content browser to edit it.";
            }

            if (_content.IsUnsaved(_dataPath))
            {
                return _dataPath + " *";
            }

            return _dataPath;
        }
    }

    /// <summary>The Data tab's name: the open definition's file without its folder and extension, starred while it is unsaved.</summary>
    public string DataTitle
    {
        get
        {
            if (_dataPath is null)
            {
                return "Data";
            }

            string name = Path.GetFileNameWithoutExtension(_dataPath);
            if (_content.IsUnsaved(_dataPath))
            {
                return name + " *";
            }

            return name;
        }
    }

    /// <summary>Closes the definition open in the Data tab; its unsaved edits stay held.</summary>
    [RelayCommand]
    public void CloseData()
    {
        _dataPath = null;
        DataContent = null;
        NotifyData();
        HideContext(DataTab);
        WatchHistory();
    }

    /// <summary>Edits a sound or a mix in the Data tab, as the old editor's data types did, its edits held unsaved like a material's.</summary>
    private void OpenTypedData(string path, bool restoring)
    {
        TypedDocument? document;
        try
        {
            document = TypedDocument.Open(_content, path);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Viewport.Status = "Can't open " + path + ": " + exception.Message;
            return;
        }

        if (document is null)
        {
            return;
        }

        ContentFileFinder files = new ContentFileFinder(_content);
        string title = Path.GetFileNameWithoutExtension(path);
        DataObjectViewModel form = new DataObjectViewModel(title, document.Asset, document.TypeInfo, document.Hold, files.Find);
        ShowData(path, form, restoring);
    }

    /// <summary>Shows the Data tab's file again after an undo or redo changed it.</summary>
    private void ReopenData(string fullPath)
    {
        if (_dataPath is not null && IsPath(_dataPath, fullPath))
        {
            OpenData(_dataPath, true);
        }
    }

    /// <summary>What names a definition in other files is its form's title, not a field to change by a click.</summary>
    private static readonly string[] ShownAsTitle = new string[] { "id" };

    /// <summary>Edits the definition in the Data tab, its edits held unsaved like a material's; a file that can't be read is reported.</summary>
    private void OpenData(string path, bool restoring = false)
    {
        if (TypedDocument.FindType(path) is not null)
        {
            OpenTypedData(path, restoring);
            return;
        }

        EditorScene scene = Viewport.Scene;
        DefinitionLibrary definitions = scene.Game.Definitions;
        if (!restoring)
        {
            WriteSchemas(definitions);
        }
        DataDocument document;
        try
        {
            document = new DataDocument(_content, definitions, path);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Viewport.Status = "Can't open " + path + ": " + exception.Message;
            return;
        }

        JsonTypeInfo typeInfo = document.TypeInfo;
        ContentFileFinder files = new ContentFileFinder(_content);
        Definition definition = (Definition)document.Asset;
        string title = scene.Game.Tags.GetName(definition.Id);
        string standIn = "";
        if (_preview is not null)
        {
            standIn = _preview.StandIn;
        }

        _previewKind = document.Kind;
        _preview = new DefinitionPreviewViewModel(definitions, definition, document.Kind, standIn) { Compare = ShowTable };
        Action edited = document.Hold;
        edited += _preview.Refresh;
        DataObjectViewModel form = new DataObjectViewModel(title, definition, typeInfo, edited, files.Find, ShownAsTitle) { Preview = _preview };
        ShowData(path, form, restoring);
    }

    /// <summary>Asks for the table of every definition of the open one's kind.</summary>
    private void ShowTable()
    {
        TableRequested?.Invoke(_previewKind);
    }

    public DefinitionTableViewModel CreateTable(string kind)
    {
        Straylight.Framework.Game game = Viewport.Scene.Game;
        return new DefinitionTableViewModel(_content, game.Definitions, game.Tags, kind, OpenContentFile);
    }

    private void ShowData(string path, DataObjectViewModel form, bool restoring)
    {
        _dataPath = path;
        DataContent = form;
        NotifyData();
        if (!restoring)
        {
            ShowContext(DataTab);
        }

        WatchHistory();
    }

    /// <summary>Writes the game's definition kinds' schemas as <c>.schemas/&lt;kind&gt;.schema.json</c>, for text editors to check the files.</summary>
    private void WriteSchemas(DefinitionLibrary definitions)
    {
        foreach (string kind in definitions.KindNames)
        {
            string? schema = definitions.GetSchema(kind);
            if (schema is null)
            {
                continue;
            }

            string path = ".schemas/" + kind + ".schema.json";
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(schema);
            string full = Path.Combine(_content.RootDirectory, path);
            if (File.Exists(full) && File.ReadAllBytes(full).AsSpan().SequenceEqual(bytes))
            {
                continue;
            }

            _content.Write(path, bytes);
        }
    }

    /// <summary>Edits an image's settings in a texture editor tab, previewed from the source image.</summary>
    private void OpenTexture(string path)
    {
        if (path.EndsWith(".dds", StringComparison.OrdinalIgnoreCase))
        {
            Viewport.Status = path + " is built; open its source image instead.";
            return;
        }

        ContentFileFinder files = new ContentFileFinder(_content);
        TextureEditorViewModel editor;
        try
        {
            editor = new TextureEditorViewModel(_content, path, Assets.GetSourcePath, files.Find);
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            Viewport.Status = "Can't open " + path + ": " + exception.Message;
            return;
        }

        TextureRequested?.Invoke(editor);
    }

    private void NotifyData()
    {
        OnPropertyChanged(nameof(DataHeading));
        OnPropertyChanged(nameof(DataTitle));
    }
}
