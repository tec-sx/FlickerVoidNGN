using System;
using System.Collections.Generic;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Resources;

namespace Straylight.Framework.Texts;

/// <summary>
/// Turns keyed texts into the chosen language, the <c>loc.Culture</c> variable. A text in its written language needs no table; string
/// tables give the others, several tables of one culture adding up. A key no table has shows its text as written.
/// </summary>
public sealed class TextManager
{
    public const string CultureVariable = "loc.Culture";
    public const string Extension = ".slstrings";

    private readonly ResourceManager? _resources;
    private readonly ConfigVariable _culture;
    private readonly Dictionary<string, Dictionary<string, string>> _tables = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _declared = new Dictionary<string, string>(StringComparer.Ordinal);
    private Dictionary<string, string>? _current;

    /// <summary>The table of the language alone, such as pl for pl-PL, asked for what the culture's own table lacks.</summary>
    private Dictionary<string, string>? _wider;

    public TextManager(ResourceManager? resources, ConfigurationManager configuration)
    {
        _resources = resources;
        ConfigVariable? existing = configuration.FindVariable(CultureVariable);
        if (existing == null)
        {
            existing = ConfigVariable.CreateText(CultureVariable, "The language texts are shown in, such as en or pl", "en");
            configuration.Add(existing);
        }

        _culture = existing;
        _culture.Changed += OnCultureChanged;
        Choose();
    }

    /// <summary>Raised when the language changes, outside any frame's work; views build their texts again.</summary>
    public event Action? CultureChanged;

    public string Culture
    {
        get
        {
            return _culture.Text;
        }
    }

    public string Get(in LocalizedText text)
    {
        return FindTranslated(text.Key) ?? text.Text;
    }

    /// <summary>A text declared in code, by its key; the key itself when nothing has it.</summary>
    public string Get(string key)
    {
        string? translated = FindTranslated(key);
        if (translated is not null)
        {
            return translated;
        }

        string? written;
        if (_declared.TryGetValue(key, out written))
        {
            return written;
        }

        return key;
    }

    /// <summary>A text that lives in code, such as an interface's fixed labels.</summary>
    public void Declare(in LocalizedText text)
    {
        _declared[text.Key] = text.Text;
    }

    /// <summary>Every <c>.slstrings</c> table in the folder.</summary>
    public void LoadTables(string folder)
    {
        if (_resources == null)
        {
            throw new InvalidOperationException("This text manager was made without a resource manager.");
        }

        string[] files = _resources.List(folder, "*" + Extension);
        for (int i = 0; i < files.Length; i++)
        {
            string json = _resources.ReadText(files[i]);
            try
            {
                StringTable table = StringTable.Read(json);
                Add(table);
            }
            catch (Exception exception)
            {
                throw new ResourceException(files[i], files[i] + ": " + exception.Message, exception);
            }
        }
    }

    /// <summary>The cultures the tables give, as a list of languages offers them; the written language needs none.</summary>
    public string[] GetCultures()
    {
        string[] cultures = new string[_tables.Count];
        _tables.Keys.CopyTo(cultures, 0);
        Array.Sort(cultures, StringComparer.Ordinal);
        return cultures;
    }

    public void Add(StringTable table)
    {
        Dictionary<string, string>? texts;
        if (!_tables.TryGetValue(table.Culture, out texts))
        {
            texts = new Dictionary<string, string>(StringComparer.Ordinal);
            _tables.Add(table.Culture, texts);
        }

        foreach (KeyValuePair<string, string> entry in table.Entries)
        {
            texts[entry.Key] = entry.Value;
        }

        Choose();
    }

    private void OnCultureChanged(ConfigVariable variable)
    {
        Choose();
        CultureChanged?.Invoke();
    }

    private void Choose()
    {
        string culture = _culture.Text;
        _tables.TryGetValue(culture, out _current);
        _wider = null;
        int dash = culture.IndexOf('-');
        if (dash > 0)
        {
            _tables.TryGetValue(culture.Substring(0, dash), out _wider);
        }
    }

    private string? FindTranslated(string key)
    {
        string? translated;
        if (_current is not null && _current.TryGetValue(key, out translated))
        {
            return translated;
        }

        if (_wider is not null && _wider.TryGetValue(key, out translated))
        {
            return translated;
        }

        return null;
    }
}
