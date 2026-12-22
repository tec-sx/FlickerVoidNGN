using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Curves;
using Straylight.Framework.Reading;

namespace Straylight.Extensions.Presentation.Camera;

/// <summary>
/// How a switch looks: <c>{ "type": "blend", "seconds": 1, "ease": "easeInOut" }</c>, <c>{ "type": "fade", "seconds": 0.4,
/// "inSeconds": 0.6, "color": [0, 0, 0] }</c>, <c>{ "type": "dissolve", "seconds": 1 }</c> or a cut, which is what is left out.
/// </summary>
public struct CameraTransition
{
    /// <summary>The words a transition's <c>type</c> takes, a cut first; tools offer them.</summary>
    public static readonly string[] TypeNames = new string[] { "cut", "blend", "fade", "dissolve" };

    public CameraTransitionType Type;

    /// <summary>Seconds a blend or a dissolve takes, or a fade takes to go dark.</summary>
    public float Seconds;

    /// <summary>Seconds a fade takes to come back after the cut.</summary>
    public float InSeconds;

    /// <summary>The colour a fade goes through, in display values.</summary>
    public Vector3 Color;

    public EaseType Ease;

    public static CameraTransition Cut()
    {
        return new CameraTransition();
    }

    public static CameraTransition Blend(float seconds)
    {
        CameraTransition transition = new CameraTransition();
        transition.Type = CameraTransitionType.Blend;
        transition.Seconds = seconds;
        transition.Ease = EaseType.EaseInOut;
        return transition;
    }

    public static CameraTransition Fade(float outSeconds, float inSeconds)
    {
        CameraTransition transition = new CameraTransition();
        transition.Type = CameraTransitionType.Fade;
        transition.Seconds = outSeconds;
        transition.InSeconds = inSeconds;
        return transition;
    }

    public static CameraTransition Dissolve(float seconds)
    {
        CameraTransition transition = new CameraTransition();
        transition.Type = CameraTransitionType.Dissolve;
        transition.Seconds = seconds;
        transition.Ease = EaseType.Linear;
        return transition;
    }

    /// <summary>The transition a field holds; a cut when it is left out, or, with the problem, when it can't be read.</summary>
    public static CameraTransition Read(FieldReader owner, ReadOnlySpan<byte> name, out string? problem)
    {
        problem = null;
        CameraTransition transition = new CameraTransition();
        JsonElement data;
        if (!owner.TryGet(name, out data))
        {
            return transition;
        }

        if (data.ValueKind != JsonValueKind.Object)
        {
            problem = "its transition is not an object.";
            return transition;
        }

        FieldReader fields = owner.Inside(name);
        string type = fields.Text("type"u8, "cut");
        switch (type)
        {
            case "cut":
                return transition;
            case "blend":
                transition.Type = CameraTransitionType.Blend;
                transition.Ease = EaseType.EaseInOut;
                break;
            case "fade":
                transition.Type = CameraTransitionType.Fade;
                break;
            case "dissolve":
                transition.Type = CameraTransitionType.Dissolve;
                break;
            default:
                problem = "its transition's type \"" + type + "\" is none of cut, blend, fade and dissolve.";
                return transition;
        }

        transition.Seconds = fields.Number("seconds"u8, 0.5f, 0, float.MaxValue);
        transition.InSeconds = fields.Number("inSeconds"u8, transition.Seconds, 0, float.MaxValue);
        transition.Color = fields.Vector("color"u8, Vector3.Zero);
        string ease = fields.Text("ease"u8, "");
        if (ease.Length > 0)
        {
            EaseType read;
            if (Straylight.Framework.Curves.Ease.TryParse(ease, out read))
            {
                transition.Ease = read;
            }
            else
            {
                problem = "its transition's ease \"" + ease + "\" is no ease.";
            }
        }

        return transition;
    }

    public readonly void Write(Utf8JsonWriter writer, string name)
    {
        if (Type == CameraTransitionType.Cut)
        {
            return;
        }

        writer.WriteStartObject(name);
        switch (Type)
        {
            case CameraTransitionType.Blend:
                writer.WriteString("type", "blend");
                break;
            case CameraTransitionType.Fade:
                writer.WriteString("type", "fade");
                break;
            default:
                writer.WriteString("type", "dissolve");
                break;
        }

        writer.WriteNumber("seconds", Seconds);
        if (Type == CameraTransitionType.Fade)
        {
            writer.WriteNumber("inSeconds", InSeconds);
            CameraReading.WriteVector(writer, "color", Color);
        }
        else
        {
            writer.WriteString("ease", Straylight.Framework.Curves.Ease.GetName(Ease));
        }

        writer.WriteEndObject();
    }

    /// <summary>The seconds it takes in all.</summary>
    public readonly float Length
    {
        get
        {
            if (Type == CameraTransitionType.Fade)
            {
                return Seconds + InSeconds;
            }

            if (Type == CameraTransitionType.Cut)
            {
                return 0;
            }

            return Math.Max(Seconds, 0);
        }
    }
}
