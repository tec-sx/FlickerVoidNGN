using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Framework.Presentation.Graphics.Views;

using FlickerVoid.Tools.Builder.Formats;

using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Presentation.Direction;
using Straylight.Framework.Scenes;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;

using EditorCamera = Straylight.Editor.Core.Cameras.EditorCamera;

namespace Straylight.Editor.Assets.Models;

/// <summary>
/// Draws the import popup's preview with the edited game's own renderer: the model as the content build made it, posed by its take,
/// its skeleton's bones drawn over it, framed from the popup's turn and lit from over the viewer's shoulder, on an empty background.
/// The model stands in a scene of the editor's loaded apart on the last layer, made again whenever the build remakes the model.
/// </summary>
public sealed class ModelPreview : IModelPreview, IDisposable
{
    public const string ScenePath = "Editor/ModelPreview/Preview.slscene";
    public const int Layer = RenderLayers.Count - 1;

    private const float FieldOfView = 30;
    private const float BoneWidth = 1.5f;
    private const float JointRadius = 2.5f;

    /// <summary>The share of the preview's height or width the model takes at most, leaving a little room round it.</summary>
    private const float Fill = 0.9f;

    // The engine's day reflection (a public domain panorama from Poly Haven, CC0).
    private const string Reflection = "Engine/Rendering/Reflections/Quarry.dds";

    private static readonly EntityId ModelId = new EntityId(0x5E1EC7ED00000101);
    private static readonly byte[] BoneColor = new byte[] { 230, 217, 191, 217 };
    private static readonly byte[] JointColor = new byte[] { 245, 166, 35, 255 };

    // From over the viewer's left shoulder, turned with the view, so the side the viewer sees stays lit as the model turns.
    private static readonly Vector3 Sun = Vector3.Normalize(new Vector3(0.6f, -0.5f, -0.7f));

    private readonly IContentManager _content;
    private readonly PreviewStage _stage;
    private readonly LightingMood _mood = new LightingMood();
    private readonly EditorCamera _camera = new EditorCamera();
    private string? _shown;
    private string? _take;
    private DateTime _built;
    private Vector3 _centre;
    private float _halfHeight = 1;
    private float _reach = 1;

    public ModelPreview(EditorScene scene, IContentManager content)
    {
        _content = content;
        _stage = new PreviewStage(scene, Layer);
        _camera.FieldOfView = FieldOfView;
    }

    public byte[]? Render(ModelPreviewView view, float seconds, int width, int height)
    {
        bool isNew;
        EditorView? editor = _stage.Begin(out isNew);
        if (editor is null)
        {
            return null;
        }

        Entity model = Show(editor, view.Model, view.Take, isNew);
        bool posed = !model.IsNone;
        if (posed)
        {
            Transform rest = Transform.Identity;
            editor.Game.Transforms.SetLocal(model, in rest);
            editor.Game.Graphics!.Meshes.SetVisible(model, view.ShowsMesh);
        }

        float aspect = (float)width / height;
        Aim(view, aspect);
        Light(editor, view.Yaw);
        CameraSetup camera = _camera.ToSetup();
        TimeSpan step = TimeSpan.FromSeconds(seconds);
        byte[]? pixels = _stage.Render(_mood, camera, width, height, step);
        if (pixels is not null && posed && view.ShowsSkeleton)
        {
            DrawBones(editor.Game.Animation.Animators, model, pixels, width, height);
        }

        return pixels;
    }

    public void Dispose()
    {
        _stage.Dispose();
    }

    /// <summary>
    /// The model's entity, standing in a scene made again from its take's start once it is another model or take, or the build made
    /// the model anew; none until the build has made it.
    /// </summary>
    private Entity Show(EditorView editor, string model, string? take, bool isNew)
    {
        string built = Path.ChangeExtension(model, ".slmodel");
        string builtPath = _content.GetFullPath(built);
        DateTime written = DateTime.MinValue;
        if (File.Exists(builtPath))
        {
            written = File.GetLastWriteTimeUtc(builtPath);
        }

        bool changed = isNew || written != _built || !string.Equals(_shown, model, StringComparison.OrdinalIgnoreCase) || take != _take;
        if (changed)
        {
            _shown = model;
            _take = take;
            _built = written;
            if (written == DateTime.MinValue || !TryReadBounds(builtPath))
            {
                _built = DateTime.MinValue;
                return Entity.None;
            }

            string rig = Path.ChangeExtension(model, ".slrig");
            bool rigged = File.Exists(_content.GetFullPath(rig));
            string scene = WriteScene(model, take, rigged);
            editor.ShowFile(ScenePath, scene);
            Scene loaded = _stage.Load(ScenePath);
            Entity entity = loaded.Find(ModelId);
            if (rigged && !entity.IsNone)
            {
                editor.Game.Animation.Animators.SetRealTime(entity, true);
            }

            return entity;
        }

        Scene? stage = _stage.Stage;
        if (stage is null || _built == DateTime.MinValue)
        {
            return Entity.None;
        }

        return stage.Find(ModelId);
    }

    /// <summary>
    /// The middle of the model's rest as the build made it, its half height and its reach from the upright through its middle,
    /// which it turns about; false when the model can't be read.
    /// </summary>
    private bool TryReadBounds(string builtPath)
    {
        ModelData model;
        try
        {
            using FileStream stream = File.OpenRead(builtPath);
            model = ModelFile.Read(stream);
        }
        catch (Exception exception) when (exception is IOException || exception is InvalidDataException || exception is UnauthorizedAccessException)
        {
            return false;
        }

        Vector3 min = new Vector3(float.MaxValue);
        Vector3 max = new Vector3(float.MinValue);
        foreach (MeshPart part in model.Parts)
        {
            foreach (MeshVertex vertex in part.Vertices)
            {
                min = Vector3.Min(min, vertex.Position);
                max = Vector3.Max(max, vertex.Position);
            }
        }

        if (min.X > max.X)
        {
            _centre = Vector3.Zero;
            _halfHeight = 1;
            _reach = 1;
            return true;
        }

        _centre = (min + max) / 2;
        _halfHeight = Math.Max((max.Y - min.Y) / 2, 1e-4f);
        _reach = 1e-4f;
        foreach (MeshPart part in model.Parts)
        {
            foreach (MeshVertex vertex in part.Vertices)
            {
                Vector2 across = new Vector2(vertex.Position.X - _centre.X, vertex.Position.Z - _centre.Z);
                float length = across.Length();
                _reach = Math.Max(_reach, length);
            }
        }

        return true;
    }

    /// <summary>
    /// Looks at the model's middle from the view's turn, as near as lets it fill the preview's height or width at any turn about
    /// its upright, so it keeps its size as it turns; its near side looks bigger, so the view backs off by half its reach.
    /// </summary>
    private void Aim(ModelPreviewView view, float aspect)
    {
        float sine = MathF.Sin(view.Pitch);
        float tall = (_halfHeight * MathF.Cos(view.Pitch)) + (_reach * MathF.Abs(sine));
        float halfAngle = float.DegreesToRadians(FieldOfView) / 2;
        float slope = MathF.Tan(halfAngle);
        float byHeight = tall / slope;
        float byWidth = _reach / (slope * aspect);
        float distance = (Math.Max(byHeight, byWidth) / Fill) + (_reach / 2);
        _camera.LookAt(_centre, view.Yaw, view.Pitch, distance);
    }

    /// <summary>The day's light from over the viewer's shoulder, turned with the view, with nothing screen-based to darken a lone model.</summary>
    private void Light(EditorView editor, float yaw)
    {
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
        LightingMood lit = _mood;
        lit.SunDirection = Vector3.Transform(Sun, turn);
        lit.SunIntensity = 3;
        lit.SunColor = new Vector3(1, 0.96f, 0.9f);
        lit.MoonIntensity = 0;
        lit.Ambient = 0.35f;
        lit.AmbientOcclusion = 0;
        lit.ContactShadowLength = 0;
        lit.Exposure = 1;
        lit.ReflectionIntensity = 1;
        DirectionManager? direction = editor.Game.Direction;
        if (direction is not null)
        {
            lit.Reflection = direction.Library.FindTexture(Reflection);
        }
    }

    /// <summary>A line from each joint to its parent and a dot at each joint, over the picture, as the take poses them.</summary>
    private void DrawBones(AnimatorTable animators, Entity model, byte[] pixels, int width, int height)
    {
        Skeleton? skeleton = animators.GetSkeleton(model);
        ReadOnlySpan<JointTransform> pose = animators.GetModelPose(model);
        if (skeleton is null || pose.IsEmpty)
        {
            return;
        }

        ReadOnlySpan<int> parents = skeleton.Parents;
        int count = Math.Min(pose.Length, parents.Length);
        for (int joint = 0; joint < count; joint++)
        {
            int parent = parents[joint];
            if (parent < 0)
            {
                continue;
            }

            Vector2 from = _camera.Project(pose[parent].Translation, width, height);
            Vector2 to = _camera.Project(pose[joint].Translation, width, height);
            PreviewPainter.Line(pixels, width, height, from, to, BoneWidth, BoneColor);
        }

        for (int joint = 0; joint < count; joint++)
        {
            Vector2 at = _camera.Project(pose[joint].Translation, width, height);
            PreviewPainter.Dot(pixels, width, height, at, JointRadius, JointColor);
        }
    }

    private static string WriteScene(string model, string? take, bool rigged)
    {
        string layer = Layer.ToString(CultureInfo.InvariantCulture);
        StringBuilder text = new StringBuilder();
        text.Append("{ \"entities\": [\n  { \"id\": \"").Append(ModelId.ToString()).Append("\", \"name\": \"Model\", ");
        text.Append("\"transform\": { \"position\": [0, 0, 0] }, ");
        if (rigged)
        {
            text.Append("\"animator\": { \"model\": \"").Append(model).Append("\", \"measureMotion\": false");
            if (take is not null)
            {
                text.Append(", \"plays\": { \"").Append(AnimatorDescription.FullBody).Append("\": \"").Append(model).Append('#').Append(take).Append("\" }");
            }

            text.Append(" }, \"meshLook\": { \"layer\": ").Append(layer).Append(" } }");
        }
        else
        {
            text.Append("\"meshLook\": { \"mesh\": \"").Append(model).Append("\", \"layer\": ").Append(layer).Append(" } }");
        }

        text.Append("\n] }\n");
        return text.ToString();
    }
}
