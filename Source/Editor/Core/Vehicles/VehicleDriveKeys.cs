using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;

namespace Straylight.Editor.Core.Vehicles;

/// <summary>The keys of a vehicle's test drive among the editor's key bindings: those it is driven with are those its bar names. Escape, which ends it, stays fixed.</summary>
public static class VehicleDriveKeys
{
    public const string Section = "Vehicles";

    public const string Start = "Vehicles.Drive";
    public const string Forward = "Vehicles.Forward";
    public const string Back = "Vehicles.Back";
    public const string Left = "Vehicles.Left";
    public const string Right = "Vehicles.Right";
    public const string HandBrake = "Vehicles.HandBrake";

    public static void Register(KeyBindings bindings)
    {
        bindings.Add(Section, "Drive", "Test drive", new KeyChord(ViewportKey.T));
        bindings.Add(Section, "Forward", "Drive on", new KeyChord(ViewportKey.W));
        bindings.Add(Section, "Back", "Brake and go back", new KeyChord(ViewportKey.S));
        bindings.Add(Section, "Left", "Steer left", new KeyChord(ViewportKey.A));
        bindings.Add(Section, "Right", "Steer right", new KeyChord(ViewportKey.D));
        bindings.Add(Section, "HandBrake", "Hand brake", new KeyChord(ViewportKey.Space));
    }

    /// <summary>The key the action is on, as a person reads it; empty for one on none.</summary>
    public static string GetText(KeyBindings bindings, string action)
    {
        KeyBinding? binding = bindings.Get(action);
        if (binding is null)
        {
            return string.Empty;
        }

        return binding.Chord.ToString();
    }

    /// <summary>1 while the action's key is held, else 0.</summary>
    public static float Read(KeyBindings bindings, string action, in ViewportInput input)
    {
        KeyBinding? binding = bindings.Get(action);
        if (binding is null || !binding.Chord.HasKey || !input.IsHeld(binding.Chord.Key))
        {
            return 0;
        }

        return 1;
    }
}
