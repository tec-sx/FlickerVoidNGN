using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Data;

namespace FlickerVoid.EngineLegacy.Platform.Input;

/// <summary>
/// The player's bindings: the actions the player bound apart from the project's input map, kept as an input map file in the user's
/// folder (only those actions, each with all its bindings) and read over the project's. <see cref="Load"/> gives the input actions the
/// project's map with the player's bindings in place, and binding or resetting through it changes their map at once; save once the
/// player has changed something, such as when a bindings screen closes.
/// </summary>
public sealed class UserBindings(InputActions actions, DataTypes types, string path)
{
    /// <summary>The player's bindings file in the game's folder of the user's local application data.</summary>
    public const string FileName = "Bindings.fvdata";

    /// <summary>The player's bindings file.</summary>
    public string Path => path;

    /// <summary>The project's map, as the game gave it to <see cref="Load"/>.</summary>
    public InputMap Project { get; private set; } = new();

    /// <summary>
    /// Keeps the project's map and gives the input actions a copy with the player's bindings in place; returns what it skipped and
    /// why, such as an action the project's map no longer has or a file it could not read.
    /// </summary>
    public IReadOnlyList<string> Load(InputMap project)
    {
        Project = project;
        List<string> problems = [];
        InputMap map = Copy(project);
        InputMap? player = Read(problems);
        if (player is not null)
        {
            foreach (InputActionDefinition bound in player.Actions)
            {
                InputActionDefinition? action = map.FindAction(bound.Id);
                if (action is null)
                {
                    problems.Add($"{bound.Id} is not an action of the game's input map, so its bindings were skipped.");
                    continue;
                }

                action.Bindings = Copy(bound.Bindings);
            }
        }

        actions.Map = map;
        return problems;
    }

    /// <summary>
    /// Binds the key or mouse button of <paramref name="binding"/> to the action's <paramref name="way"/>: its first key or button
    /// binding of that value (up for moving, or <see cref="Vector2.UnitX"/> for a plain press), or a new one when it has none, such
    /// as a way the game added after the player bound the action. Nothing changes when the map has no such action.
    /// </summary>
    public void Bind(Tag action, Vector2 way, InputBinding binding)
    {
        InputMap map = Copy(actions.Map);
        InputActionDefinition? definition = map.FindAction(action);
        if (definition is null)
        {
            return;
        }

        InputBinding? bound = definition.Bindings.Find(candidate => candidate.Value == way && !candidate.MouseMovement);
        if (bound is null)
        {
            bound = new InputBinding { Value = way };
            definition.Bindings.Add(bound);
        }

        bound.Key = binding.Key;
        bound.Button = binding.Button;
        actions.Map = map;
    }

    /// <summary>Puts the action's bindings back to the project's.</summary>
    public void Reset(Tag action)
    {
        InputActionDefinition? project = Project.FindAction(action);
        if (project is null)
        {
            return;
        }

        InputMap map = Copy(actions.Map);
        InputActionDefinition? current = map.FindAction(action);
        if (current is null)
        {
            return;
        }

        current.Bindings = Copy(project.Bindings);
        actions.Map = map;
    }

    /// <summary>Whether the action's bindings differ from the project's.</summary>
    public bool IsChanged(Tag action)
    {
        InputActionDefinition? project = Project.FindAction(action);
        InputActionDefinition? current = actions.Map.FindAction(action);
        if (project is null || current is null)
        {
            return false;
        }

        return !AreSame(project.Bindings, current.Bindings);
    }

    /// <summary>
    /// Writes the actions bound apart from the project's to the player's file, or removes the file when none are; returns why it could
    /// not, or null.
    /// </summary>
    public string? Save()
    {
        InputMap player = new();
        foreach (InputActionDefinition action in actions.Map.Actions)
        {
            if (IsChanged(action.Id))
            {
                player.Actions.Add(new InputActionDefinition { Id = action.Id, Bindings = Copy(action.Bindings) });
            }
        }

        try
        {
            Write(player);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return $"The key bindings could not be saved: {exception.Message}";
        }
    }

    private static InputMap Copy(InputMap map)
    {
        InputMap copy = new() { Contexts = map.Contexts, World = map.World };
        foreach (InputActionDefinition action in map.Actions)
        {
            copy.Actions.Add(new InputActionDefinition { Id = action.Id, Bindings = Copy(action.Bindings) });
        }

        return copy;
    }

    private static List<InputBinding> Copy(List<InputBinding> bindings) => [.. bindings.Select(static binding => binding.Copy())];

    private static bool AreSame(List<InputBinding> first, List<InputBinding> second)
    {
        if (first.Count != second.Count)
        {
            return false;
        }

        for (int index = 0; index < first.Count; index++)
        {
            if (!first[index].IsSameAs(second[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The player's map, or null when there is no file or it can't be read (said in <paramref name="problems"/>).</summary>
    private InputMap? Read(List<string> problems)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            string json = File.ReadAllText(path);
            JsonNode? node = JsonNode.Parse(json);
            JsonObject file = node?.AsObject() ?? throw new InvalidDataException("The file is empty.");
            return (InputMap)types.ReadAsset(path, file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException
                                              or InvalidOperationException or InvalidCastException)
        {
            problems.Add($"The key bindings in {path} could not be read, so the game's are used: {exception.Message}");
            return null;
        }
    }

    private void Write(InputMap player)
    {
        if (player.Actions.Count == 0)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return;
        }

        string? folder = System.IO.Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        byte[] json = types.WriteAsset(player, schema: null);
        File.WriteAllBytes(path, json);
    }
}
