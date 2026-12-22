using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Camera.Transitions;

/// <summary>
/// The effect "fadeScreen": <c>{ "type": "fadeScreen", "amount": 1, "seconds": 0.5, "color": [0, 0, 0] }</c> fades the picture,
/// never the interface, to the amount of the colour from where it is (0 brings it back). A game without the director does nothing.
/// </summary>
public sealed class FadeScreenEffect : Effect
{
    public const string Name = "fadeScreen";

    private readonly CameraDirector? _director;

    public float Amount = 1;
    public float Seconds = 0.5f;
    public Vector3 Color;

    public FadeScreenEffect(CameraDirector? director)
    {
        _director = director;
    }

    public override void Apply(in RuleContext context)
    {
        Request();
    }

    public int Request()
    {
        if (_director is null)
        {
            return 0;
        }

        return _director.FadeScreen(Color, Amount, Seconds);
    }

    internal static FadeScreenEffect Read(CameraDirector? director, JsonElement data)
    {
        FadeScreenEffect effect = new FadeScreenEffect(director);
        FieldReader fields = FieldReader.ForRule(data);
        effect.Amount = fields.Number("amount"u8, effect.Amount, 0, 1);
        effect.Seconds = fields.Number("seconds"u8, effect.Seconds, 0, CameraTransition.MostSeconds);
        Vector3 color = fields.Vector("color"u8, Vector3.Zero);
        effect.Color = Vector3.Clamp(color, Vector3.Zero, Vector3.One);
        return effect;
    }
}
