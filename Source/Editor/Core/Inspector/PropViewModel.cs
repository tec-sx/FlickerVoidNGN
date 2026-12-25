using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Props;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;
using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Files;

namespace Straylight.Editor.Core.Inspector;

/// <summary>A prop: its file, its variant from those the file has, how worn, still or loose, lit where it has a light, and whole or broken.</summary>
public sealed class PropViewModel : ObservableObject
{
    private const string Plain = "Plain";
    private const string FromFile = "As its file says";
    private const string BodyKey = "body";
    private const string OnKey = "on";
    private const string BrokenKey = "broken";
    private const string VariantKey = "variant";

    private static readonly string[] _bodyWords = new string[] { "still", "loose" };
    private static readonly string[] _bodyNames = new string[] { FromFile, "Still", "Loose" };

    private readonly EditorScene _scene;
    private readonly SceneEntity _entity;
    private readonly PropFile? _file;
    private readonly List<string> _variants = new List<string>();

    private PropViewModel(EditorScene scene, SceneEntity entity, IReadOnlyList<FieldViewModel> rows)
    {
        _scene = scene;
        _entity = entity;
        Rows = rows;
        PropsExtension? extension;
        string path = ReadText("file");
        if (scene.Game.Modules.TryGet(out extension) && path.Length > 0)
        {
            _file = extension!.Library.Find(path);
        }

        _variants.Add(Plain);
        for (int i = 0; _file is not null && i < _file.Variants.Length; i++)
        {
            _variants.Add(_file.Variants[i].Name);
        }
    }

    /// <summary>The file and the wear.</summary>
    public IReadOnlyList<FieldViewModel> Rows { get; }

    public IReadOnlyList<string> Variants
    {
        get { return _variants; }
    }

    public bool HasVariants
    {
        get { return _variants.Count > 1; }
    }

    public string Variant
    {
        get
        {
            string name = ReadText(VariantKey);
            if (name.Length == 0)
            {
                return Plain;
            }

            return name;
        }

        set
        {
            if (value is null || value == Variant)
            {
                return;
            }

            JsonNode? written = null;
            if (value != Plain)
            {
                written = JsonValue.Create(value);
            }

            Write(VariantKey, written);
        }
    }

    public IReadOnlyList<string> Bodies
    {
        get { return _bodyNames; }
    }

    public string Body
    {
        get
        {
            int index = Array.IndexOf(_bodyWords, ReadText(BodyKey));
            return _bodyNames[index + 1];
        }

        set
        {
            int index = Array.IndexOf(_bodyNames, value);
            if (index < 0 || value == Body)
            {
                return;
            }

            JsonNode? written = null;
            if (index > 0)
            {
                written = JsonValue.Create(_bodyWords[index - 1]);
            }

            Write(BodyKey, written);
        }
    }

    public bool HasLight
    {
        get { return FindLight() >= 0; }
    }

    public bool IsOn
    {
        get
        {
            int light = FindLight();
            bool shines = light >= 0 && _file!.Helpers[light].IsOn;
            return ReadSwitch(OnKey, shines);
        }

        set
        {
            if (value != IsOn)
            {
                Write(OnKey, JsonValue.Create(value));
            }
        }
    }

    /// <summary>Whether its file says what it breaks into.</summary>
    public bool CanBreak
    {
        get { return _file is not null && _file.Break is not null; }
    }

    public bool IsBroken
    {
        get { return ReadSwitch(BrokenKey, false); }
        set
        {
            if (value == IsBroken)
            {
                return;
            }

            JsonNode? written = null;
            if (value)
            {
                written = JsonValue.Create(true);
            }

            Write(BrokenKey, written);
        }
    }

    public string Summary
    {
        get
        {
            string summary = System.IO.Path.GetFileNameWithoutExtension(ReadText("file"));
            if (Variant != Plain)
            {
                summary += ", " + Variant;
            }

            if (IsBroken)
            {
                summary += ", broken";
            }

            return summary;
        }
    }

    internal static PropViewModel Create(EditorScene scene, SceneEntity entity, Dictionary<string, FieldViewModel> fields)
    {
        List<FieldViewModel> rows = new List<FieldViewModel>();
        FieldViewModel? field;
        if (fields.TryGetValue("file", out field))
        {
            rows.Add(field);
        }

        if (fields.TryGetValue("wear", out field))
        {
            rows.Add(field);
        }

        return new PropViewModel(scene, entity, rows);
    }

    /// <summary>Reads the row again after an edit or an undo.</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(Variant));
        OnPropertyChanged(nameof(Body));
        OnPropertyChanged(nameof(IsOn));
        OnPropertyChanged(nameof(IsBroken));
        OnPropertyChanged(nameof(Summary));
    }

    private int FindLight()
    {
        for (int i = 0; _file is not null && i < _file.Helpers.Length; i++)
        {
            if (_file.Helpers[i].Type == PropHelperType.Light)
            {
                return i;
            }
        }

        return -1;
    }

    private string ReadText(string key)
    {
        JsonObject? row = _entity.Entry[PropTools.RowKind] as JsonObject;
        JsonNode? value = null;
        if (row is not null)
        {
            value = row[key];
        }

        if (value is null)
        {
            return string.Empty;
        }

        return value.GetValue<string>();
    }

    private bool ReadSwitch(string key, bool fallback)
    {
        JsonObject? row = _entity.Entry[PropTools.RowKind] as JsonObject;
        JsonNode? value = null;
        if (row is not null)
        {
            value = row[key];
        }

        if (value is null)
        {
            return fallback;
        }

        return value.GetValue<bool>();
    }

    // Null takes the key out, so that the file decides.
    private void Write(string key, JsonNode? value)
    {
        JsonObject? row = _entity.Entry[PropTools.RowKind] as JsonObject;
        if (row is null)
        {
            return;
        }

        JsonObject changed = (JsonObject)row.DeepClone();
        changed.Remove(key);
        if (value is not null)
        {
            changed[key] = value;
        }

        _scene.SetComponent(_entity, PropTools.RowKind, changed);
        Refresh();
    }
}
