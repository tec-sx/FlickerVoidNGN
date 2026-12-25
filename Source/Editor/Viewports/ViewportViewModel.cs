using System.Diagnostics;
using System.Globalization;
using System.Numerics;

using Entity = Straylight.Editor.Game.SceneEntity;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Gizmos;
using Straylight.Editor.Core.Toasts;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Paint;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Selection;
using Straylight.Editor.Core.Senses;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Game;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;

using InputEvent = Straylight.Engine.Input.InputEvent;

namespace Straylight.Editor.Viewports;

/// <summary>
/// The scene view: the world it shows, the editor camera looking at it, the icons of lights, cameras and volumes, the selection and
/// its gizmo. Clicking selects what is under the mouse, icons first, dragging a gizmo handle changes the selection's transform, and
/// Q, W, E and R switch the gizmo as in Unreal.
/// </summary>
public sealed partial class ViewportViewModel : ObservableObject
{
    private const double GridStep = 10;
    private const double MostGridCentimetres = 500;
    private const float SelectionLineWidth = OverlayLines.Thin;

    private const float ReachLineWidth = OverlayLines.Thin;

    private const int ConeEdges = 4;

    private const float FrustumAspect = 16f / 9f;

    /// <summary>The radius framed round an entity without a mesh, such as a light.</summary>
    private const float FramedPointRadius = 1;

    private static readonly Vector4 SelectionColor = EditorIcons.SelectedColor;

    private readonly EditorCameraController _controller;

    public ViewportViewModel(EditorScene scene, bool validation)
    {
        Scene = scene;
        Validation = validation;
        Camera.LookAt(Vector3.Zero, MathF.PI / 4, -0.5f, 12);
        _controller = new EditorCameraController(Camera);
        SurfacePicker surfaces = new SurfacePicker(scene);
        SceneMode = new SceneMode(scene, Camera, Gizmo, CameraGizmo, ArmHandle, Icons, surfaces);
        Mode = SceneMode;
        Notice = new NoticePreview(scene);
        CreateMeshTools();
        CreateArchitectTools();
        ToolRail = new ToolRailViewModel(this);
        Tools.Bindings.Changed += NotifyLeaveGesture;
        Selection.Changed += HandleSelectionChanged;
        scene.Opened += HandleSceneOpened;
        Status = "Vulkan on " + scene.View.AdapterName + ".";
    }

    public EditorScene Scene { get; }

    public EditorCamera Camera { get; } = new();

    /// <summary>Whether the game plays in the viewport, from the scene as edited; it shows the game's own cameras and takes the mouse and keys.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGridVisible))]
    public partial bool IsPlaying { get; set; }

    /// <summary>Whether the game played in the viewport holds the mouse and keys; Shift+F1 frees them, a click in the viewport takes them again.</summary>
    [ObservableProperty]
    public partial bool IsCaptured { get; set; }


    public EditorSelection Selection => Scene.Selection;

    public TransformGizmo Gizmo { get; } = new();

    /// <summary>The second gizmo on a boomed camera: it turns the camera on its own at the arm's end.</summary>
    public TransformGizmo CameraGizmo { get; } = MakeCameraGizmo();

    /// <summary>The arrow on a boomed camera that drags its arm's length.</summary>
    public ArmLengthHandle ArmHandle { get; } = new ArmLengthHandle();

    private static TransformGizmo MakeCameraGizmo()
    {
        TransformGizmo gizmo = new TransformGizmo();
        gizmo.Mode = GizmoMode.Rotate;
        gizmo.Space = GizmoSpace.Local;
        return gizmo;
    }

    public EditorIcons Icons { get; } = new();

    /// <summary>Clicks and drags on the scene: its selection, gizmo and shot keys.</summary>
    public SceneMode SceneMode { get; }

    /// <summary>What clicks and drags work on now: the scene's mode unless another is open.</summary>
    public IViewportMode Mode { get; private set; }

    /// <summary>The tool rail on the viewport's left edge.</summary>
    public ToolRailViewModel ToolRail { get; private set; }

    /// <summary>Whether the viewport's renderer turns on the Vulkan validation layer.</summary>
    public bool Validation { get; }

    /// <summary>What the viewport shows on, or why it can't.</summary>
    [ObservableProperty]
    public partial string Status { get; set; } = "Starting the viewport.";

    /// <summary>The warnings shown over the viewport when something asked for can't be done.</summary>
    public ToastsViewModel Toasts { get; } = new();

    /// <summary>Tells the user why something asked for wasn't done: a toast over the viewport, and the status line.</summary>
    public void Warn(string message)
    {
        Status = message;
        Toasts.Warn(message);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGridVisible))]
    public partial bool ShowGrid { get; set; } = true;

    /// <summary>Shows the world as the game will, without the grid, icons, selection and gizmo.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGridVisible), nameof(ShowsMusicTools))]
    public partial bool IsGameView { get; set; }

    public bool IsGridVisible => ShowGrid && !IsGameView && !IsPlaying;

    /// <summary>The grid's cell in centimetres, in steps of ten; every tenth line is drawn stronger.</summary>
    public double GridCentimetres
    {
        get;
        set
        {
            double tens = Math.Round(value / GridStep);
            double snapped = Math.Clamp(tens * GridStep, GridStep, MostGridCentimetres);
            // Told even when the snap leaves it as it was, so the field shows the snapped size and not what was dragged.
            field = snapped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(GridSize));
        }
    } = 100;

    /// <summary>The grid's cell in metres.</summary>
    public float GridSize => (float)(GridCentimetres / 100);

    partial void OnIsGameViewChanged(bool value) => SceneMode.IsGameView = value;

    /// <summary>Draws the depth fades of the cameras' targets in the viewport, as the game's view does.</summary>
    public bool ShowDepthFade
    {
        get { return Scene.View.GetSwitch(ViewSwitchType.DepthFades); }
        set
        {
            Scene.View.SetSwitch(ViewSwitchType.DepthFades, value);
            OnPropertyChanged(nameof(ShowDepthFade));
        }
    }

    /// <summary>Draws the canvas the scene is painted on; off shows the scene without it, in the viewport only.</summary>
    public bool ShowCanvas
    {
        get { return Scene.View.GetSwitch(ViewSwitchType.Canvas); }
        set
        {
            Scene.View.SetSwitch(ViewSwitchType.Canvas, value);
            OnPropertyChanged(nameof(ShowCanvas));
        }
    }

    private const int MinutesInHour = 60;
    private const int MinutesInDay = 24 * MinutesInHour;

    /// <summary>The game's hour as a clock says it (18:30), for the viewport's time button.</summary>
    public string HourText
    {
        get
        {
            float hour = Scene.Game.Clock.Hour;
            int minutes = (int)MathF.Round(hour * MinutesInHour) % MinutesInDay;
            if (minutes < 0)
            {
                minutes += MinutesInDay;
            }

            int hours = minutes / MinutesInHour;
            int left = minutes % MinutesInHour;
            return hours.ToString("00", CultureInfo.InvariantCulture) + ":" + left.ToString("00", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>The selected entity's name, or what to do to select one.</summary>
    public string SelectionText
    {
        get
        {
            if (Selection.Selected is not { } entity)
            {
                return "Nothing selected";
            }

            return entity.Name;
        }
    }

    public bool IsPerspective
    {
        get => Camera.Projection == CameraProjection.Perspective;
        set
        {
            CameraProjection projection = CameraProjection.Orthographic;
            if (value)
            {
                projection = CameraProjection.Perspective;
            }

            if (projection == Camera.Projection)
            {
                return;
            }

            Camera.Projection = projection;
            OnPropertyChanged();
        }
    }

    public GizmoMode GizmoMode
    {
        get => Gizmo.Mode;
        set
        {
            if (value == Gizmo.Mode)
            {
                return;
            }

            Gizmo.Mode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsSelectMode));
            OnPropertyChanged(nameof(IsMoveMode));
            OnPropertyChanged(nameof(IsRotateMode));
            OnPropertyChanged(nameof(IsScaleMode));
            OnPropertyChanged(nameof(ShowsMoveSnap));
        }
    }

    /// <summary>Whether the toolbar shows the grid snap: always, but while turning or scaling, which show their own steps.</summary>
    public bool ShowsMoveSnap => !IsRotateMode && !IsScaleMode;

    public bool IsSelectMode
    {
        get => GizmoMode == GizmoMode.Select;
        set => SetModeIf(value, GizmoMode.Select);
    }

    public bool IsMoveMode
    {
        get => GizmoMode == GizmoMode.Move;
        set => SetModeIf(value, GizmoMode.Move);
    }

    public bool IsRotateMode
    {
        get => GizmoMode == GizmoMode.Rotate;
        set => SetModeIf(value, GizmoMode.Rotate);
    }

    public bool IsScaleMode
    {
        get => GizmoMode == GizmoMode.Scale;
        set => SetModeIf(value, GizmoMode.Scale);
    }

    /// <summary>Whether the handles follow the selected entity's own axes rather than the world's.</summary>
    public bool IsLocalSpace
    {
        get => Gizmo.Space == GizmoSpace.Local;
        set
        {
            GizmoSpace space = value ? GizmoSpace.Local : GizmoSpace.World;
            if (space == Gizmo.Space)
            {
                return;
            }

            Gizmo.Space = space;
            OnPropertyChanged();
        }
    }

    /// <summary>Moves the camera by one frame of input over a viewport the given number of pixels high.</summary>
    public void Update(in ViewportInput input, float seconds, int viewportHeight)
    {
        _controller.Apply(input, seconds, viewportHeight);
        ToolMode? tools = Mode as ToolMode;
        if (tools is not null)
        {
            tools.Advance(seconds);
        }

        Creation?.Advance(in input, seconds);
        Mode.Update();
        if (IsPaint)
        {
            PaintTools.Follow();
        }

        Notice.Advance();
    }

    /// <summary>
    /// Plays the game in the viewport from the scene as edited, unsaved edits too: the world runs by the real clock through the game's
    /// own cameras, with its interface over, and the viewport's mouse and keys go to it until Stop.
    /// </summary>
    [RelayCommand]
    public void Play()
    {
        if (IsPlaying || Scene.ScenePath is null)
        {
            if (Scene.ScenePath is null)
            {
                Warn("Open a scene before playing: double-click one in the content browser.");
            }

            return;
        }

        CancelTransform();
        Gizmo.EndDrag();
        CameraGizmo.EndDrag();
        ArmHandle.EndDrag();
        ReleaseSight();
        CoverTools();
        Notice.Stop();
        Scene.ShowChanges();
        Scene.View.Play();
        IsPlaying = true;
        IsCaptured = true;
        Status = "Playing " + Scene.ScenePath + ". Shift+F1 frees the mouse, Shift+Escape or Stop goes back to editing.";
    }

    /// <summary>Gives the mouse and keys to the game played in the viewport, as a click in it does.</summary>
    public void Capture()
    {
        if (!IsPlaying)
        {
            return;
        }

        IsCaptured = true;
        Status = "Playing " + Scene.ScenePath + ". Shift+F1 frees the mouse.";
    }

    /// <summary>Takes the mouse and keys back from the game, which plays on; Shift+F1.</summary>
    public void Release()
    {
        if (!IsCaptured)
        {
            return;
        }

        IsCaptured = false;
        Status = "Mouse and keys freed. Click in the viewport to give them back to the game.";
    }

    /// <summary>Stops the game played in the viewport: the game is made anew and shows the scene as edited.</summary>
    [RelayCommand]
    public void StopPlaying()
    {
        if (!IsPlaying)
        {
            return;
        }

        IsPlaying = false;
        IsCaptured = false;
        Scene.Restart();
        Status = "Stopped playing.";
    }

    /// <summary>Gives the game played in the viewport a mouse or key event.</summary>
    public void Feed(InputEvent input)
    {
        Scene.View.Feed(input);
    }

    /// <summary>Says in the status bar why a frame was not drawn, and in the log, once while the next ones fail alike, where it went wrong.</summary>
    public void TellFailedFrame(Exception exception)
    {
        string text = "The view could not be drawn: " + exception.Message;
        Status = text;
        if (string.Equals(text, _failedFrame, StringComparison.Ordinal))
        {
            return;
        }

        _failedFrame = text;
        LogCategory log = Scene.View.Game.Engine.Log.Category("Editor");
        log.Write(LogLevel.Error, text, exception);
    }

    /// <summary>Called after each frame the viewport drew, so panels that follow the scene, such as the inspector, can refresh.</summary>
    public void FrameDrawn()
    {
        _failedFrame = string.Empty;
        string problem = Scene.View.Problem;
        if (!string.Equals(problem, _shownProblem, StringComparison.Ordinal))
        {
            _shownProblem = problem;
            if (problem.Length > 0)
            {
                Warn(problem);
            }
        }

        int minute = (int)MathF.Round(Scene.Game.Clock.Hour * MinutesInHour);
        if (minute != _shownMinute)
        {
            _shownMinute = minute;
            OnPropertyChanged(nameof(HourText));
        }

        if (IsLandscape)
        {
            LandscapeTools.Follow();
        }

        Drawn?.Invoke();
    }

    private int _shownMinute = -1;

    /// <summary>Why the game could not load the scene shown last, as warned; empty when it loaded.</summary>
    private string _shownProblem = string.Empty;
    private string _failedFrame = string.Empty;

    /// <summary>Raised after each frame the viewport drew.</summary>
    public event Action? Drawn;

    /// <summary>
    /// The keys as bound (<see cref="ViewportBindings"/>, by default Blender's), unless the right button is held, when they fly the
    /// camera: A, Alt+A and Ctrl+I select, H, Shift+H and Alt+H hide and show, X or Delete deletes, Shift+D duplicates, Numpad . and
    /// Home frame, Numpad 0 toggles the game view, Tab steps through Greybox and editing, Ctrl+Tab and Ctrl+Shift+Tab go to the next mode and the one before.
    /// Escape cancels or deselects at the current level, or leaves a creator.
    /// True when the key was used.
    /// </summary>
    public bool KeyPressed(ViewportKey key, ViewportButtons held, ChordModifiers modifiers = ChordModifiers.None)
    {
        if ((held & ViewportButtons.Right) != 0)
        {
            return false;
        }

        ModalTransform? transform = _transform;
        if (transform is not null)
        {
            return PressTransformKey(transform, key, modifiers);
        }

        if (Creation is not null && Creation.KeyPressed(key, modifiers))
        {
            return true;
        }

        if (PressArchitectKey(key, modifiers) || PressMeshKey(key, modifiers) || PressToolKey(key, modifiers))
        {
            return true;
        }

        if (key == ViewportKey.Escape)
        {
            if (IsCreating)
            {
                LeaveCreator();
            }
            else if (!CancelSight() && !SceneMode.CancelDrag())
            {
                Selection.Select(null);
            }

            return true;
        }

        KeyBindings bindings = Tools.Bindings;
        if (bindings.Is(ViewportBindings.SwitchMode, key, modifiers))
        {
            SwitchModeType(false);
            return true;
        }

        if (bindings.Is(ViewportBindings.SwitchModeBack, key, modifiers))
        {
            SwitchModeType(true);
            return true;
        }

        if (GreyboxKeyPressed(key, modifiers))
        {
            return true;
        }

        KeyBinding? binding = bindings.Find(ViewportBindings.Viewport, key, modifiers);
        if (binding is null)
        {
            return false;
        }

        RunViewportAction(binding.Id);
        return true;
    }

    private void RunViewportAction(string id)
    {
        switch (id)
        {
            case ViewportBindings.Grab:
                BeginTransform(GizmoMode.Move);
                break;
            case ViewportBindings.Turn:
                BeginTransform(GizmoMode.Rotate);
                break;
            case ViewportBindings.Resize:
                BeginTransform(GizmoMode.Scale);
                break;
            case ViewportBindings.Select:
                GizmoMode = GizmoMode.Select;
                break;
            case ViewportBindings.Move:
                GizmoMode = GizmoMode.Move;
                break;
            case ViewportBindings.Rotate:
                GizmoMode = GizmoMode.Rotate;
                break;
            case ViewportBindings.Scale:
                GizmoMode = GizmoMode.Scale;
                break;
            case ViewportBindings.Edit:
                if (IsComposition)
                {
                    ChooseGreybox();
                }
                else if (Selection.Selected is null)
                {
                    ChooseComposition();
                }
                else if (!SceneMode.IsDragging)
                {
                    EditSelected();
                }

                break;
            case ViewportBindings.SelectAll:
                SelectAllEntities(false);
                break;
            case ViewportBindings.SelectNone:
                Selection.Select(null);
                break;
            case ViewportBindings.InvertSelection:
                SelectAllEntities(true);
                break;
            case ViewportBindings.Hide:
                HideEntities(false);
                break;
            case ViewportBindings.HideUnselected:
                HideEntities(true);
                break;
            case ViewportBindings.Reveal:
                RevealEntities();
                break;
            case ViewportBindings.Delete:
            case ViewportBindings.DeleteSecond:
                DeleteSelected();
                break;
            case ViewportBindings.Duplicate:
                DuplicateSelected();
                BeginTransform(GizmoMode.Move);
                break;
            case ViewportBindings.Frame:
                FrameSelected();
                break;
            case ViewportBindings.FrameAll:
                FrameAll();
                break;
            case ViewportBindings.GameView:
                IsGameView = !IsGameView;
                break;
            case ViewportBindings.Notice:
                ToggleNotice();
                break;
        }
    }

    /// <summary>
    /// Moves the camera, still looking the same way, so the selection fills the view (Numpad .), or what a graph beside it leaves of
    /// it: meshes by their boxes, anything else as a small sphere round its place. With nothing selected it frames every shown entity of
    /// the scene, and in the creator the creation.
    /// </summary>
    [RelayCommand]
    public void FrameSelected()
    {
        if (IsCreating)
        {
            FrameCreation();
            return;
        }

        if (Selection.Entities.Count == 0)
        {
            FrameAll();
            return;
        }

        FrameEntities(Selection.Entities);
    }

    /// <summary>Frames every shown entity of the scene (Home), or in the creator the creation.</summary>
    public void FrameAll()
    {
        if (IsCreating)
        {
            FrameCreation();
            return;
        }

        List<Entity> shown = new List<Entity>();
        foreach (Entity entity in Scene.Entities)
        {
            if (!Scene.IsHidden(entity))
            {
                shown.Add(entity);
            }
        }

        FrameEntities(shown);
    }

    private void FrameEntities(IEnumerable<Entity> framed)
    {
        EditorScene world = Scene;
        Vector3 min = new Vector3(float.MaxValue);
        Vector3 max = new Vector3(float.MinValue);
        bool any = false;
        foreach (Entity entity in framed)
        {
            if (!world.IsAlive(entity))
            {
                continue;
            }

            any = true;
            Transform transform = world.GetWorldTransform(entity);
            Bounds box;
            if (world.View.TryGetMeshBox(entity.Id, out box))
            {
                Matrix4x4 matrix = ToMatrix(transform);
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 local = GetCorner(box, corner);
                    Vector3 point = Vector3.Transform(local, matrix);
                    min = Vector3.Min(min, point);
                    max = Vector3.Max(max, point);
                }
            }
            else
            {
                Vector3 room = new Vector3(FramedPointRadius);
                min = Vector3.Min(min, transform.Position - room);
                max = Vector3.Max(max, transform.Position + room);
            }
        }

        if (!any)
        {
            return;
        }

        Vector3 center = (min + max) / 2;
        float radius = Vector3.Distance(min, max) / 2;
        float aspect = FrustumAspect;
        if (Scene.View.Height > 0)
        {
            aspect = (float)Scene.View.Width / Scene.View.Height;
        }

        Camera.Frame(center, radius, aspect);
    }

    private static Vector3 GetCorner(Bounds box, int corner)
    {
        float x = box.Max.X;
        if ((corner & 1) == 0)
        {
            x = box.Min.X;
        }

        float y = box.Max.Y;
        if ((corner & 2) == 0)
        {
            y = box.Min.Y;
        }

        float z = box.Max.Z;
        if ((corner & 4) == 0)
        {
            z = box.Min.Z;
        }

        return new Vector3(x, y, z);
    }

    /// <summary>
    /// Adds a copy of each selected entity, with what is nested under it, in the same place and selects the copies, to move them away
    /// with the gizmo; a selected entity nested under another selected one is copied with it, once.
    /// </summary>
    [RelayCommand]
    public void DuplicateSelected()
    {
        EditorScene world = Scene;
        if (Scene.ScenePath is null || IsPlaying)
        {
            return;
        }

        List<Entity> copies = [];
        Entity? primary = null;
        List<Entity> alive = [.. Selection.Entities.Where(world.IsAlive)];
        HashSet<Entity> chosen = [.. alive];
        List<Entity> nested = [.. alive.Where(entity => !IsNestedUnderAny(entity, chosen))];
        List<Entity> selected = KeepMovable(nested);
        if (selected.Count == 0)
        {
            return;
        }

        Scene.History.BeginGroup(DescribeMany("Duplicate", selected));
        foreach (Entity entity in selected)
        {
            if (Scene.DuplicateEntity(entity) is not { } copy)
            {
                continue;
            }

            copies.Add(copy);
            if (entity == Selection.Selected)
            {
                primary = copy;
            }
        }

        Scene.History.EndGroup();
        if (copies.Count > 0)
        {
            Selection.SelectAll(copies, primary);
        }
    }

    // The entities but those the game places, such as a building's doors, which are added and removed where they are placed; a
    // warning names one left out.
    private List<Entity> KeepMovable(IReadOnlyList<Entity> entities)
    {
        List<Entity> kept = new List<Entity>();
        string refused = string.Empty;
        for (int i = 0; i < entities.Count; i++)
        {
            Entity entity = entities[i];
            if (Scene.View.IsPlacedByGame(entity.Id))
            {
                refused = entity.Name;
                continue;
            }

            kept.Add(entity);
        }

        if (refused.Length > 0)
        {
            Warn(refused + " is placed by the game, so it can't be duplicated or deleted here.");
        }

        return kept;
    }

    private bool IsNestedUnderAny(Entity entity, HashSet<Entity> entities)
    {
        Entity? parent = Scene.GetParent(entity);
        while (parent is { } current)
        {
            if (entities.Contains(current))
            {
                return true;
            }

            parent = Scene.GetParent(current);
        }

        return false;
    }

    /// <summary>
    /// Adds an entity for a model file where it is dropped, drawing it: on the mesh under the mouse, else on the ground, else where the
    /// mouse's ray crosses the plane of the camera's pivot; then selects it.
    /// </summary>
    public bool DropAsset(string path, Vector2 pixel, int width, int height)
    {
        if (Scene.ScenePath is null)
        {
            Warn("Open a scene before adding models: double-click one in the content browser.");
            return false;
        }

        Ray ray = Camera.GetRay(pixel, width, height);
        Vector3 position = Camera.Pivot;
        if (Scene.View.Raycast(ray, out float distance))
        {
            position = ray.Origin + (ray.Direction * distance);
        }
        else if (TryCrossPlane(ray, Vector3.Zero, Vector3.UnitY, out Vector3 ground))
        {
            position = ground;
        }
        else if (TryCrossPlane(ray, Camera.Pivot, Camera.Forward, out Vector3 facing))
        {
            position = facing;
        }

        EntityPreset preset = EntityPreset.ForModel(path);
        System.Text.Json.Nodes.JsonObject entry = preset.Create(Scene.Entities, position);
        Entity entity = Scene.AddEntity(entry);
        Selection.Select(entity);
        Status = $"Added {entity.Name}.";
        return true;
    }

    private static bool TryCrossPlane(Ray ray, Vector3 point, Vector3 normal, out Vector3 crossed)
    {
        crossed = Vector3.Zero;
        float facing = Vector3.Dot(ray.Direction, normal);
        if (MathF.Abs(facing) < 1e-6f)
        {
            return false;
        }

        float distance = Vector3.Dot(point - ray.Origin, normal) / facing;
        if (distance < 0)
        {
            return false;
        }

        crossed = ray.Origin + (ray.Direction * distance);
        return true;
    }

    private static Matrix4x4 ToMatrix(in Transform transform)
    {
        Matrix4x4 scale = Matrix4x4.CreateScale(transform.Scale);
        Matrix4x4 rotation = Matrix4x4.CreateFromQuaternion(transform.Rotation);
        Matrix4x4 translation = Matrix4x4.CreateTranslation(transform.Position);
        return scale * rotation * translation;
    }

    /// <summary>Destroys the selected entities, or inside a building its picked part; the next save leaves them out of the scene file. The creator never edits the level.</summary>
    [RelayCommand]
    public void DeleteSelected()
    {
        if (IsPlaying || IsCreating)
        {
            return;
        }

        Core.Architect.ArchitectMode? architect = Architect;
        if (architect is not null)
        {
            architect.DeleteSelected();
            return;
        }

        List<Entity> picked = [.. Selection.Entities];
        List<Entity> selected = KeepMovable(picked);
        if (selected.Count == 0)
        {
            return;
        }

        Scene.History.BeginGroup(DescribeMany("Delete", selected));
        foreach (Entity entity in selected)
        {
            Scene.DestroyEntity(entity);
        }

        Scene.History.EndGroup();
    }

    /// <summary>An undo step's name for entities: "Move Lamp" for one, "Move 3 entities" for more.</summary>
    private string DescribeMany(string verb, IReadOnlyList<Entity> entities)
    {
        return SceneMode.DescribeMany(Scene, verb, entities);
    }

    /// <summary>Saves the world into its scene file (a greybox being shaped is part of it), or in the creator the creation's file.</summary>
    [RelayCommand]
    public void Save()
    {
        string? path = IsCreating ? CreatorFile : Scene.ScenePath;
        SaveMode(Mode, path);
    }

    public bool SaveScene()
    {
        return SaveMode(SceneMode, Scene.ScenePath);
    }

    private bool SaveMode(IViewportMode mode, string? path)
    {
        try
        {
            if (!mode.Save())
            {
                Warn("Nothing to save. Open a file in the content browser.");
                return false;
            }

            if (mode == SceneMode || mode is ToolMode)
            {
                Landscape.Ground.Save();
                Landscape.Plants.Save();
                Paint.Coats.Save();
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Warn("Can't save " + path + ": " + exception.Message);
            return false;
        }

        Status = "Saved " + path + ".";
        return true;
    }

    private void SetModeIf(bool chosen, GizmoMode mode)
    {
        if (chosen)
        {
            GizmoMode = mode;
        }
    }

    private void HandleSelectionChanged()
    {
        OnPropertyChanged(nameof(SelectionText));
        NotifyMusic();
        FollowNotice();
        FollowSelection();
    }

    /// <summary>Frames the scene a newly opened file holds.</summary>
    private void HandleSceneOpened()
    {
        IsPlaying = false;
        IsCaptured = false;
        Notice.Stop();
    }
}
