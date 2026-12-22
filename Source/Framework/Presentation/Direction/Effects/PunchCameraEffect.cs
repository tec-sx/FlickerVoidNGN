using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Direction.Effects;

/// <summary>
/// The effect "punchCamera": <c>{ "type": "punchCamera", "amount": 0.12 }</c> zooms the camera shown in and back, or the one named
/// with <c>"camera": "&lt;id&gt;"</c>; without an amount, by the camera's own. A game without Direction reads it and does nothing.
/// </summary>
public sealed class PunchCameraEffect : Effect
{
    public const string Name = "punchCamera";

    private readonly DirectionManager? _direction;

    /// <summary>How much larger the picture shows at the punch's top; NaN for the camera's own amount.</summary>
    public float Amount = float.NaN;

    /// <summary>The camera punched; none for the camera shown.</summary>
    public EntityId Camera;

    public PunchCameraEffect(DirectionManager? direction)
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
        if (camera.IsNone)
        {
            return;
        }

        if (float.IsNaN(Amount))
        {
            _direction.Cameras.Punch(camera);
            return;
        }

        _direction.Cameras.Punch(camera, Amount);
    }

    internal static PunchCameraEffect Read(DirectionManager? direction, JsonElement data)
    {
        PunchCameraEffect effect = new PunchCameraEffect(direction);
        FieldReader fields = FieldReader.ForRule(data);
        effect.Amount = fields.Number("amount"u8, float.NaN);
        effect.Camera = fields.Id("camera"u8);
        return effect;
    }
}
