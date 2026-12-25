using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Scenes;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Acts;

/// <summary>What the version shown needs of where everybody stands, as a list of rules whose kinds are the act's own.</summary>
internal sealed class ActNeedsRoot : IJsonRoot
{
    public const string Key = "needs";

    private readonly ActEditorViewModel _editor;
    private readonly IReadOnlyDictionary<string, RuleForm> _forms;

    public ActNeedsRoot(ActEditorViewModel editor, IReadOnlyDictionary<string, RuleForm> forms, RuleTypes? rules)
    {
        _editor = editor;
        _forms = forms;
        Rules = rules;
    }

    /// <summary>The game's, whose tags a field that names one offers.</summary>
    public RuleTypes? Rules { get; }

    public EditorScene? Scene
    {
        get { return null; }
    }

    public JsonNode? Read()
    {
        JsonObject whole = new JsonObject();
        whole[Key] = _editor.ReadNeeds();
        return whole;
    }

    public void Write(JsonNode? value)
    {
        JsonArray? needs = value?[Key] as JsonArray;
        _editor.WriteNeeds(needs);
    }

    public IReadOnlyDictionary<string, RuleForm>? GetForms(string key)
    {
        return key == Key ? _forms : null;
    }

    public bool TryGetChoices(string key, out string[] words)
    {
        words = Array.Empty<string>();
        return false;
    }

    public bool TryGetFiles(string key, out string[] extensions)
    {
        extensions = Array.Empty<string>();
        return false;
    }

    public bool NamesEntity(string? rule, string key)
    {
        return false;
    }

    public bool NamesTag(string key)
    {
        return false;
    }

    public bool TryGetRange(string key, out double minimum, out double maximum)
    {
        minimum = double.NegativeInfinity;
        maximum = double.PositiveInfinity;
        return false;
    }
}
