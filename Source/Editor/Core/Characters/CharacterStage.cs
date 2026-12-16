using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Core.Viewports;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;

using SceneEntity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Characters;

/// <summary>
/// The character the Character Tool makes, alone in the viewport in place of the level (board 1): a scene of the editor's own
/// holding the character at the origin under the level's day, playing a take, a clip or a blend space through a setup of the full
/// body and its jiggle chains, held at a time or moving on. The level stays open as it was and comes back when the stage closes.
/// </summary>
public sealed class CharacterStage : IViewportMode, IDisposable
{
    /// <summary>The path the stage's scene is shown under; no file has it.</summary>
    public const string ScenePath = "Editor/Character/Stage.slscene";

    /// <summary>The setup the stage plays through: the full body, then the file's jiggle chains.</summary>
    public const string SetupPath = "Editor/Character/Preview.slanim";

    /// <summary>The entity of the level whose day the stage keeps.</summary>
    private const string EnvironmentKind = "sceneEnvironment";

    /// <summary>How far the played time may be from the time asked before it is set to it: a frame and a half at 60 frames a second.</summary>
    private const float SameTime = 1.5f / 60;

    private const string SetupText = "{ \"scopes\": [\"FullBody\"], \"nodes\": [ { \"type\": \"scope\", \"id\": \"body\", \"scope\": \"FullBody\" }, { \"type\": \"jiggle\", \"id\": \"jiggle\" }, { \"type\": \"output\", \"id\": \"output\" } ], \"links\": [ { \"from\": \"body\", \"to\": \"jiggle\", \"input\": \"Pose\" }, { \"from\": \"jiggle\", \"to\": \"output\", \"input\": \"Pose\" } ] }";

    /// <summary>The clips a compare plays on each side, built in the editor; no file has them.</summary>
    public const string LeftClip = "Editor/Character/Left.slclip";

    public const string RightClip = "Editor/Character/Right.slclip";

    /// <summary>How far to the right of the character its twin stands in a compare.</summary>
    public const float TwinGap = 1.2f;

    private const string BuiltSuffix = ".bin";

    private static readonly EntityId RootId = new EntityId(0x5E1EC7ED00000201);

    private static readonly EntityId TwinId = new EntityId(0x5E1EC7ED00000202);

    private static readonly EntityId DayId = new EntityId(0x5E1EC7ED00000203);

    private static readonly EntityId LightId = new EntityId(0x5E1EC7ED00000204);

    /// <summary>How far the work light reaches past the view's pivot.</summary>
    private const float WorkLightReach = 5;

    private readonly EditorScene _scene;
    private readonly EditorCamera _camera;
    private readonly Func<bool> _save;
    private readonly JsonNode? _day;
    private readonly Dictionary<string, float> _parameters = new Dictionary<string, float>(StringComparer.Ordinal);
    private string _plays = "";
    private string _setup = "";
    private float _speed;
    private bool _comparing;
    private bool _leftCompressed;
    private MeshPreview _preview = new MeshPreview(-1, Framework.Gameplay.Animation.Actors.SkinMethodType.DualQuaternion);

    public CharacterStage(EditorScene scene, EditorCamera camera, string path, UndoHistory history, Func<bool> save)
    {
        _scene = scene;
        _camera = camera;
        _save = save;
        Path = path;
        History = history;
        _day = FindDay(scene);
        scene.ShowFile(SetupPath, SetupText);
        Show();
    }

    /// <summary>The character file made.</summary>
    public string Path { get; }

    public UndoHistory History { get; }

    /// <summary>Where the character stands: at the origin, unturned.</summary>
    public Transform Place
    {
        get { return Transform.Identity; }
    }

    /// <summary>What plays: a model's take (<c>Fox.glb#Walk</c>), a clip or a blend space; empty for the rest pose.</summary>
    public string Plays
    {
        get { return _plays; }
    }

    public bool Save()
    {
        return _save();
    }

    public void PointerPressed(Vector2 pixel, int width, int height)
    {
    }

    public void PointerMoved(Vector2 pixel, int width, int height)
    {
    }

    public void PointerLeft()
    {
    }

    public void PointerReleased()
    {
    }

    /// <summary>
    /// Plays the character by real seconds, as the level is held while editing, at the level of detail the character bar chose, and
    /// keeps the work light at the view, so the character shows however the level's day lights it.
    /// </summary>
    public void Update()
    {
        Entity light = _scene.Game.Names.Find(LightId);
        if (!light.IsNone)
        {
            Transform place = Transform.Identity;
            place.Position = _camera.Position;
            _scene.Game.Transforms.SetLocal(light, in place);
        }

        Entity root;
        if (!TryGetRoot(out root))
        {
            return;
        }

        AnimatorTable animators = _scene.Game.Animation.Animators;
        animators.SetRealTime(root, true);
        if (_preview.Level >= 0)
        {
            animators.SetLod(root, _preview.Level);
        }

        Entity twin;
        if (TryGetTwin(out twin))
        {
            animators.SetRealTime(twin, true);
        }
    }

    /// <summary>Plays what is named on the character, moving on at the speed, 0 to hold it where <see cref="Hold"/> puts it.</summary>
    public void Play(string plays, float speed)
    {
        if (string.Equals(plays, _plays, StringComparison.Ordinal) && speed == _speed)
        {
            return;
        }

        _plays = plays;
        _speed = speed;
        Show();
    }

    /// <summary>The setup the character plays by its own machines, as the setup editor beside it edits; empty plays what <see cref="Play"/> names.</summary>
    public string PlayedSetup
    {
        get
        {
            return _setup;
        }
    }

    /// <summary>Plays the setup on the character by its machines, at full speed, or with an empty path goes back to what was played.</summary>
    public void PlaySetup(string path)
    {
        if (string.Equals(path, _setup, StringComparison.Ordinal))
        {
            return;
        }

        _setup = path;
        Show();
    }

    /// <summary>Puts what plays at the seconds into it, when it is elsewhere: a scrub, a pause or the first frame; the twin of a compare too.</summary>
    public void Hold(float seconds)
    {
        Entity root;
        if (TryGetRoot(out root))
        {
            HoldAt(root, seconds);
        }

        Entity twin;
        if (TryGetTwin(out twin))
        {
            HoldAt(twin, seconds);
        }
    }

    /// <summary>
    /// Shows the clip compressed two ways side by side, as the Compression tab's compare does (board 7): the character plays the
    /// left, its twin beside it the right, both held where <see cref="Hold"/> puts them.
    /// </summary>
    public void ShowCompare(Clip? left, Clip right)
    {
        if (left is not null)
        {
            byte[] leftBytes = WriteClip(left);
            _scene.ShowFile(LeftClip + BuiltSuffix, leftBytes);
        }

        byte[] rightBytes = WriteClip(right);
        _scene.ShowFile(RightClip + BuiltSuffix, rightBytes);
        bool leftCompressed = left is not null;
        if (_comparing && leftCompressed == _leftCompressed)
        {
            return;
        }

        _comparing = true;
        _leftCompressed = leftCompressed;
        Show();
    }

    /// <summary>Takes the twin away, and the character plays what it played before the compare.</summary>
    public void HideCompare()
    {
        if (!_comparing)
        {
            return;
        }

        _comparing = false;
        Show();
    }

    /// <summary>The twin of a compare in the game; false without a compare or before it is loaded.</summary>
    public bool TryGetTwin(out Entity twin)
    {
        twin = Entity.None;
        if (!_comparing)
        {
            return false;
        }

        twin = _scene.Game.Names.Find(TwinId);
        return !twin.IsNone && _scene.Game.Animation.Animators.Has(twin);
    }

    /// <summary>The twin's pose in the skeleton's space as last posed; false without a compare or before its first pose.</summary>
    public bool TryGetTwinPose(out ReadOnlySpan<JointTransform> pose)
    {
        pose = ReadOnlySpan<JointTransform>.Empty;
        Entity twin;
        if (!TryGetTwin(out twin))
        {
            return false;
        }

        pose = _scene.Game.Animation.Animators.GetModelPose(twin);
        return pose.Length > 0;
    }

    /// <summary>Where the twin of a compare stands: beside the character, to its right.</summary>
    public Transform TwinPlace
    {
        get
        {
            Transform place = Transform.Identity;
            place.Position = new Vector3(TwinGap, 0, 0);
            return place;
        }
    }

    private void HoldAt(Entity entity, float seconds)
    {
        AnimatorTable animators = _scene.Game.Animation.Animators;
        animators.SetRealTime(entity, true);
        float now = animators.GetTime(entity, AnimatorDescription.FullBody);
        if (MathF.Abs(now - seconds) > SameTime)
        {
            animators.SetTime(entity, AnimatorDescription.FullBody, seconds);
        }
    }

    private static byte[] WriteClip(Clip clip)
    {
        using MemoryStream stream = new MemoryStream();
        ClipBinary.Write(clip, stream);
        return stream.ToArray();
    }

    /// <summary>Puts the blend space playing at the phase, as the Phases dock's scrub does.</summary>
    public void SetPhase(float phase)
    {
        Entity root;
        if (TryGetRoot(out root))
        {
            _scene.Game.Animation.Animators.SetPhase(root, AnimatorDescription.FullBody, phase);
        }
    }

    /// <summary>Gives the setup's parameter the value, such as a blend space's axis at the cursor; kept when the character is made again.</summary>
    public void SetParameter(string name, float value)
    {
        _parameters[name] = value;
        Entity root;
        if (TryGetRoot(out root))
        {
            _scene.Game.Animation.Animators.SetParameter(root, name, value);
        }
    }

    /// <summary>Gives the game the character file as edited, so the stage shows it before it is saved.</summary>
    public void ShowFile(string text)
    {
        _scene.ShowFile(Path, text);
    }

    /// <summary>Draws the character at the level of detail the character bar chose.</summary>
    public void SetPreview(MeshPreview preview)
    {
        _preview = preview;
    }

    /// <summary>The character's entity in the game; false until the stage's scene is loaded.</summary>
    public bool TryGetRoot(out Entity root)
    {
        root = _scene.Game.Names.Find(RootId);
        return !root.IsNone && _scene.Game.Animation.Animators.Has(root);
    }

    /// <summary>The character's skeleton and its pose in the skeleton's space as last posed; false before the first pose.</summary>
    public bool TryGetPose(out Skeleton? skeleton, out ReadOnlySpan<JointTransform> pose)
    {
        skeleton = null;
        pose = ReadOnlySpan<JointTransform>.Empty;
        Entity root;
        if (!TryGetRoot(out root))
        {
            return false;
        }

        AnimatorTable animators = _scene.Game.Animation.Animators;
        skeleton = animators.GetSkeleton(root);
        pose = animators.GetModelPose(root);
        return skeleton is not null && pose.Length == skeleton.Names.Count;
    }

    public void Dispose()
    {
        _scene.EndAlone();
    }

    private void Show()
    {
        _scene.ShowAlone(ScenePath, WriteScene());
    }

    private string WriteScene()
    {
        string played = _plays;
        if (_comparing && _leftCompressed)
        {
            played = LeftClip;
        }

        JsonObject character = WriteCharacter(RootId, "Character", played, 0);
        JsonArray entities = new JsonArray();
        entities.Add(character);
        if (_comparing)
        {
            JsonObject twin = WriteCharacter(TwinId, "Twin", RightClip, TwinGap);
            entities.Add(twin);
        }

        entities.Add(WriteLight());
        if (_day is not null)
        {
            JsonObject day = new JsonObject();
            day["id"] = DayId.ToString();
            day["name"] = "Day";
            day[EnvironmentKind] = _day.DeepClone();
            entities.Add(day);
        }

        JsonObject scene = new JsonObject();
        scene["entities"] = entities;
        return scene.ToJsonString();
    }

    private JsonObject WriteCharacter(EntityId id, string name, string played, float x)
    {
        JsonObject animator = new JsonObject();
        animator["actor"] = Path;
        bool own = _setup.Length > 0 && id == RootId;
        if (own)
        {
            animator["setup"] = _setup;
            animator["speed"] = 1;
        }
        else
        {
            animator["setup"] = SetupPath;
            animator["speed"] = _speed;
        }

        if (played.Length > 0 && !own)
        {
            JsonObject plays = new JsonObject();
            plays[AnimatorDescription.FullBody] = played;
            animator["plays"] = plays;
        }

        if (_parameters.Count > 0)
        {
            JsonObject parameters = new JsonObject();
            foreach (KeyValuePair<string, float> parameter in _parameters)
            {
                parameters[parameter.Key] = parameter.Value;
            }

            animator["parameters"] = parameters;
        }

        animator["fade"] = 0;
        animator["measureMotion"] = false;
        JsonObject character = new JsonObject();
        character["id"] = id.ToString();
        character["name"] = name;
        JsonObject place = new JsonObject();
        place["position"] = new JsonArray(x, 0, 0);
        character["transform"] = place;
        character["animator"] = animator;
        character["meshLook"] = new JsonObject();
        return character;
    }

    /// <summary>The light at the view that shows the character however the level is lit, reaching past the view's pivot.</summary>
    private JsonObject WriteLight()
    {
        JsonObject light = new JsonObject();
        light["color"] = new JsonArray(1, 1, 1);
        light["intensity"] = 4;
        light["range"] = (_camera.PivotDistance * 2) + WorkLightReach;
        JsonObject place = new JsonObject();
        Vector3 position = _camera.Position;
        place["position"] = new JsonArray(position.X, position.Y, position.Z);
        JsonObject entity = new JsonObject();
        entity["id"] = LightId.ToString();
        entity["name"] = "Work Light";
        entity["transform"] = place;
        entity["pointLight"] = light;
        return entity;
    }

    /// <summary>The level's day, as the entity holding its environment names it; null for a level with none.</summary>
    private static JsonNode? FindDay(EditorScene scene)
    {
        IReadOnlyList<SceneEntity> entities = scene.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            JsonNode? day = scene.GetComponent(entities[index], EnvironmentKind);
            if (day is not null)
            {
                return day.DeepClone();
            }
        }

        return null;
    }
}
