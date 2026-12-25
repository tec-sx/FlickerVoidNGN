using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Services.Configuration;

/// <summary>
/// Holds every variable and command by name, runs console lines, and reads and writes settings: the game's, then the player's over
/// them, then what the run was given (<see cref="SetForRun"/>). It works on text, never on files; the files themselves go through the
/// Resource Manager. A value given for a variable not declared yet waits until its owner declares it.
/// </summary>
public sealed class ConfigurationManager
{
    private readonly LogCategory _log;
    private readonly List<ConfigVariable> _variables;
    private readonly List<ConfigCommand> _commands;
    private readonly Dictionary<string, ConfigVariable> _variablesByName;
    private readonly Dictionary<string, ConfigCommand> _commandsByName;
    private readonly Dictionary<string, string> _waitingGame;
    private readonly Dictionary<string, string> _waitingPlayer;
    private readonly Dictionary<string, string> _waitingRun;
    private readonly Dictionary<string, string> _gameTexts;
    private readonly List<string> _oldNames = new List<string>();
    private readonly List<string> _oldTexts = new List<string>();
    private readonly List<ConfigVariable> _renamed = new List<ConfigVariable>();
    private readonly List<string> _renamedTexts = new List<string>();
    private readonly MainThread _thread = MainThread.Here();

    public ConfigurationManager(LogCategory log)
    {
        _log = log;
        _variables = new List<ConfigVariable>();
        _commands = new List<ConfigCommand>();
        _variablesByName = new Dictionary<string, ConfigVariable>(StringComparer.OrdinalIgnoreCase);
        _commandsByName = new Dictionary<string, ConfigCommand>(StringComparer.OrdinalIgnoreCase);
        _waitingGame = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _waitingPlayer = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _waitingRun = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _gameTexts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        ConfigCommand help = new ConfigCommand("help", "Lists the commands and variables, or those starting with the given text.", ListEntries);
        Add(help);
    }

    /// <summary>Raised after any variable's value changed, by the console, a settings file or its owner.</summary>
    public event Action<ConfigVariable>? Changed;

    public ReadOnlySpan<ConfigVariable> Variables
    {
        get
        {
            return System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_variables);
        }
    }

    public ReadOnlySpan<ConfigCommand> Commands
    {
        get
        {
            return System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_commands);
        }
    }

    /// <summary>
    /// Declares a variable; a value the settings already hold for its name is applied now, unless the variable is not saved: no file
    /// sets one of those, whether it was read before the variable was declared or after. Throws when the name is taken.
    /// </summary>
    public void Add(ConfigVariable variable)
    {
        CheckFree(variable.Name);
        _variables.Add(variable);
        _variablesByName.Add(variable.Name, variable);
        variable.Owner = this;
        if (!variable.Saved)
        {
            _waitingGame.Remove(variable.Name);
            _waitingPlayer.Remove(variable.Name);
            TakeForRun(variable);
            return;
        }

        string? game;
        if (_waitingGame.Remove(variable.Name, out game))
        {
            SetFromFile(variable, game, null);
            _gameTexts[variable.Name] = variable.Text;
        }

        string? player;
        if (_waitingPlayer.Remove(variable.Name, out player))
        {
            SetFromFile(variable, player, null);
        }

        TakeForRun(variable);
    }

    /// <summary>
    /// Sets a variable over what the settings files say, saved or not, now or as its owner declares it, as a command line does for
    /// one run; a value it can't take is logged and left.
    /// </summary>
    public void SetForRun(string name, string text)
    {
        _thread.Assert();
        ConfigVariable? variable;
        if (!_variablesByName.TryGetValue(name, out variable))
        {
            _waitingRun[name] = text;
            return;
        }

        SetFromFile(variable, text, null);
    }

    /// <summary>
    /// Has a settings file that gives an old name that value set the variable to the text given here instead, so a file written
    /// before a variable was renamed still reads; nothing is ever written under the old name.
    /// </summary>
    public void AddOldName(string oldName, string oldText, ConfigVariable variable, string text)
    {
        _thread.Assert();
        _oldNames.Add(oldName);
        _oldTexts.Add(oldText);
        _renamed.Add(variable);
        _renamedTexts.Add(text);
    }

    public void Add(ConfigCommand command)
    {
        CheckFree(command.Name);
        _commands.Add(command);
        _commandsByName.Add(command.Name, command);
    }

    public ConfigVariable? FindVariable(string name)
    {
        ConfigVariable? variable;
        _variablesByName.TryGetValue(name, out variable);
        return variable;
    }

    public ConfigCommand? FindCommand(string name)
    {
        ConfigCommand? command;
        _commandsByName.TryGetValue(name, out command);
        return command;
    }

    /// <summary>Runs a console line such as "r.Shadows 0": shows or sets a variable, or runs a command, and returns what to print.</summary>
    public string Execute(string line)
    {
        _thread.Assert();
        string trimmed = line.Trim();
        if (trimmed.Length == 0)
        {
            return "";
        }

        string name = trimmed;
        string arguments = "";
        int space = trimmed.IndexOf(' ');
        if (space >= 0)
        {
            name = trimmed.Substring(0, space);
            arguments = trimmed.Substring(space + 1).Trim();
        }

        ConfigVariable? variable;
        if (_variablesByName.TryGetValue(name, out variable))
        {
            return variable.Execute(arguments);
        }

        ConfigCommand? command;
        if (_commandsByName.TryGetValue(name, out command))
        {
            return command.Execute(arguments);
        }

        return "Unknown command '" + name + "'. Type help for a list.";
    }

    /// <summary>
    /// Applies the game's settings: sets the saved variables the JSON names and puts the others back to their defaults, each once,
    /// so an owner hears of a change once. Returns what it skipped and why, and logs each; it never throws, so a hand edit can
    /// always put back a setting that broke the program.
    /// </summary>
    public string[] Apply(string json)
    {
        _thread.Assert();
        _waitingGame.Clear();
        _waitingPlayer.Clear();
        _gameTexts.Clear();
        List<string> problems = new List<string>();
        Read(json, _waitingGame, true, problems);
        foreach (ConfigVariable variable in _variables)
        {
            if (variable.Saved && !_gameTexts.ContainsKey(variable.Name))
            {
                variable.Reset();
            }
        }

        return Report(problems);
    }

    /// <summary>Applies the player's settings over the game's; returns what it skipped and why.</summary>
    public string[] ApplyPlayer(string json)
    {
        _thread.Assert();
        _waitingPlayer.Clear();
        List<string> problems = new List<string>();
        Read(json, _waitingPlayer, false, problems);
        return Report(problems);
    }

    /// <summary>Names a settings file or the run gave that no variable has claimed yet.</summary>
    public string[] GetUnclaimed()
    {
        List<string> names = new List<string>();
        foreach (string name in _waitingGame.Keys)
        {
            names.Add(name);
        }

        foreach (string name in _waitingPlayer.Keys)
        {
            if (!_waitingGame.ContainsKey(name))
            {
                names.Add(name);
            }
        }

        foreach (string name in _waitingRun.Keys)
        {
            if (!_waitingGame.ContainsKey(name) && !_waitingPlayer.ContainsKey(name))
            {
                names.Add(name);
            }
        }

        return names.ToArray();
    }

    /// <summary>
    /// The game's settings: the saved variables that differ from their defaults or have the value its file gives, by name, and what the
    /// file gives for those nobody has declared here, such as the sound's in a program with no sound.
    /// </summary>
    public string Write()
    {
        List<ConfigVariable> changed = new List<ConfigVariable>();
        foreach (ConfigVariable variable in _variables)
        {
            string? given;
            bool isGiven = _gameTexts.TryGetValue(variable.Name, out given) && string.Equals(variable.Text, given, StringComparison.Ordinal);
            if (variable.Saved && (isGiven || !variable.IsDefault))
            {
                changed.Add(variable);
            }
        }

        return SettingsJson.Write(changed, _waitingGame);
    }

    /// <summary>The player's settings: the saved variables that differ from what the game's settings gave; null when none do.</summary>
    public string? WritePlayer()
    {
        List<ConfigVariable> changed = new List<ConfigVariable>();
        foreach (ConfigVariable variable in _variables)
        {
            if (!variable.Saved)
            {
                continue;
            }

            string game = variable.DefaultText;
            string? given;
            if (_gameTexts.TryGetValue(variable.Name, out given))
            {
                game = given;
            }

            if (!string.Equals(variable.Text, game, StringComparison.Ordinal))
            {
                changed.Add(variable);
            }
        }

        if (changed.Count == 0)
        {
            return null;
        }

        return SettingsJson.Write(changed, null);
    }

    /// <summary>The schema of settings files: every saved variable, with its help, kind, choices and default.</summary>
    public JsonObject CreateSchema()
    {
        List<ConfigVariable> saved = new List<ConfigVariable>();
        foreach (ConfigVariable variable in _variables)
        {
            if (variable.Saved)
            {
                saved.Add(variable);
            }
        }

        return SettingsJson.CreateSchema(saved);
    }

    internal void OnChanged(ConfigVariable variable)
    {
        _thread.Assert();
        Changed?.Invoke(variable);
    }

    private void Read(string json, Dictionary<string, string> waiting, bool game, List<string> problems)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, JsonFiles.DocumentOptions);
        }
        catch (JsonException exception)
        {
            problems.Add("The settings are not valid JSON: " + exception.Message);
            return;
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                problems.Add("The settings must be one JSON object.");
                return;
            }

            foreach (JsonProperty property in root.EnumerateObject())
            {
                if (property.Name == SettingsJson.SchemaProperty)
                {
                    continue;
                }

                string? text = SettingsJson.ReadText(property.Value);
                if (text is null)
                {
                    problems.Add(property.Name + " must be a boolean, a number or a string.");
                    continue;
                }

                string name = property.Name;
                for (int index = 0; index < _oldNames.Count; index++)
                {
                    if (_oldNames[index] == name && string.Equals(_oldTexts[index], text, StringComparison.OrdinalIgnoreCase))
                    {
                        name = _renamed[index].Name;
                        text = _renamedTexts[index];
                        break;
                    }
                }

                ConfigVariable? variable;
                if (!_variablesByName.TryGetValue(name, out variable))
                {
                    waiting[name] = text;
                    continue;
                }

                if (!variable.Saved)
                {
                    continue;
                }

                bool set = SetFromFile(variable, text, problems);
                if (game && set)
                {
                    _gameTexts[variable.Name] = variable.Text;
                }
            }
        }
    }

    private void TakeForRun(ConfigVariable variable)
    {
        string? run;
        if (_waitingRun.Remove(variable.Name, out run))
        {
            SetFromFile(variable, run, null);
        }
    }

    private bool SetFromFile(ConfigVariable variable, string text, List<string>? problems)
    {
        if (variable.TrySet(text))
        {
            return true;
        }

        string invalid = variable.DescribeInvalid(text);
        if (problems is null)
        {
            _log.Write(Microsoft.Extensions.Logging.LogLevel.Warning, invalid);
            return false;
        }

        problems.Add(invalid);
        return false;
    }

    private string[] Report(List<string> problems)
    {
        foreach (string problem in problems)
        {
            _log.Write(Microsoft.Extensions.Logging.LogLevel.Warning, problem);
        }

        return problems.ToArray();
    }

    private void CheckFree(string name)
    {
        if (_variablesByName.ContainsKey(name) || _commandsByName.ContainsKey(name))
        {
            throw new ArgumentException("A variable or command named '" + name + "' is already declared.", nameof(name));
        }
    }

    private string ListEntries(string[] words)
    {
        string prefix = "";
        if (words.Length > 0)
        {
            prefix = words[0];
        }

        List<string> names = new List<string>();
        List<string> helps = new List<string>();
        foreach (ConfigCommand command in _commands)
        {
            if (command.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                names.Add(command.Name);
                helps.Add(command.Help);
            }
        }

        foreach (ConfigVariable variable in _variables)
        {
            if (variable.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                names.Add(variable.Name);
                helps.Add(variable.Help);
            }
        }

        string[] sortedNames = names.ToArray();
        string[] sortedHelps = helps.ToArray();
        Array.Sort(sortedNames, sortedHelps, StringComparer.OrdinalIgnoreCase);
        StringBuilder list = new StringBuilder();
        for (int index = 0; index < sortedNames.Length; index++)
        {
            if (index > 0)
            {
                list.Append('\n');
            }

            list.Append(sortedNames[index]);
            list.Append("  ");
            list.Append(sortedHelps[index]);
        }

        return list.ToString();
    }
}
