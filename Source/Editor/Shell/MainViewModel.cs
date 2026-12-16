using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using Avalonia.Threading;

using Straylight.Engine.Services.Logging;
using Straylight.Editor.Inspector;
using Straylight.Editor.Projects;
using Straylight.Editor.Scenes;
using Straylight.Editor.Viewports;
using Straylight.Framework;

namespace Straylight.Editor.Shell;

/// <summary>
/// The editor's window: the open project and scene, the outline of its entities, the chosen one's components in the inspector,
/// and the view of the game the viewport draws. Opening a project builds its game first, off the window's thread.
/// </summary>
public sealed class MainViewModel : Bindable, IDisposable
{
    public const int FirstViewSize = 640;

    public readonly OrbitCamera Camera = new OrbitCamera();
    public readonly RecentProjects Recent;

    private EditorProject? _project;
    private SceneDocument? _document;
    private EditorView? _view;
    private List<OutlineNode> _outline = new List<OutlineNode>();
    private OutlineNode? _selected;
    private List<ComponentCard> _components = new List<ComponentCard>();
    private string _status = "Open a project (.slproject).";
    private string? _builtAssembly;
    private string _buildProblem = string.Empty;
    private bool _busy;

    public MainViewModel(RecentProjects recent)
    {
        Recent = recent;
        SaveCommand = new Command(Save);
        FrameCommand = new Command(FrameSelected);
    }

    public Command SaveCommand { get; }

    public Command FrameCommand { get; }

    public string Title
    {
        get
        {
            if (_project is null)
            {
                return "Straylight Editor";
            }

            string scene = string.Empty;
            if (_document is not null)
            {
                scene = " - " + _document.Path;
                if (_document.HasChanges)
                {
                    scene = scene + " *";
                }
            }

            return _project.Name + scene + " - Straylight Editor";
        }
    }

    public string ProjectName
    {
        get
        {
            if (_project is null)
            {
                return "No project";
            }

            return _project.Name;
        }
    }

    public string Status
    {
        get { return _status; }
    }

    /// <summary>The status's first line, for the bar; the whole of it shows as the bar's tooltip.</summary>
    public string StatusLine
    {
        get
        {
            int end = _status.IndexOf('\n', StringComparison.Ordinal);
            if (end < 0)
            {
                return _status;
            }

            return _status.Substring(0, end);
        }
    }

    public bool IsBusy
    {
        get { return _busy; }
    }

    public EditorView? View
    {
        get { return _view; }
    }

    public SceneDocument? Document
    {
        get { return _document; }
    }

    public List<OutlineNode> Outline
    {
        get { return _outline; }
    }

    public List<ComponentCard> Components
    {
        get { return _components; }
    }

    public bool HasSelection
    {
        get { return _selected is not null; }
    }

    public OutlineNode? Selected
    {
        get { return _selected; }
        set
        {
            if (ReferenceEquals(value, _selected))
            {
                return;
            }

            _selected = value;
            ReadComponents();
            Raise(nameof(Selected));
            Raise(nameof(SelectedName));
            Raise(nameof(HasSelection));
        }
    }

    public string SelectedName
    {
        get
        {
            if (_selected is null)
            {
                return string.Empty;
            }

            return _selected.Entity.Name;
        }
        set
        {
            if (_selected is null || _document is null || string.Equals(value, _selected.Entity.Name, StringComparison.Ordinal))
            {
                return;
            }

            _document.Rename(_selected.Entity, value);
            _selected.Refresh();
            Raise(nameof(SelectedName));
            Raise(nameof(Title));
        }
    }

    /// <summary>Opens the project: builds its game, makes the view of it and opens its first scene.</summary>
    public void Open(string projectFile)
    {
        if (_busy)
        {
            return;
        }

        EditorProject project;
        try
        {
            project = EditorProject.Read(projectFile);
        }
        catch (InvalidDataException exception)
        {
            SetStatus(exception.Message);
            return;
        }

        CloseView();
        _project = project;
        Recent.Add(project.FilePath);
        _busy = true;
        Raise(nameof(IsBusy));
        Raise(nameof(ProjectName));
        Raise(nameof(Title));
        SetStatus("Building " + project.Name + "...");
        Task.Run(BuildGame);
    }

    /// <summary>Runs a frame of the view and copies its picture into the pixels, once the scene shown is the one open.</summary>
    public bool Render(int width, int height, Span<byte> pixels)
    {
        if (_view is null || _document is null)
        {
            return false;
        }

        _view.Resize(width, height);
        _view.Show(_document);
        _view.Render(Camera, pixels);
        return true;
    }

    /// <summary>Chooses what is under a pixel of the viewport's picture, or nothing.</summary>
    public void PickAt(System.Numerics.Vector2 pixel)
    {
        if (_view is null)
        {
            return;
        }

        string id = _view.Pick(Camera, pixel);
        Selected = FindNode(_outline, id);
    }

    private static OutlineNode? FindNode(List<OutlineNode> nodes, string id)
    {
        if (id.Length == 0)
        {
            return null;
        }

        for (int index = 0; index < nodes.Count; index++)
        {
            OutlineNode node = nodes[index];
            if (string.Equals(node.Entity.Id, id, StringComparison.Ordinal))
            {
                return node;
            }

            OutlineNode? under = FindNode(node.Children, id);
            if (under is not null)
            {
                return under;
            }
        }

        return null;
    }

    /// <summary>Tells the window an edit was made through a field.</summary>
    public void NoteEdit()
    {
        Raise(nameof(Title));
    }

    public void Dispose()
    {
        CloseView();
    }

    private void BuildGame()
    {
        try
        {
            _builtAssembly = GameLoader.Build(_project!.GameProject);
            _buildProblem = string.Empty;
        }
        catch (InvalidOperationException exception)
        {
            _builtAssembly = null;
            _buildProblem = exception.Message;
        }

        Dispatcher.UIThread.Post(FinishOpening);
    }

    private void FinishOpening()
    {
        _busy = false;
        Raise(nameof(IsBusy));
        EditorProject project = _project!;
        if (_builtAssembly is null)
        {
            SetStatus(_buildProblem);
            return;
        }

        GameSetup setup;
        try
        {
            setup = GameLoader.CreateSetup(_builtAssembly);
        }
        catch (InvalidOperationException exception)
        {
            SetStatus(exception.Message);
            return;
        }

        string content = GameLoader.GetBuiltContent(_builtAssembly);
        ILogOutput[] log = new ILogOutput[] { new ConsoleLogOutput() };
        try
        {
            _view = new EditorView(setup, content, FirstViewSize, FirstViewSize, log);
        }
        catch (Exception exception)
        {
            // Whatever the game throws as it starts, the editor stays up and tells of it.
            setup.Dispose();
            SetStatus("The game could not start: " + exception.Message);
            return;
        }

        Raise(nameof(View));
        if (project.StartScene.Length > 0)
        {
            OpenScene(project.StartScene);
        }
        else
        {
            SetStatus(project.Name + " has no first scene (\"startScene\").");
        }
    }

    private void OpenScene(string path)
    {
        EditorProject project = _project!;
        SceneDocument document;
        try
        {
            document = SceneDocument.Open(project.ContentFolder, path);
        }
        catch (Exception exception) when (exception is IOException || exception is InvalidDataException)
        {
            SetStatus(exception.Message);
            return;
        }

        _document = document;
        _outline = OutlineNode.Build(document, string.Empty);
        Selected = null;
        Raise(nameof(Document));
        Raise(nameof(Outline));
        Raise(nameof(Title));
        SetStatus(path + ": " + document.Entities.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " entities.");
    }

    private void Save()
    {
        if (_document is null || _project is null)
        {
            return;
        }

        try
        {
            _document.Save(_project.ContentFolder);
            SetStatus("Saved " + _document.Path + ".");
        }
        catch (IOException exception)
        {
            SetStatus("Not saved: " + exception.Message);
        }

        Raise(nameof(Title));
    }

    private void FrameSelected()
    {
        if (_selected is null)
        {
            return;
        }

        Vector3 position = ReadPosition(_selected.Entity.Entry);
        Camera.Frame(position, 2);
    }

    private void ReadComponents()
    {
        List<ComponentCard> cards = new List<ComponentCard>();
        if (_selected is not null && _document is not null)
        {
            SceneEntity entity = _selected.Entity;
            List<string> names = entity.GetComponents();
            for (int index = 0; index < names.Count; index++)
            {
                string name = names[index];
                JsonObject? component = entity.Entry[name] as JsonObject;
                List<FieldItem> fields;
                if (component is not null)
                {
                    fields = FieldReader.Read(component, _document);
                }
                else
                {
                    fields = ReadValue(entity.Entry, name);
                }

                cards.Add(new ComponentCard(name, fields));
            }
        }

        _components = cards;
        Raise(nameof(Components));
    }

    // A component that is no object, such as the entity's tags: one field over the entity's own entry.
    private List<FieldItem> ReadValue(JsonObject entry, string name)
    {
        List<FieldItem> all = FieldReader.Read(entry, _document!);
        List<FieldItem> one = new List<FieldItem>();
        for (int index = 0; index < all.Count; index++)
        {
            if (string.Equals(all[index].Label, name, StringComparison.Ordinal))
            {
                one.Add(all[index]);
            }
        }

        return one;
    }

    private static Vector3 ReadPosition(JsonObject entry)
    {
        JsonObject? transform = entry["transform"] as JsonObject;
        if (transform is null)
        {
            return Vector3.Zero;
        }

        JsonArray? position = transform["position"] as JsonArray;
        if (position is null || position.Count < 3)
        {
            return Vector3.Zero;
        }

        float x = ReadNumber(position[0]);
        float y = ReadNumber(position[1]);
        float z = ReadNumber(position[2]);
        return new Vector3(x, y, z);
    }

    private static float ReadNumber(JsonNode? node)
    {
        JsonValue? value = node as JsonValue;
        double number;
        if (value is null || !value.TryGetValue(out number))
        {
            return 0;
        }

        return (float)number;
    }

    private void SetStatus(string text)
    {
        _status = text;
        Raise(nameof(Status));
        Raise(nameof(StatusLine));
    }

    private void CloseView()
    {
        if (_view is not null)
        {
            _view.Dispose();
            _view = null;
            Raise(nameof(View));
        }
    }
}
