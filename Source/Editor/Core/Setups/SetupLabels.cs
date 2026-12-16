using System.Globalization;

using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Editor.Core.Setups.Files;

namespace Straylight.Editor.Core.Setups;

/// <summary>How the setup editor says a transition's rules: its conditions, the inverted ones with <c>not</c>, and how long they hold.</summary>
public static class SetupLabels
{
    public static string Describe(SetupTypes types, AnimationCondition condition)
    {
        string text = types.Describe(condition);
        if (condition.Invert)
        {
            return $"not {text}";
        }

        return text;
    }

    /// <summary>A transition's conditions joined, then how long they must hold; <c>always</c> without conditions.</summary>
    public static string Describe(SetupTypes types, SetupTransition transition)
    {
        string text = "always";
        if (transition.Conditions.Count > 0)
        {
            IEnumerable<string> parts = transition.Conditions.Select(condition => Describe(types, condition));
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
