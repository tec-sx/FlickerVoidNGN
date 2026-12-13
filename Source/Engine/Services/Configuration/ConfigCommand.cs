using System;

namespace Straylight.Engine.Services.Configuration;

/// <summary>A named action the console runs with the words typed after its name, returning what to print.</summary>
public sealed class ConfigCommand
{
    public readonly string Name;
    public readonly string Help;

    private readonly Func<string[], string> _run;

    public ConfigCommand(string name, string help, Func<string[], string> run)
    {
        Name = name;
        Help = help;
        _run = run;
    }

    public string Execute(string arguments)
    {
        string[] words = arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return _run(words);
    }
}
