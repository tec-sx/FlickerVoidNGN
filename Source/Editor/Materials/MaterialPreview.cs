using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Framework.Presentation.Graphics.Views;

using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Direction;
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

    private readonly PreviewStage _stage;
    private readonly LightingMood _mood = new LightingMood();

    public MaterialPreview(EditorScene scene)
    {
        _stage = new PreviewStage(scene, Layer);
    }

    /// <summary>Null while the game is played, or when the game draws nothing.</summary>
    public byte[]? Render(MaterialFile material, PreviewView view, int size)
    {
        bool isNew;
        EditorView? editor = _stage.Begin(out isNew);
        if (editor is null)
        {
            return null;
        }

        if (isNew)
        {
            Build(editor);
        }

        byte[] file = MaterialFiles.Write(material);
        string text = Encoding.UTF8.GetString(file);
        editor.ShowFile(MaterialPath, text);
        Place(editor, view);
        Light(editor, view.Mood, view.LightYaw);
        CameraSetup camera = MakeCamera().ToSetup();
        TimeSpan still = TimeSpan.FromSeconds(1.0 / 60);
        return _stage.Render(_mood, camera, size, size, still);
    }

    public void Dispose()
    {
        _stage.Dispose();
    }

    /// <summary>Lays the models and the scene in the game the editor shows now and loads the scene apart.</summary>
    private void Build(EditorView editor)
    {
        byte[] sphere = PreviewMeshes.CreateSphere(0.75f, 32, 48);
        byte[] cube = PreviewMeshes.CreateCube(0.95f);
        byte[] plane = PreviewMeshes.CreatePlane(1.3f);
        editor.AddFile(SpherePath, sphere);
        editor.AddFile(CubePath, cube);
        editor.AddFile(PlanePath, plane);
        editor.ShowFile(MaterialPath, "{ \"parameters\": {} }");
        editor.ShowFile(ScenePath, WriteScene());
        _stage.Load(ScenePath);
    }

    /// <summary>Shows the shape picked turned by the view's yaw, and the mood's lamp turned about it by the light's.</summary>
    private void Place(EditorView editor, PreviewView view)
    {
        Scene stage = _stage.Stage!;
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

        Scene stage = _stage.Stage!;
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
