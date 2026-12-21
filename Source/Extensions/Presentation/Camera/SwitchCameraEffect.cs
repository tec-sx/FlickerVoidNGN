using System.IO;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Camera;

/// <summary>
/// The effect "switchCamera": <c>{ "type": "switchCamera", "camera": "&lt;id&gt;", "switch": "push", "transition": { "type":
/// "blend", "seconds": 1 } }</c> switches, pushes or pops (which names no camera). A game without the director reads it and does
/// nothing.
/// </summary>
public sealed class SwitchCameraEffect : Effect
{
    public const string Name = "switchCamera";

    private readonly CameraDirector? _director;
    private readonly EntityNames _names;

    public EntityId Camera;
    public CameraSwitchType Switch;
    public CameraTransition Transition;

    public SwitchCameraEffect(CameraDirector? director, EntityNames names)
    {
        _director = director;
        _names = names;
    }

    public override void Apply(in RuleContext context)
    {
        Request();
    }

    /// <summary>Asks the director for the switch and returns its number; 0 when there was none to make.</summary>
    public int Request()
    {
        if (_director is null)
        {
            return 0;
        }

        Entity camera = _names.Find(Camera);
        if (camera.IsNone && Switch != CameraSwitchType.Pop)
        {
            return 0;
        }

        return _director.Request(Switch, camera, in Transition);
    }

    internal static SwitchCameraEffect Read(CameraDirector? director, EntityNames names, JsonElement data)
    {
        SwitchCameraEffect effect = new SwitchCameraEffect(director, names);
        FieldReader fields = FieldReader.Silent(data);
        string? problem;
        effect.Switch = CameraReading.ReadSwitchType(fields, out problem);
        Throw(problem);
        effect.Camera = fields.Id("camera"u8);
        if (effect.Camera.IsNone && effect.Switch != CameraSwitchType.Pop)
        {
            throw new InvalidDataException("A switchCamera names its camera.");
        }

        JsonElement transition;
        data.TryGetProperty("transition"u8, out transition);
        effect.Transition = CameraTransition.Read(transition, out problem);
        Throw(problem);
        return effect;
    }

    private static void Throw(string? problem)
    {
        if (problem is not null)
        {
            throw new InvalidDataException("A switchCamera: " + problem);
        }
    }
}
