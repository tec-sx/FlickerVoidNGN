using Straylight.Framework.Texts;

namespace Straylight.Kits.Driving;

/// <summary>An action of driving and what a player reads beside its key.</summary>
public readonly struct DrivingKey
{
    public readonly string Action;
    public readonly LocalizedText Text;

    public DrivingKey(string action, string key, string text)
    {
        Action = action;
        Text = new LocalizedText(key, text, null);
    }
}
