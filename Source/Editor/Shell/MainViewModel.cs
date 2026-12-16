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
/// the project's content, the gizmo over the chosen entity and the view of the game the viewport draws, which it can play. Opening
/// a project builds its game first, off the window's thread. Scenes opened stay open with their changes until saved.
/// </summary>
public sealed class MainViewModel : Bindable, IDisposable
{
    public const int FirstViewSize = 640;

    public const string NewEntityName = "Entity";

    public readonly OrbitCamera Camera = new OrbitCamera();
    public readonly TransformGizmo Gizmo = new TransformGizmo();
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
    private readonly Dictionary<string, SceneDocument> _open = new Dictionary<string, SceneDocument>(StringComparer.Ordinal);
    private List<ContentNode> _content = new List<ContentNode>();
    private List<ParentChoice> _parents = new List<ParentChoice>();
    private object? _drag;
    private Vector3 _dragScale = Vector3.One;
    private Matrix4x4 _dragParent = Matrix4x4.Identity;

    public MainViewModel(RecentProjects recent)
    {
        Recent = recent;
        SaveCommand = new Command(Save);
        FrameCommand = new Command(FrameSelected);
        UndoCommand = new Command(Undo);
        RedoCommand = new Command(Redo);
        AddCommand = new Command(AddEntity);
        DuplicateCommand = new Command(DuplicateSelected);
        DeleteCommand = new Command(DeleteSelected);
        PlayCommand = new Command(TogglePlay);
        SelectToolCommand = new Command(ChooseSelect);
        MoveToolCommand = new Command(ChooseMove);
        RotateToolCommand = new Command(ChooseRotate);
        ScaleToolCommand = new Command(ChooseScale);
        RefreshContentCommand = new Command(ReadContent);
        Gizmo.Mode = GizmoModeType.Move;
    }

    public Command SaveCommand { get; }

    public Command FrameCommand { get; }

    public Command UndoCommand { get; }

    public Command RedoCommand { get; }

    public Command AddCommand { get; }

    public Command DuplicateCommand { get; }

    public Command DeleteCommand { get; }

    public Command PlayCommand { get; }

    public Command SelectToolCommand { get; }

    public Command MoveToolCommand { get; }

    public Command RotateToolCommand { get; }

    public Command ScaleToolCommand { get; }

    public Command RefreshContentCommand { get; }

    public GizmoModeType GizmoMode
    {
        get { return Gizmo.Mode; }
        set
        {
            if (value == Gizmo.Mode)
            {
                return;
            }

            Gizmo.Mode = value;
            Raise(nameof(GizmoMode));
            Raise(nameof(IsSelectTool));
            Raise(nameof(IsMoveTool));
            Raise(nameof(IsRotateTool));
            Raise(nameof(IsScaleTool));
        }
    }

    public bool IsSelectTool
    {
        get { return Gizmo.Mode == GizmoModeType.Select; }
    }

    public bool IsMoveTool
    {
        get { return Gizmo.Mode == GizmoModeType.Move; }
    }

    public bool IsRotateTool
    {
        get { return Gizmo.Mode == GizmoModeType.Rotate; }
    }

    public bool IsScaleTool
    {
        get { return Gizmo.Mode == GizmoModeType.Scale; }
    }

    public bool IsPlaying
    {
        get { return _view is not null && _view.IsPlaying; }
    }

    public bool IsEditing
    {
        get { return !IsPlaying; }
    }

    public string PlayLabel
    {
        get
        {
            if (IsPlaying)
            {
                return "Stop";
            }

            return "Play";
        }
    }

    /// <summary>The project's content folder as the content browser lists it.</summary>
    public List<ContentNode> Content
    {
        get { return _content; }
    }

    /// <summary>What the chosen entity can hang under: the root, then every entity but itself and those under it.</summary>
    public List<ParentChoice> Parents
    {
        get { return _parents; }
    }

    public ParentChoice? SelectedParent
    {
        get
        {
            if (_selected is null)
            {
                return null;
            }

            string parent = _selected.Entity.ParentId;
            for (int index = 0; index < _parents.Count; index++)
            {
                if (string.Equals(_parents[index].Id, parent, StringComparison.Ordinal))
                {
                    return _parents[index];
                }
            }

            return null;
        }
        set
        {
            if (value is null || _selected is null || _document is null)
            {
                return;
            }

            if (string.Equals(value.Id, _selected.Entity.ParentId, StringComparison.Ordinal))
            {
                return;
            }

            string id = _selected.Entity.Id;
            if (_document.SetParent(_selected.Entity, value.Id))
            {
                Rebuild(id);
            }
        }
    }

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
            ReadParents();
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
        _open.Clear();
        _document = null;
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
        if (!_view.Render(Camera, pixels))
        {
            // The game asked to end, as by its quit key: playing stops.
            Dispatcher.UIThread.Post(StopPlaying);
            return false;
        }

        PlaceGizmo();
        return true;
    }

    /// <summary>Gives the game played in the viewport a mouse or key event.</summary>
    public void Feed(Straylight.Engine.Managers.Input.InputEvent input)
    {
        if (_view is not null)
        {
            _view.Feed(input);
        }
    }

    /// <summary>Starts dragging a handle of the gizmo under the pixel; false when none is there.</summary>
    public bool BeginGizmo(Vector2 pixel)
    {
        if (_selected is null || _document is null || _view is null || IsPlaying)
        {
            return false;
        }

        GizmoAxisType axis = Gizmo.HitTest(pixel);
        if (axis == GizmoAxisType.None)
        {
            return false;
        }

        _drag = new object();
        _dragScale = SceneEntity.ReadScale(_selected.Entity.Entry);
        _dragParent = _view.GetParentWorld(_selected.Entity.Id);
        Gizmo.Begin(axis, pixel);
        return true;
    }

    /// <summary>Moves, turns or scales the chosen entity by the drag so far; Ctrl snaps.</summary>
    public void DragGizmo(Vector2 pixel, bool snap)
    {
        if (_drag is null || _selected is null || _document is null || _view is null)
        {
            return;
        }

        SceneEntity entity = _selected.Entity;
        if (Gizmo.Mode == GizmoModeType.Move)
        {
            Vector3 world = Gizmo.GetMoved(pixel, snap);
            Vector3 local = world;
            Matrix4x4 inverse;
            if (Matrix4x4.Invert(_dragParent, out inverse))
            {
                local = Vector3.Transform(world, inverse);
            }

            _document.SetPosition(entity, local, _drag);
        }
        else if (Gizmo.Mode == GizmoModeType.Rotate)
        {
            Quaternion world = Gizmo.GetTurned(pixel, snap);
            Vector3 parentScale;
            Quaternion parentRotation;
            Vector3 parentPosition;
            if (!Matrix4x4.Decompose(_dragParent, out parentScale, out parentRotation, out parentPosition))
            {
                parentRotation = Quaternion.Identity;
            }

            Quaternion undo = Quaternion.Inverse(parentRotation);
            Quaternion local = Quaternion.Concatenate(world, undo);
            _document.SetRotation(entity, Quaternion.Normalize(local), _drag);
        }
        else if (Gizmo.Mode == GizmoModeType.Scale)
        {
            Vector3 scale = Gizmo.GetScaled(pixel, _dragScale, snap);
            _document.SetScale(entity, scale, _drag);
        }

        _view.ShowLive(_document, entity);
    }

    /// <summary>Ends the drag: the change is one step to undo, and the scene is loaded again with it.</summary>
    public void EndGizmo()
    {
        if (_drag is null)
        {
            return;
        }

        _drag = null;
        Gizmo.End();
        if (_document is not null)
        {
            _document.EndEdit();
            _document.MarkChanged();
        }

        ReadComponents();
        Raise(nameof(Title));
    }

    /// <summary>Opens a scene of the content, keeping the one open with its changes.</summary>
    public void OpenContent(ContentNode node)
    {
        if (node.IsScene && _project is not null && _view is not null && !IsPlaying)
        {
            OpenScene(node.Path);
        }
    }

    private void PlaceGizmo()
    {
        if (_view is null || _selected is null || _view.IsPlaying)
        {
            Gizmo.Hide();
            return;
        }

        Vector3 position;
        Quaternion rotation;
        if (!_view.TryGetWorld(_selected.Entity.Id, out position, out rotation))
        {
            return;
        }

        Gizmo.Place(Camera, _view.Width, _view.Height, position, rotation);
    }

    /// <summary>Chooses what is under a pixel of the viewport's picture, or nothing.</summary>
    public void PickAt(System.Numerics.Vector2 pixel)
    {
        if (_view is null)
        {
            return;
        }

        if (_view.IsPlaying)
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

        if (!StartView(FirstViewSize, FirstViewSize))
        {
            return;
        }

        Raise(nameof(View));
        ReadContent();
        if (project.StartScene.Length > 0)
        {
            OpenScene(project.StartScene);
        }
        else
        {
            SetStatus(project.Name + " has no first scene (\"startScene\").");
        }
    }

    // Makes the game's setup and the view of it; false, told in the status, when the game would not start.
    private bool StartView(int width, int height)
    {
        GameSetup setup;
        try
        {
            setup = GameLoader.CreateSetup(_builtAssembly!);
        }
        catch (InvalidOperationException exception)
        {
            SetStatus(exception.Message);
            return false;
        }

        string content = GameLoader.GetBuiltContent(_builtAssembly!);
        ILogOutput[] log = new ILogOutput[] { new ConsoleLogOutput() };
        try
        {
            _view = new EditorView(setup, content, width, height, log);
        }
        catch (Exception exception)
        {
            // Whatever the game throws as it starts, the editor stays up and tells of it.
            setup.Dispose();
            SetStatus("The game could not start: " + exception.Message);
            return false;
        }

        Raise(nameof(View));
        return true;
    }

    private void OpenScene(string path)
    {
        EditorProject project = _project!;
        SceneDocument? document;
        if (!_open.TryGetValue(path, out document))
        {
            try
            {
                document = SceneDocument.Open(project.ContentFolder, path);
            }
            catch (Exception exception) when (exception is IOException || exception is InvalidDataException)
            {
                SetStatus(exception.Message);
                return;
            }

            _open.Add(path, document);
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

        Vector3 position = SceneEntity.ReadPosition(_selected.Entity.Entry);
        Quaternion rotation;
        if (_view is not null)
        {
            _view.TryGetWorld(_selected.Entity.Id, out position, out rotation);
        }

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

    private void Undo()
    {
        if (_document is null || IsPlaying || !_document.Undo())
        {
            return;
        }

        Rebuild(SelectedId());
    }

    private void Redo()
    {
        if (_document is null || IsPlaying || !_document.Redo())
        {
            return;
        }

        Rebuild(SelectedId());
    }

    private void AddEntity()
    {
        if (_document is null || IsPlaying)
        {
            return;
        }

        string parent = string.Empty;
        if (_selected is not null)
        {
            parent = _selected.Entity.ParentId;
        }

        Vector3 place = Camera.Target;
        Matrix4x4 parentWorld = Matrix4x4.Identity;
        if (_view is not null && parent.Length > 0)
        {
            parentWorld = _view.GetParentWorld(_selected!.Entity.Id);
        }

        Matrix4x4 inverse;
        if (Matrix4x4.Invert(parentWorld, out inverse))
        {
            place = Vector3.Transform(place, inverse);
        }

        SceneEntity added = _document.Add(NewEntityName, parent, place);
        Rebuild(added.Id);
    }

    private void DuplicateSelected()
    {
        if (_document is null || _selected is null || IsPlaying)
        {
            return;
        }

        SceneEntity copy = _document.Duplicate(_selected.Entity);
        Rebuild(copy.Id);
    }

    private void DeleteSelected()
    {
        if (_document is null || _selected is null || IsPlaying)
        {
            return;
        }

        _document.Remove(_selected.Entity);
        Rebuild(string.Empty);
    }

    private string SelectedId()
    {
        if (_selected is null)
        {
            return string.Empty;
        }

        return _selected.Entity.Id;
    }

    // The outline made again after entities were added, taken out, moved under others or brought back by an undo.
    private void Rebuild(string selectId)
    {
        if (_document is null)
        {
            return;
        }

        _outline = OutlineNode.Build(_document, string.Empty);
        Raise(nameof(Outline));
        _selected = null;
        Selected = FindNode(_outline, selectId);
        if (_selected is null)
        {
            ReadComponents();
            ReadParents();
        }

        Raise(nameof(Title));
    }

    private void ReadParents()
    {
        List<ParentChoice> parents = new List<ParentChoice>();
        if (_selected is not null && _document is not null)
        {
            parents.Add(new ParentChoice(string.Empty, "(scene)"));
            IReadOnlyList<SceneEntity> entities = _document.Entities;
            for (int index = 0; index < entities.Count; index++)
            {
                SceneEntity entity = entities[index];
                if (!IsUnder(entity, _selected.Entity.Id))
                {
                    parents.Add(new ParentChoice(entity.Id, entity.Name));
                }
            }
        }

        _parents = parents;
        Raise(nameof(Parents));
        Raise(nameof(SelectedParent));
    }

    // Whether the entity is the one of the id or hangs somewhere under it.
    private bool IsUnder(SceneEntity entity, string id)
    {
        SceneEntity? current = entity;
        int guard = 0;
        while (current is not null && guard < 4096)
        {
            if (string.Equals(current.Id, id, StringComparison.Ordinal))
            {
                return true;
            }

            string parent = current.ParentId;
            if (parent.Length == 0)
            {
                return false;
            }

            current = _document!.Find(parent);
            guard++;
        }

        return false;
    }

    private void ReadContent()
    {
        if (_project is null)
        {
            return;
        }

        _content = ContentNode.Build(_project.ContentFolder);
        Raise(nameof(Content));
    }

    private void TogglePlay()
    {
        if (IsPlaying)
        {
            StopPlaying();
            return;
        }

        if (_view is null || _document is null)
        {
            return;
        }

        EndGizmo();
        _view.Play();
        RaisePlaying();
        SetStatus("Playing " + _document.Path + ". Stop to edit again.");
    }

    // Stopping is making the game anew, so nothing the play changed stays.
    private void StopPlaying()
    {
        if (!IsPlaying || _builtAssembly is null)
        {
            return;
        }

        int width = _view!.Width;
        int height = _view.Height;
        CloseView();
        StartView(width, height);
        RaisePlaying();
        if (_document is not null)
        {
            SetStatus("Stopped. " + _document.Path + " is as it was edited.");
        }
    }

    private void RaisePlaying()
    {
        Raise(nameof(IsPlaying));
        Raise(nameof(IsEditing));
        Raise(nameof(PlayLabel));
    }

    private void ChooseSelect()
    {
        GizmoMode = GizmoModeType.Select;
    }

    private void ChooseMove()
    {
        GizmoMode = GizmoModeType.Move;
    }

    private void ChooseRotate()
    {
        GizmoMode = GizmoModeType.Rotate;
    }

    private void ChooseScale()
    {
        GizmoMode = GizmoModeType.Scale;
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
