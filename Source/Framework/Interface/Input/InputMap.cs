using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Interface.Input;

/// <summary>
/// What the player can mean and how: the actions with their bindings, the contexts that say which actions are read in a situation,
/// and the world, the context read outside every other (none: every action is). A project's map is an <c>.slinput</c> file:
/// <c>{ "actions": [ { "id": "Input.Move", "bindings": [ { "key": "W", "value": [0, 1] }, { "stick": "Left" } ] }, { "id": "Input.Skip",
/// "hold": 0.6, "bindings": [ { "key": "Space" }, { "gamepad": "South" } ] } ], "contexts": [ { "id": "Input.Context.World",
/// "actions": [ "Input.Move" ] } ], "world": "Input.Context.World" }</c>; a binding names a <c>key</c>, a mouse <c>button</c>,
/// <c>mouseMovement</c>, <c>scroll</c>, a <c>gamepad</c> button, an <c>axis</c> or a <c>stick</c>. The player's bindings are a map of
/// the same kind holding only actions.
/// </summary>
public sealed class InputMap
{
    public const string Extension = ".slinput";

    private static readonly JsonDocumentOptions Options = CreateOptions();

    public readonly List<ActionBindings> Actions;
    public readonly List<InputContext> Contexts;
    public Tag World;

    public InputMap()
    {
        Actions = new List<ActionBindings>();
        Contexts = new List<InputContext>();
    }

    /// <summary>
    /// The map a file's text holds, its tags declared; what it can't read is told in <paramref name="problems"/> and left out, and a
    /// text that is not JSON gives an empty map.
    /// </summary>
    public static InputMap Read(string json, string path, TagRegistry tags, List<string> problems)
    {
        InputMap map = new InputMap();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, Options);
        }
        catch (JsonException exception)
        {
            problems.Add(path + " is not valid JSON, so it was not read: " + exception.Message);
            return map;
        }

        try
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                problems.Add(path + " is not an object, so it was not read.");
                return map;
            }

            JsonElement actions;
            if (root.TryGetProperty("actions"u8, out actions) && actions.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement action in actions.EnumerateArray())
                {
                    map.ReadAction(action, path, tags, problems);
                }
            }

            JsonElement contexts;
            if (root.TryGetProperty("contexts"u8, out contexts) && contexts.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement context in contexts.EnumerateArray())
                {
                    map.ReadContext(context, path, tags, problems);
                }
            }

            JsonElement world;
            if (root.TryGetProperty("world"u8, out world) && world.ValueKind == JsonValueKind.String)
            {
                map.World = tags.Declare(world.GetString()!);
            }
        }
        finally
        {
            document.Dispose();
        }

        return map;
    }

    /// <summary>The map as a file writes it; a binding's value is written only where it is not the one its kind takes by default.</summary>
    public string Write(TagRegistry tags)
    {
        JsonWriterOptions options = new JsonWriterOptions();
        options.Indented = true;
        MemoryStream stream = new MemoryStream();
        Utf8JsonWriter writer = new Utf8JsonWriter(stream, options);
        writer.WriteStartObject();
        writer.WriteStartArray("actions"u8);
        for (int i = 0; i < Actions.Count; i++)
        {
            WriteAction(writer, Actions[i], tags);
        }

        writer.WriteEndArray();
        if (Contexts.Count > 0)
        {
            writer.WriteStartArray("contexts"u8);
            for (int i = 0; i < Contexts.Count; i++)
            {
                InputContext context = Contexts[i];
                writer.WriteStartObject();
                writer.WriteString("id"u8, tags.GetName(context.Context));
                writer.WriteStartArray("actions"u8);
                for (int j = 0; j < context.Actions.Count; j++)
                {
                    writer.WriteStringValue(tags.GetName(context.Actions[j]));
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        if (!World.IsNone)
        {
            writer.WriteString("world"u8, tags.GetName(World));
        }

        writer.WriteEndObject();
        writer.Flush();
        writer.Dispose();
        byte[] bytes = stream.ToArray();
        return Encoding.UTF8.GetString(bytes);
    }

    public ActionBindings? FindAction(Tag action)
    {
        for (int i = 0; i < Actions.Count; i++)
        {
            if (Actions[i].Action == action)
            {
                return Actions[i];
            }
        }

        return null;
    }

    public InputContext? FindContext(Tag context)
    {
        for (int i = 0; i < Contexts.Count; i++)
        {
            if (Contexts[i].Context == context)
            {
                return Contexts[i];
            }
        }

        return null;
    }

    /// <summary>Whether a context reads both actions; any two are, outside the contexts, when the map names no world.</summary>
    public bool AreReadTogether(Tag first, Tag second)
    {
        if (World.IsNone)
        {
            return true;
        }

        for (int i = 0; i < Contexts.Count; i++)
        {
            List<Tag> actions = Contexts[i].Actions;
            if (actions.Contains(first) && actions.Contains(second))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Another action the same key, button or axis drives where this one is read too, so binding it here would drive both; none when
    /// there is no such action, or for the mouse's movement, its wheel and the sticks, which never clash.
    /// </summary>
    public Tag FindClash(Tag action, in InputBinding input)
    {
        if (!input.IsPressable)
        {
            return Tag.None;
        }

        for (int i = 0; i < Actions.Count; i++)
        {
            ActionBindings other = Actions[i];
            if (other.Action == action || !Drives(other, in input))
            {
                continue;
            }

            if (AreReadTogether(action, other.Action))
            {
                return other.Action;
            }
        }

        return Tag.None;
    }

    /// <summary>A map whose actions and contexts change apart from this one's.</summary>
    public InputMap Copy()
    {
        InputMap copy = new InputMap();
        for (int i = 0; i < Actions.Count; i++)
        {
            copy.Actions.Add(Actions[i].Copy());
        }

        for (int i = 0; i < Contexts.Count; i++)
        {
            copy.Contexts.Add(Contexts[i].Copy());
        }

        copy.World = World;
        return copy;
    }

    private static bool Drives(ActionBindings action, in InputBinding input)
    {
        List<InputBinding> bindings = action.Bindings;
        for (int i = 0; i < bindings.Count; i++)
        {
            if (bindings[i].SharesInput(in input))
            {
                return true;
            }
        }

        return false;
    }

    private void ReadAction(JsonElement data, string path, TagRegistry tags, List<string> problems)
    {
        JsonElement id;
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("id"u8, out id) || id.ValueKind != JsonValueKind.String)
        {
            problems.Add(path + ": an action has no id, so it was left out.");
            return;
        }

        string name = id.GetString()!;
        Tag action = tags.Declare(name);
        if (FindAction(action) is not null)
        {
            problems.Add(path + ": " + name + " is bound twice; the second was left out.");
            return;
        }

        float hold = 0;
        JsonElement holdValue;
        if (data.TryGetProperty("hold"u8, out holdValue) && holdValue.ValueKind == JsonValueKind.Number)
        {
            hold = Math.Max(holdValue.GetSingle(), 0);
        }

        ActionBindings read = new ActionBindings(action, hold);
        JsonElement bindings;
        if (data.TryGetProperty("bindings"u8, out bindings) && bindings.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement binding in bindings.EnumerateArray())
            {
                InputBinding parsed;
                string? problem = ReadBinding(binding, out parsed);
                if (problem is not null)
                {
                    problems.Add(path + ": a binding of " + name + " " + problem + ", so it was left out.");
                    continue;
                }

                read.Bindings.Add(parsed);
            }
        }

        Actions.Add(read);
    }

    private void ReadContext(JsonElement data, string path, TagRegistry tags, List<string> problems)
    {
        JsonElement id;
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("id"u8, out id) || id.ValueKind != JsonValueKind.String)
        {
            problems.Add(path + ": a context has no id, so it was left out.");
            return;
        }

        string name = id.GetString()!;
        InputContext context = new InputContext(tags.Declare(name));
        JsonElement actions;
        if (data.TryGetProperty("actions"u8, out actions) && actions.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement action in actions.EnumerateArray())
            {
                if (action.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                string actionName = action.GetString()!;
                Tag tag = tags.Declare(actionName);
                if (FindAction(tag) is null)
                {
                    problems.Add(path + ": " + name + " reads " + actionName + ", which the map does not bind, so it was left out.");
                    continue;
                }

                context.Actions.Add(tag);
            }
        }

        Contexts.Add(context);
    }

    /// <summary>The binding an object names; a problem, said to follow "a binding of Input.Use", when it names none it knows.</summary>
    private static string? ReadBinding(JsonElement data, out InputBinding binding)
    {
        binding = InputBinding.None;
        if (data.ValueKind != JsonValueKind.Object)
        {
            return "is not an object";
        }

        BindingKindType kind = BindingKindType.None;
        int code = 0;
        JsonElement part;
        if (data.TryGetProperty("key"u8, out part))
        {
            Key key;
            if (part.ValueKind != JsonValueKind.String || !InputNames.TryParseKey(part.GetString()!, out key))
            {
                return "names '" + Describe(part) + "', which is not a key";
            }

            kind = BindingKindType.Key;
            code = (int)key;
        }
        else if (data.TryGetProperty("button"u8, out part))
        {
            MouseButton button;
            if (part.ValueKind != JsonValueKind.String || !InputNames.TryParseMouseButton(part.GetString()!, out button))
            {
                return "names '" + Describe(part) + "', which is not a mouse button";
            }

            kind = BindingKindType.MouseButton;
            code = (int)button;
        }
        else if (data.TryGetProperty("gamepad"u8, out part))
        {
            GamepadButton button;
            if (part.ValueKind != JsonValueKind.String || !InputNames.TryParseGamepadButton(part.GetString()!, out button))
            {
                return "names '" + Describe(part) + "', which is not a gamepad's button";
            }

            kind = BindingKindType.GamepadButton;
            code = (int)button;
        }
        else if (data.TryGetProperty("axis"u8, out part))
        {
            GamepadAxis axis;
            if (part.ValueKind != JsonValueKind.String || !InputNames.TryParseGamepadAxis(part.GetString()!, out axis))
            {
                return "names '" + Describe(part) + "', which is not a gamepad's axis";
            }

            kind = BindingKindType.GamepadAxis;
            code = (int)axis;
        }
        else if (data.TryGetProperty("stick"u8, out part))
        {
            GamepadStickType stick;
            if (part.ValueKind != JsonValueKind.String || !InputNames.TryParseGamepadStick(part.GetString()!, out stick))
            {
                return "names '" + Describe(part) + "', which is not a stick (Left or Right)";
            }

            kind = BindingKindType.GamepadStick;
            code = (int)stick;
        }
        else if (data.TryGetProperty("mouseMovement"u8, out part) && part.ValueKind == JsonValueKind.True)
        {
            kind = BindingKindType.MouseMovement;
        }
        else if (data.TryGetProperty("scroll"u8, out part) && part.ValueKind == JsonValueKind.True)
        {
            kind = BindingKindType.Scroll;
        }
        else
        {
            return "names no key, button, axis or stick";
        }

        Vector2 value = InputBinding.GetDefaultValue(kind);
        JsonElement read;
        if (data.TryGetProperty("value"u8, out read))
        {
            if (read.ValueKind != JsonValueKind.Array || read.GetArrayLength() != 2)
            {
                return "has a value that is not two numbers";
            }

            JsonElement x = read[0];
            JsonElement y = read[1];
            if (x.ValueKind != JsonValueKind.Number || y.ValueKind != JsonValueKind.Number)
            {
                return "has a value that is not two numbers";
            }

            value = new Vector2(x.GetSingle(), y.GetSingle());
        }

        binding = new InputBinding(kind, code, value);
        return null;
    }

    private static string Describe(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.String)
        {
            return value.GetString()!;
        }

        return value.GetRawText();
    }

    private static void WriteAction(Utf8JsonWriter writer, ActionBindings action, TagRegistry tags)
    {
        writer.WriteStartObject();
        writer.WriteString("id"u8, tags.GetName(action.Action));
        if (action.Hold > 0)
        {
            writer.WriteNumber("hold"u8, action.Hold);
        }

        writer.WriteStartArray("bindings"u8);
        for (int i = 0; i < action.Bindings.Count; i++)
        {
            WriteBinding(writer, action.Bindings[i]);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteBinding(Utf8JsonWriter writer, in InputBinding binding)
    {
        writer.WriteStartObject();
        switch (binding.Kind)
        {
            case BindingKindType.Key:
                writer.WriteString("key"u8, InputNames.GetName((Key)binding.Code));
                break;
            case BindingKindType.MouseButton:
                writer.WriteString("button"u8, InputNames.GetName((MouseButton)binding.Code));
                break;
            case BindingKindType.MouseMovement:
                writer.WriteBoolean("mouseMovement"u8, true);
                break;
            case BindingKindType.Scroll:
                writer.WriteBoolean("scroll"u8, true);
                break;
            case BindingKindType.GamepadButton:
                writer.WriteString("gamepad"u8, InputNames.GetName((GamepadButton)binding.Code));
                break;
            case BindingKindType.GamepadAxis:
                writer.WriteString("axis"u8, InputNames.GetName((GamepadAxis)binding.Code));
                break;
            case BindingKindType.GamepadStick:
                writer.WriteString("stick"u8, InputNames.GetName((GamepadStickType)binding.Code));
                break;
        }

        Vector2 standard = InputBinding.GetDefaultValue(binding.Kind);
        if (binding.Value != standard)
        {
            writer.WriteStartArray("value"u8);
            writer.WriteNumberValue(binding.Value.X);
            writer.WriteNumberValue(binding.Value.Y);
            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    private static JsonDocumentOptions CreateOptions()
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.AllowTrailingCommas = true;
        options.CommentHandling = JsonCommentHandling.Skip;
        return options;
    }
}
