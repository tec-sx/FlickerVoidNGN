using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Direction.Effects;

/// <summary>
/// The effect "shakeCamera": <c>{ "type": "shakeCamera", "strength": 0.5, "seconds": 0.5 }</c> shakes the camera shown, or the one
/// named with <c>"camera": "&lt;id&gt;"</c>, unless it shakes harder already. A game without Direction reads it and does nothing.
/// </summary>
public sealed class ShakeCameraEffect : Effect
{
    public const string Name = "shakeCamera";

    private readonly DirectionManager? _direction;

    public float Strength = 0.5f;
    public float Seconds = 0.5f;

    /// <summary>The camera shaken; none for the camera shown.</summary>
    public EntityId Camera;

    public ShakeCameraEffect(DirectionManager? direction)
    {
        _direction = direction;
    }

    public override void Apply(in RuleContext context)
    {
        if (_direction is null)
        {
            return;
        }

        Entity camera = _direction.FindCamera(Camera);
        if (!camera.IsNone)
        {
            _direction.Cameras.Shake(camera, Strength, Seconds);
        }
    }

    internal static ShakeCameraEffect Read(DirectionManager? direction, JsonElement data)
    {
        ShakeCameraEffect effect = new ShakeCameraEffect(direction);
        FieldReader fields = FieldReader.Silent(data);
        effect.Strength = fields.Number("strength"u8, effect.Strength, 0, 1);
        effect.Seconds = fields.Number("seconds"u8, effect.Seconds, 0.001f, float.MaxValue);
        effect.Camera = fields.Id("camera"u8);
        return effect;
    }
}
