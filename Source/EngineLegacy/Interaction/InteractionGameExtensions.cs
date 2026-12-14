using System.Numerics;
using System.Text;
using System.Text.Json;

using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Interaction.Highlights;
using FlickerVoid.EngineLegacy.Interaction.Interactables;
using FlickerVoid.EngineLegacy.Interaction.Interactors;
using FlickerVoid.EngineLegacy.Interaction.Locks;
using FlickerVoid.EngineLegacy.Interaction.Prompts;
using FlickerVoid.EngineLegacy.Interaction.Serialization;
using FlickerVoid.EngineLegacy.Interaction.Toggles;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Debugging;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EngineLegacy.Interaction;

/// <summary>
/// Adds interaction to a game: the <c>interactable</c>, <c>interactor</c> and <c>interactionUi</c> data asset types, the
/// <c>interactorTags</c> and <c>locked</c> conditions, the <c>interactable</c>, <c>interactor</c>, <c>focusHighlight</c>,
/// <c>interactionPrompt</c>, <c>lock</c>, <c>toggle</c>, <c>usePoint</c> and <c>useSweep</c> components, the systems that run them, what saves keep of interactables,
/// locks and toggles, the content check's rules for their entities, and the <c>interaction.</c> console variables and commands.
/// </summary>
public static class InteractionGameExtensions
{
    private static readonly QueryDescription Interactables = new QueryDescription().WithAll<ActiveInteractable>();

    public static InteractionSystem AddInteraction(this Game game)
    {
        game.Data.AddResolver(InteractionJsonContext.Default);
        game.Data.Register<InteractableDefinition>("interactable");
        game.Data.Register<InteractorDefinition>("interactor");
        game.Data.Register<InteractionUiSettings>("interactionUi");
        game.Data.RegisterDerived<Condition, InteractorTagsCondition>("interactorTags");
        game.Data.RegisterDerived<Condition, LockedCondition>("locked");
        game.Spawner.Register("interactable", InteractionJsonContext.Default.Interactable);
        game.Spawner.Register("interactor", InteractionJsonContext.Default.Interactor);
        game.Spawner.Register("focusHighlight", InteractionJsonContext.Default.FocusHighlight);
        game.Spawner.Register("interactionPrompt", InteractionJsonContext.Default.InteractionPrompt);
        game.Spawner.Register("lock", InteractionJsonContext.Default.Lockable);
        game.Spawner.Register("toggle", InteractionJsonContext.Default.Toggle);
        game.Spawner.Register("usePoint", InteractionJsonContext.Default.UsePoint);
        game.Spawner.Register("useSweep", InteractionJsonContext.Default.UseSweep);
        game.SaveStates.AddComponent("lock", InteractionJsonContext.Default.Lockable);
        game.SaveStates.AddComponent("toggle", InteractionJsonContext.Default.Toggle);
        game.Schemas.EntityChecks.Add(CheckEntity);
        InteractionSettings settings = new();
        foreach (ConsoleVariable variable in settings.Variables)
        {
            game.DebugConsole.Add(variable);
        }

        InteractionSystem interaction = new(game, settings);
        game.FixedSystems.Add(interaction);
        game.Services.AddService(interaction);
        InteractionPromptSystem prompts = new(game.World, game.Events, game.Lifecycle, game.Services, interaction);
        game.Services.AddService(prompts);
        _ = new FocusHighlightSystem(game.World, game.Events, settings);
        _ = new LockSystem(game.World, game.Events);
        _ = new ToggleSystem(game.World, game.Events);
        AddCommands(game, interaction);
        return interaction;
    }

    /// <summary>
    /// The content check's rules: an interactable names its definition, a prompt or a focus highlight has what it serves, and a use
    /// point used from both sides has a face.
    /// </summary>
    private static void CheckEntity(IReadOnlyDictionary<string, JsonElement> components, ICollection<string> problems)
    {
        if (components.TryGetValue("interactable", out JsonElement interactable))
        {
            bool named = interactable.ValueKind == JsonValueKind.Object
                && interactable.TryGetProperty("definition", out JsonElement definition)
                && definition.GetString() is { Length: > 0 };
            if (!named)
            {
                problems.Add("Its interactable names no definition, so it can never be used.");
            }
        }

        if (components.ContainsKey("interactionPrompt") && !components.ContainsKey("interactor"))
        {
            problems.Add("Its interactionPrompt needs an interactor on the same entity.");
        }

        if (components.ContainsKey("focusHighlight") && !components.ContainsKey("interactable"))
        {
            problems.Add("Its focusHighlight needs an interactable on the same entity.");
        }

        if (components.TryGetValue("usePoint", out JsonElement use) && IsTwoSidedWithoutFace(use))
        {
            problems.Add("Its use point is two-sided but has no face.");
        }
    }

    private static bool IsTwoSidedWithoutFace(JsonElement use)
    {
        if (use.ValueKind != JsonValueKind.Object || !use.TryGetProperty("twoSided", out JsonElement twoSided) || twoSided.ValueKind != JsonValueKind.True)
        {
            return false;
        }

        if (!use.TryGetProperty("face", out JsonElement face) || face.ValueKind != JsonValueKind.Array)
        {
            return true;
        }

        foreach (JsonElement part in face.EnumerateArray())
        {
            if (part.ValueKind == JsonValueKind.Number && part.GetSingle() != 0)
            {
                return false;
            }
        }

        return true;
    }

    private static void AddCommands(Game game, InteractionSystem interaction)
    {
        ConsoleCommand list = new(
            "interaction.List",
            "Lists the interactables by distance from the first interactor, with their state.",
            _ => ListInteractables(game.World, interaction));
        ConsoleCommand focus = new(
            "interaction.Focus",
            "Says what each interactor is focused on and how many offers it is shown.",
            _ => DescribeFocus(game.World, interaction));
        game.DebugConsole.Add(list);
        game.DebugConsole.Add(focus);
    }

    private static string ListInteractables(World world, InteractionSystem interaction)
    {
        Vector3 from = Vector3.Zero;
        Entity watched = interaction.Debug.Interactor;
        if (watched != Entity.Null && world.IsAlive(watched) && world.TryGet(watched, out Transform at))
        {
            from = at.Position;
        }

        List<(float Distance, string Line)> lines = [];
        world.Query(in Interactables, (Entity entity, ref ActiveInteractable active) =>
        {
            float distance = 0;
            if (world.TryGet(entity, out Transform transform))
            {
                distance = Vector3.Distance(from, transform.Position);
            }

            string name = DescribeEntity(world, entity);
            lines.Add((distance, $"{name}: {distance:0.0} m, {active.State}"));
        });

        lines.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));
        StringBuilder text = new();
        foreach ((float _, string line) in lines)
        {
            text.AppendLine(line);
        }

        return text.ToString();
    }

    private static string DescribeFocus(World world, InteractionSystem interaction)
    {
        StringBuilder text = new();
        QueryDescription interactors = new QueryDescription().WithAll<ActiveInteractor>();
        world.Query(in interactors, (Entity entity) =>
        {
            Entity focus = interaction.GetFocus(entity);
            int offers = interaction.GetOffers(entity).Count;
            string name = DescribeEntity(world, entity);
            string target = "none";
            if (focus != Entity.Null)
            {
                target = DescribeEntity(world, focus);
            }

            text.AppendLine($"{name}: target {target}, offers {offers}");
        });
        return text.ToString();
    }

    private static string DescribeEntity(World world, Entity entity)
    {
        if (world.TryGet(entity, out EntityName name))
        {
            return name.Value;
        }

        return $"#{entity.Id}";
    }
}
