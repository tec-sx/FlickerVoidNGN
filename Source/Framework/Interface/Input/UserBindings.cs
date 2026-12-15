using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Interface.Input;

/// <summary>
/// The player's bindings: the actions the player bound apart from the project's map, kept as a map of only those actions in the
/// player's file (a path for the Resource Manager, in a writable folder of the player's) and read over the project's. Binding or
/// putting back changes the actions at once; <see cref="Save"/> once the player is done, such as when a bindings screen closes.
/// </summary>
public sealed class UserBindings
{
    /// <summary>The player's file, beside their settings; null keeps the bindings only while the game runs.</summary>
    public readonly string? Path;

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
    /// the game added after the player bound the action. Nothing changes for an action the map lacks.
    /// </summary>
    public void Bind(Tag action, Vector2 way, in InputBinding input)
    {
        InputMap map = _manager.Map.Copy();
        ActionBindings? bound = map.FindAction(action);
        if (bound is null || input.IsNone)
        {
            return;
        }

        InputBinding made = new InputBinding(input.Kind, input.Code, way);
        List<InputBinding> bindings = bound.Bindings;
        for (int i = 0; i < bindings.Count; i++)
        {
            InputBinding binding = bindings[i];
            if (binding.IsPressable && binding.Device == input.Device && binding.Value == way)
            {
                bindings[i] = made;
                _manager.Apply(map);
                return;
            }
        }

        bindings.Add(made);
        _manager.Apply(map);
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

    /// <summary>Writes the actions bound apart from the project's to the player's file, or deletes it when none are; why it could not, or null.</summary>
    public string? Save()
    {
        if (Path is null)
        {
            return "The key bindings have no file to be kept in, so they last until the game ends.";
        }

        InputMap player = new InputMap();
        List<ActionBindings> actions = _manager.Map.Actions;
        for (int i = 0; i < actions.Count; i++)
        {
            if (IsChanged(actions[i].Action))
            {
                player.Actions.Add(actions[i].Copy());
            }
        }

        try
        {
            if (player.Actions.Count == 0)
            {
                if (_resources.Exists(Path))
                {
                    _resources.Delete(Path);
                }

                return null;
            }

            string json = player.Write(_tags);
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

        InputMap player = InputMap.Read(json, Path, _tags, problems);
        for (int i = 0; i < player.Actions.Count; i++)
        {
            ActionBindings bound = player.Actions[i];
            ActionBindings? action = map.FindAction(bound.Action);
            if (action is null)
            {
                problems.Add(Path + ": " + _tags.GetName(bound.Action) + " is not an action of the game's map, so its bindings were left out.");
                continue;
            }

            action.Bindings.Clear();
            action.Bindings.AddRange(bound.Bindings);
        }

        return map;
    }
}
