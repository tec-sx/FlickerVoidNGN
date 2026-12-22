using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Interface.Input;

/// <summary>
/// The player's bindings: what the player bound in place of the project's bindings, or beside them, kept in the player's file (a path
/// for the Resource Manager, in a writable folder of the player's) and laid over the project's map, so what the project binds later
/// reaches the player too: <c>{ "changes": [ { "action": "Input.Use", "was": { "key": "E" }, "is": { "key": "F" } } ] }</c>, with no
/// <c>was</c> for one beside them. Binding or putting back changes the actions at once; <see cref="Save"/> once the player is done.
/// </summary>
public sealed class UserBindings
{
    /// <summary>The player's file, beside their settings; null keeps the bindings only while the game runs.</summary>
    public readonly string? Path;

    /// <summary>Ways nearer to each other than this are one way.</summary>
    private const float WayTolerance = 0.01f;

    private readonly ActionManager _manager;
    private readonly TagRegistry _tags;
    private readonly ResourceManager _resources;
    private InputMap _project;

    internal UserBindings(ActionManager manager, TagRegistry tags, ResourceManager resources, string? path)
    {
        _manager = manager;
        _tags = tags;
        _resources = resources;
        Path = path;
        _project = new InputMap();
    }

    /// <summary>The project's map, as the game gave it.</summary>
    public InputMap Project
    {
        get
        {
            return _project;
        }
    }

    /// <summary>
    /// Binds the input to the action's way: the first of its keys or buttons on the same device (the keyboard with the mouse, or a
    /// gamepad) whose value is the way (up for moving, one across for a plain press), or a new binding when it has none, such as a way
    /// the game added after the player bound the action. A stick, the wheel or the mouse's movement takes the place of the action's
    /// own of that kind with its value. Nothing changes for an action the map lacks.
    /// </summary>
    public void Bind(Tag action, Vector2 way, in InputBinding input)
    {
        InputMap map = _manager.Map.Copy();
        ActionBindings? bound = map.FindAction(action);
        if (bound is null || input.IsNone)
        {
            return;
        }

        List<InputBinding> bindings = bound.Bindings;
        int found = FindReplaced(bindings, way, in input);
        if (found < 0)
        {
            bindings.Add(new InputBinding(input.Kind, input.Code, way, input.Travel));
        }
        else
        {
            bindings[found] = new InputBinding(input.Kind, input.Code, bindings[found].Value, input.Travel);
        }

        _manager.Apply(map);
    }

    /// <summary>Whether the input can drive the action: a key, a button or an axis any action, the rest one that has a binding of that kind.</summary>
    public bool CanBind(Tag action, in InputBinding input)
    {
        ActionBindings? bound = _manager.Map.FindAction(action);
        if (bound is null)
        {
            return false;
        }

        return input.IsPressable || FindReplaced(bound.Bindings, Vector2.Zero, in input) >= 0;
    }

    /// <summary>Puts the action's bindings back to the project's.</summary>
    public void Reset(Tag action)
    {
        ActionBindings? project = _project.FindAction(action);
        if (project is null)
        {
            return;
        }

        InputMap map = _manager.Map.Copy();
        ActionBindings? current = map.FindAction(action);
        if (current is null)
        {
            return;
        }

        current.Bindings.Clear();
        current.Bindings.AddRange(project.Bindings);
        _manager.Apply(map);
    }

    /// <summary>Whether the action's bindings differ from the project's.</summary>
    public bool IsChanged(Tag action)
    {
        ActionBindings? project = _project.FindAction(action);
        ActionBindings? current = _manager.Map.FindAction(action);
        if (project is null || current is null)
        {
            return false;
        }

        return !project.IsBoundAs(current);
    }

    /// <summary>Another action the input drives where this one is read too, in the bindings as they are now; none when there is none.</summary>
    public Tag FindClash(Tag action, in InputBinding input)
    {
        return _manager.Map.FindClash(action, in input);
    }

    /// <summary>Writes what the player bound apart from the project's map to the player's file, or deletes it when that is nothing; why it could not, or null.</summary>
    public string? Save()
    {
        if (Path is null)
        {
            return "The key bindings have no file to be kept in, so they last until the game ends.";
        }

        string? json = Write();
        try
        {
            if (json is null)
            {
                if (_resources.Exists(Path))
                {
                    _resources.Delete(Path);
                }

                return null;
            }

            _resources.WriteText(Path, json);
            return null;
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ResourceException || exception is InvalidOperationException)
        {
            return "The key bindings could not be saved to " + Path + ": " + exception.Message;
        }
    }

    /// <summary>Keeps the project's map and makes the one read: a copy with the player's bindings in place, telling what it left out.</summary>
    internal InputMap Load(InputMap project, List<string> problems)
    {
        _project = project;
        InputMap map = project.Copy();
        if (Path is null || !_resources.Exists(Path))
        {
            return map;
        }

        string json;
        try
        {
            json = _resources.ReadText(Path);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ResourceException)
        {
            problems.Add("The key bindings in " + Path + " could not be read, so the game's are used: " + exception.Message);
            return map;
        }

        JsonDocument? document = InputMap.Parse(json, Path, problems);
        if (document is null)
        {
            return map;
        }

        FieldReader file = FieldReader.ForFile(document.RootElement, Path, problems);
        JsonElement list;
        if (file.TryGetList("changes"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader fields = file.Over(item, Path + ": a change");
                LoadChange(in fields, map);
            }
        }

        file.TellUnread();
        document.Dispose();
        return map;
    }

    /// <summary>Puts one change in place: over the binding it was made to, over another of the same way when the project has that one no more, or beside them.</summary>
    private void LoadChange(in FieldReader fields, InputMap map)
    {
        if (!fields.IsObject)
        {
            return;
        }

        Tag tag = fields.Tag("action"u8, _tags);
        ActionBindings? action = map.FindAction(tag);
        if (action is null)
        {
            fields.Tell("action"u8, "is '" + _tags.GetName(tag) + "', which is not an action of the game's map, so the change is left out.");
            return;
        }

        FieldReader made = fields.Inside("is"u8);
        InputBinding binding = InputMap.ReadBinding(in made);
        if (binding.IsNone)
        {
            return;
        }

        int found = -1;
        JsonElement given;
        if (fields.TryGet("was"u8, out given))
        {
            FieldReader before = fields.Inside("was"u8);
            InputBinding was = InputMap.ReadBinding(in before);
            found = action.Bindings.IndexOf(was);
            if (found < 0)
            {
                found = FindReplaced(action.Bindings, binding.Value, in binding);
            }
        }

        if (found < 0)
        {
            action.Bindings.Add(binding);
            return;
        }

        action.Bindings[found] = binding;
    }

    /// <summary>The binding the input takes the place of: the first on its device with the way, or of its kind for what is never pressed; -1 for none.</summary>
    private static int FindReplaced(List<InputBinding> bindings, Vector2 way, in InputBinding input)
    {
        for (int i = 0; i < bindings.Count; i++)
        {
            InputBinding binding = bindings[i];
            if (!input.IsPressable)
            {
                if (binding.Kind == input.Kind)
                {
                    return i;
                }

                continue;
            }

            if (binding.IsPressable && binding.Device == input.Device && Vector2.Distance(binding.Value, way) < WayTolerance)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// The changes as the file writes them; null with none. A binding stays where the project's it took the place of was, and those
    /// beside them come after, so the two lists side by side tell which was made to which.
    /// </summary>
    private string? Write()
    {
        JsonWriterOptions options = new JsonWriterOptions();
        options.Indented = true;
        MemoryStream stream = new MemoryStream();
        Utf8JsonWriter writer = new Utf8JsonWriter(stream, options);
        writer.WriteStartObject();
        writer.WriteStartArray("changes"u8);
        bool any = false;
        List<ActionBindings> actions = _manager.Map.Actions;
        for (int i = 0; i < actions.Count; i++)
        {
            List<InputBinding> bindings = actions[i].Bindings;
            ActionBindings? project = _project.FindAction(actions[i].Action);
            for (int b = 0; b < bindings.Count; b++)
            {
                bool replaces = project is not null && b < project.Bindings.Count;
                if (replaces && project!.Bindings[b] == bindings[b])
                {
                    continue;
                }

                any = true;
                writer.WriteStartObject();
                writer.WriteString("action"u8, _tags.GetName(actions[i].Action));
                if (replaces)
                {
                    writer.WritePropertyName("was"u8);
                    InputMap.WriteBinding(writer, project!.Bindings[b]);
                }

                writer.WritePropertyName("is"u8);
                InputMap.WriteBinding(writer, bindings[b]);
                writer.WriteEndObject();
            }
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Dispose();
        if (!any)
        {
            return null;
        }

        byte[] bytes = stream.ToArray();
        return Encoding.UTF8.GetString(bytes);
    }
}
