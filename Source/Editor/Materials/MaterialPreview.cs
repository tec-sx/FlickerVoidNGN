using System;
using System.Globalization;
using System.Numerics;
using System.Text;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Direction;
using Straylight.Framework.Presentation.Graphics;
using Straylight.Framework.Scenes;

using Straylight.Editor.Assets.Materials;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;

using EditorCamera = Straylight.Editor.Core.Cameras.EditorCamera;

namespace Straylight.Editor.Materials;

/// <summary>
/// Renders materials on a grey sphere, cube or plane in a day, night or indoor mood with the edited game's own renderer: a scene of
/// the editor's own loaded apart on the last layer and drawn by a view of its own, one still frame a render, read back to the CPU. The
/// material shown is laid over the game's content as a file of the editor's, so its textures and parents are the game's.
/// </summary>
public sealed class MaterialPreview : IMaterialPreview, IDisposable
{
    public const string Folder = "Editor/MaterialPreview/";
    public const string MaterialPath = Folder + "Preview.slmat";
    public const string ScenePath = Folder + "Preview.slscene";
    public const int Layer = RenderLayers.Count - 1;

    private const string SpherePath = Folder + "Sphere.slmodel";
    private const string CubePath = Folder + "Cube.slmodel";
    private const string PlanePath = Folder + "Plane.slmodel";
    private const float CameraHeight = 1.2f;
    private const float CameraDistance = 3.2f;
    private const float FieldOfView = 32;

    // The engine's reflections (public domain panoramas from Poly Haven, CC0), one a mood, so metal and gloss show something.
    private const string DayReflection = "Engine/Rendering/Reflections/Quarry.dds";
    private const string NightReflection = "Engine/Rendering/Reflections/Moonless Golf.dds";
    private const string IndoorsReflection = "Engine/Rendering/Reflections/Venice Sunset.dds";

    private static readonly EntityId SphereId = new EntityId(0x5E1EC7ED00000001);
    private static readonly EntityId CubeId = new EntityId(0x5E1EC7ED00000002);
    private static readonly EntityId PlaneId = new EntityId(0x5E1EC7ED00000003);
    private static readonly EntityId NightLampId = new EntityId(0x5E1EC7ED00000004);
    private static readonly EntityId IndoorLampId = new EntityId(0x5E1EC7ED00000005);
    // As bright as the courtyard's day at noon.
    private const float DaySun = 3;
    private static readonly Vector3 DaySunColor = new Vector3(1, 0.96f, 0.9f);
    private static readonly Vector3 NightLampPlace = new Vector3(-1.2f, 0.6f, 1.1f);
    private static readonly Vector3 IndoorLampPlace = new Vector3(0.4f, 1.6f, 0.8f);

    private readonly EditorScene _scene;
    private readonly LightingMood _mood = new LightingMood();
    private EditorView? _shownBy;
    private Scene? _stage;
    private RenderView? _view;
    private GpuBuffer? _readback;
    private int _pitch;
    private int _size;

    public MaterialPreview(EditorScene scene)
    {
        _scene = scene;
    }

    /// <summary>Null while the game is played, or when the game draws nothing.</summary>
    public byte[]? Render(MaterialFile material, PreviewView view, int size)
    {
        EditorView editor = _scene.View;
        if (editor.IsPlaying || editor.Game.Graphics is null)
        {
            return null;
        }

        if (editor != _shownBy)
        {
            Build(editor);
        }

        byte[] file = MaterialFiles.Write(material);
        string text = Encoding.UTF8.GetString(file);
        editor.ShowFile(MaterialPath, text);
        Place(editor, view);
        Light(editor, view.Mood, view.LightYaw);
        RenderView drawn = Resize(editor.Game.Graphics, size);
        drawn.Mood = _mood;
        drawn.Camera = MakeCamera().ToSetup();
        drawn.Cut = true;
        if (!editor.RenderApart(drawn))
        {
            return null;
        }

        return ReadPixels(drawn);
    }

    public void Dispose()
    {
        TakeDown();
    }

    /// <summary>Lays the models and the scene in the game the editor shows now and loads the scene apart, the last game's taken down.</summary>
    private void Build(EditorView editor)
    {
        TakeDown();
        _shownBy = editor;
        byte[] sphere = PreviewMeshes.CreateSphere(0.75f, 32, 48);
        byte[] cube = PreviewMeshes.CreateCube(0.95f);
        byte[] plane = PreviewMeshes.CreatePlane(1.3f);
        editor.AddFile(SpherePath, sphere);
        editor.AddFile(CubePath, cube);
        editor.AddFile(PlanePath, plane);
        editor.ShowFile(MaterialPath, "{ \"parameters\": {} }");
        editor.ShowFile(ScenePath, WriteScene());
        _stage = editor.Game.Scenes.LoadApart(ScenePath);
    }

    /// <summary>Shows the shape picked turned by the view's yaw, and the mood's lamp turned about it by the light's.</summary>
    private void Place(EditorView editor, PreviewView view)
    {
        Scene stage = _stage!;
        Quaternion turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, view.Yaw);
        Show(editor, stage.Find(SphereId), view.Shape == PreviewShape.Sphere, turned);
        Show(editor, stage.Find(CubeId), view.Shape == PreviewShape.Cube, turned);
        Show(editor, stage.Find(PlaneId), view.Shape == PreviewShape.Plane, turned);
    }

    private static void Show(EditorView editor, Entity entity, bool shown, Quaternion rotation)
    {
        if (entity.IsNone)
        {
            return;
        }

        editor.Game.Entities.SetActive(entity, shown);
        Transform local = Transform.Identity;
        local.Rotation = rotation;
        editor.Game.Transforms.SetLocal(entity, in local);
    }

    /// <summary>
    /// Lights the shape in the mood, its sun or lamp turned about the shape by the yaw, with nothing screen-based to darken a lone
    /// shape; out of the day the sun is out and faint ambient light remains, with the mood's lamp beside or above the shape.
    /// </summary>
    private void Light(EditorView editor, PreviewMood mood, float lightYaw)
    {
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, lightYaw);
        Vector3 sun = Vector3.Normalize(new Vector3(0.6f, -0.5f, -0.7f));
        LightingMood lit = _mood;
        lit.SunDirection = Vector3.Transform(sun, turn);
        lit.SunIntensity = DaySun;
        lit.SunColor = DaySunColor;
        lit.MoonIntensity = 0;
        lit.Ambient = 0.35f;
        lit.AmbientOcclusion = 0;
        lit.ContactShadowLength = 0;
        lit.Exposure = 1;
        lit.ReflectionIntensity = 1;
        lit.Tint = Vector3.One;
        string reflection = DayReflection;
        if (mood == PreviewMood.Night)
        {
            reflection = NightReflection;
        }
        else if (mood == PreviewMood.Indoors)
        {
            reflection = IndoorsReflection;
        }

        DirectionManager? direction = editor.Game.Direction;
        if (direction is not null)
        {
            lit.Reflection = direction.Library.FindTexture(reflection);
        }

        if (mood == PreviewMood.Night)
        {
            lit.SunIntensity = 0;
            lit.Ambient = 0.08f;
            lit.ReflectionIntensity = 0.4f;
            lit.Tint = new Vector3(0.6f, 0.75f, 1.2f);
        }
        else if (mood == PreviewMood.Indoors)
        {
            lit.SunIntensity = 0;
            lit.Ambient = 0.12f;
            lit.ReflectionIntensity = 0.5f;
        }

        Scene stage = _stage!;
        PlaceLamp(editor, stage.Find(NightLampId), mood == PreviewMood.Night, NightLampPlace, turn);
        PlaceLamp(editor, stage.Find(IndoorLampId), mood == PreviewMood.Indoors, IndoorLampPlace, turn);
    }

    private static void PlaceLamp(EditorView editor, Entity lamp, bool on, Vector3 place, Quaternion turn)
    {
        if (lamp.IsNone)
        {
            return;
        }

        editor.Game.Entities.SetActive(lamp, on);
        Transform local = Transform.Identity;
        local.Position = Vector3.Transform(place, turn);
        editor.Game.Transforms.SetLocal(lamp, in local);
    }

    /// <summary>Looks down at the shape a little from in front, framing it with a margin.</summary>
    private static EditorCamera MakeCamera()
    {
        EditorCamera camera = new EditorCamera();
        camera.FieldOfView = FieldOfView;
        float pitch = -MathF.Atan2(CameraHeight, CameraDistance);
        float distance = MathF.Sqrt((CameraHeight * CameraHeight) + (CameraDistance * CameraDistance));
        camera.LookAt(Vector3.Zero, 0, pitch, distance);
        return camera;
    }

    /// <summary>The view at the size, made anew with its readback when the size changed.</summary>
    private RenderView Resize(RenderManager graphics, int size)
    {
        if (_view is not null && _size == size)
        {
            return _view;
        }

        DestroyView();
        RenderViewDescription description = new RenderViewDescription(size, size, Layer);
        description.OffScreen = true;
        RenderView view = graphics.CreateView(in description);
        view.Enabled = false;
        Renderer main = graphics.MainView.Renderer;
        view.Renderer.RayTracing = main.RayTracing;
        view.Renderer.LocalLights = true;
        view.Renderer.Probes = false;
        view.Renderer.LiveProbes = false;
        view.Renderer.Sky = false;
        view.Renderer.DepthFades = false;
        GpuTexture target = view.Target!;
        TextureDescription texture = target.Description;
        _pitch = texture.Format.GetCopyRowPitch(texture.Width);
        BufferDescription readback = new BufferDescription((long)_pitch * texture.Height, BufferUsage.CopyDestination, MemoryLocation.Readback);
        _readback = view.Renderer.Device.CreateBuffer(in readback);
        _view = view;
        _size = size;
        return view;
    }

    private byte[] ReadPixels(RenderView view)
    {
        GpuTexture target = view.Target!;
        GraphicsDevice device = view.Renderer.Device;
        GpuBuffer readback = _readback!;
        using (CommandList commands = device.CreateCommandList())
        {
            commands.Begin();
            commands.Barrier(target, ResourceState.CopySource);
            commands.CopyTextureToBuffer(target, readback, 0, 0);
            commands.End();
            device.Submit(commands);
            device.WaitIdle();
        }

        int rowBytes = _size * 4;
        byte[] pixels = new byte[rowBytes * _size];
        for (int y = 0; y < _size; y++)
        {
            Span<byte> row = pixels.AsSpan(y * rowBytes, rowBytes);
            long offset = (long)y * _pitch;
            readback.Read(row, offset);
        }

        return pixels;
    }

    /// <summary>Takes the view and the scene down from the game shown last, unless that game is gone already.</summary>
    private void TakeDown()
    {
        if (_shownBy is null)
        {
            return;
        }

        if (_shownBy == _scene.View)
        {
            DestroyView();
            if (_stage is not null)
            {
                _shownBy.Game.Scenes.Unload(_stage);
            }
        }
        else
        {
            _readback?.Dispose();
        }

        _view = null;
        _readback = null;
        _stage = null;
        _shownBy = null;
        _size = 0;
    }

    private void DestroyView()
    {
        if (_view is null)
        {
            return;
        }

        RenderManager? graphics = _shownBy!.Game.Graphics;
        _view.Renderer.Device.WaitIdle();
        _readback?.Dispose();
        _readback = null;
        if (graphics is not null)
        {
            graphics.DestroyView(_view);
        }

        _view = null;
    }

    private static string WriteScene()
    {
        StringBuilder text = new StringBuilder();
        text.Append("{ \"entities\": [\n");
        AppendShape(text, SphereId, "Sphere", SpherePath);
        text.Append(",\n");
        AppendShape(text, CubeId, "Cube", CubePath);
        text.Append(",\n");
        AppendShape(text, PlaneId, "Plane", PlanePath);
        text.Append(",\n");
        AppendLamp(text, NightLampId, "Night Lamp", "[1, 0.62, 0.3]", 10);
        text.Append(",\n");
        AppendLamp(text, IndoorLampId, "Indoor Lamp", "[1, 0.85, 0.65]", 8);
        text.Append("\n] }\n");
        return text.ToString();
    }

    private static void AppendShape(StringBuilder text, EntityId id, string name, string mesh)
    {
        text.Append("  { \"id\": \"").Append(id.ToString()).Append("\", \"name\": \"").Append(name);
        text.Append("\", \"transform\": { \"position\": [0, 0, 0] }, \"meshLook\": { \"mesh\": \"").Append(mesh);
        text.Append("\", \"materials\": [\"").Append(MaterialPath).Append("\"], \"layer\": ");
        text.Append(Layer.ToString(CultureInfo.InvariantCulture)).Append(" } }");
    }

    private static void AppendLamp(StringBuilder text, EntityId id, string name, string color, float intensity)
    {
        text.Append("  { \"id\": \"").Append(id.ToString()).Append("\", \"name\": \"").Append(name);
        text.Append("\", \"transform\": { \"position\": [0, 1, 0] }, \"pointLight\": { \"color\": ").Append(color);
        text.Append(", \"intensity\": ").Append(intensity.ToString(CultureInfo.InvariantCulture));
        text.Append(", \"range\": 6, \"castsShadows\": false, \"layer\": ").Append(Layer.ToString(CultureInfo.InvariantCulture)).Append(" } }");
    }
}
