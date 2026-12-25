using Straylight.Editor.Core.Menus;

namespace Straylight.Editor.Core.Inspector;

/// <summary>The Add Component menu's choices: each component under its module, with an icon for what it is.</summary>
public static class ComponentChoices
{
    /// <summary>Icons for components that say what they are, else their module's.</summary>
    private static readonly Dictionary<string, string> ByComponent = new()
    {
        ["camera"] = "Camera",
        ["follow"] = "Crosshair",
        ["startCamera"] = "Play",
        ["pointLight"] = "PointLight",
        ["spotLight"] = "SpotLight",
        ["probes"] = "Probe",
        ["fog"] = "Environment",
        ["indoor"] = "Grid",
        ["volume"] = "Grid",
        ["decal"] = "Stamp",
        ["coat"] = "Layers",
        ["meshLook"] = "Look",
        ["solid"] = "Cube",
        ["animator"] = "Character",
        ["rigidBody"] = "Physics",
        ["trigger"] = "Trigger",
        ["sceneMood"] = "Mood",
        ["sceneEnvironment"] = "Environment",
        ["meshRenderer"] = "Look",
        ["greybox"] = "Cube",
        ["protagonist"] = "Character",
        ["transform"] = "Transform",
        ["interactable"] = "Talk",
        ["scannable"] = "Scan",
        ["mapMarker"] = "Pin",
        ["perception"] = "Visible",
        ["perceiver"] = "Eye",
        ["perceivable"] = "Eye",
        ["senses"] = "Eye",
        ["footsteps"] = "Ear",
        ["soundPortal"] = "Ear",
        ["soundMask"] = "Ear",
        ["outline"] = "Outline",
        ["vehicle"] = "Vehicle",
        ["building"] = "Building",
        ["prop"] = "Prop",
        ["character"] = "Character",
        ["foliage"] = "Tree",
        ["foliageScatter"] = "Tree",
    };

    private static readonly Dictionary<string, string> ByModule = new()
    {
        ["Rendering"] = "Look",
        ["Graphics"] = "Look",
        ["Volumes"] = "Grid",
        ["Coats"] = "Brush",
        ["Camera"] = "Film",
        ["Architect"] = "Building",
        ["Animation"] = "Character",
        ["Character"] = "Character",
        ["Navigation"] = "Behaviour",
        ["Audio"] = "Music",
        ["Music"] = "Music",
        ["Environment"] = "Environment",
        ["Direction"] = "Camera",
        ["Cameras"] = "Camera",
        ["Characters"] = "Behaviour",
        ["Ai"] = "Behaviour",
        ["Gameplay"] = "Behaviour",
        ["Physics"] = "Physics",
        ["Interaction"] = "Interact",
        ["Inventory"] = "Inventory",
        ["Attributes"] = "Attributes",
        ["Abilities"] = "Attributes",
        ["Story"] = "Story",
        ["Dialogue"] = "Story",
        ["Flow"] = "Flow",
        ["Maps"] = "Pin",
        ["Runtime"] = "Transform",
        ["Vehicles"] = "Vehicle",
        ["Buildings"] = "Building",
        ["Props"] = "Prop",
        ["Foliage"] = "Tree",
        ["Creations"] = "Cube",
        ["Perception"] = "Eye",
        ["Awareness"] = "Eye",
        ["Subjects"] = "Eye",
        ["Hearing"] = "Ear",
    };

    /// <summary>The icon of everything: the inspector rail's All.</summary>
    public const string AllIcon = "Layers";

    private const string OtherIcon = "Entity";

    public static IReadOnlyList<MenuChoice> Build(IEnumerable<string> components, Action<string> add, Func<string, string> module)
    {
        List<MenuChoice> choices = [];
        foreach (string component in components)
        {
            string name = DisplayNames.FromIdentifier(component);
            string group = module(component);
            choices.Add(new MenuChoice(name, () => add(component), group, GetIcon(component, group)));
        }

        return [.. choices.OrderBy(choice => choice.Group, StringComparer.Ordinal).ThenBy(choice => choice.Name, StringComparer.Ordinal)];
    }

    /// <summary>The module from the namespace of the kind that reads the component: Physics for <c>Straylight.Framework.Physics</c>.</summary>
    internal static string GetModule(string? space)
    {
        if (string.IsNullOrEmpty(space))
        {
            return "Other";
        }

        string[] parts = space.Split('.');
        string last = parts[^1];
        if (last == "Entities" || last == "Framework")
        {
            return "Runtime";
        }

        return last;
    }

    /// <summary>The icon of a module on the inspector's category rail.</summary>
    public static string GetModuleIcon(string module) => ByModule.GetValueOrDefault(module, OtherIcon);

    /// <summary>The icon of a component: its own when it says what it is, else its module's.</summary>
    internal static string GetIcon(string component, string module)
    {
        if (ByComponent.TryGetValue(component, out string? icon))
        {
            return icon;
        }

        return GetModuleIcon(module);
    }
}
