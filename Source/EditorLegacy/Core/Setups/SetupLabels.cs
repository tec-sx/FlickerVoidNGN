using System.Globalization;

using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;

namespace FlickerVoid.EditorLegacy.Core.Setups;

/// <summary>How the setup editor says a transition's rules: its conditions, the inverted ones with <c>not</c>, and how long they hold.</summary>
public static class SetupLabels
{
    public static string Describe(Condition condition)
    {
        string text = condition.Describe();
        if (condition.Invert)
        {
            return $"not {text}";
        }

        return text;
    }

    /// <summary>A transition's conditions joined, then how long they must hold; <c>always</c> without conditions.</summary>
    public static string Describe(SetupTransition transition)
    {
        string text = "always";
        if (transition.Conditions.Count > 0)
        {
            IEnumerable<string> parts = transition.Conditions.Select(Describe);
            text = string.Join(" and ", parts);
        }

        if (transition.HeldFor > 0)
        {
            string seconds = transition.HeldFor.ToString("0.##", CultureInfo.InvariantCulture);
            text = $"{text} · {seconds} s";
        }

        return text;
    }
}
