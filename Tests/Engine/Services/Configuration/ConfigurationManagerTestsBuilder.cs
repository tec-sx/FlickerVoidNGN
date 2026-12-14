using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Services.Tests.Configuration;

/// <summary>Builds the configuration manager under test with its variables and commands.</summary>
internal sealed class ConfigurationManagerTestsBuilder
{
    private readonly List<ConfigVariable> _variables = new List<ConfigVariable>();
    private readonly List<ConfigCommand> _commands = new List<ConfigCommand>();

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(16, 2048);

    public ConfigurationManagerTestsBuilder WithVariable(ConfigVariable variable)
    {
        _variables.Add(variable);
        return this;
    }

    public ConfigurationManagerTestsBuilder WithCommand(ConfigCommand command)
    {
        _commands.Add(command);
        return this;
    }

    public ConfigurationManager Build()
    {
        LogOptions options = new LogOptions();
        options.Outputs = new ILogOutput[] { Output };
        Log log = new Log(options);
        LogCategory category = log.Category("Configuration");
        ConfigurationManager configuration = new ConfigurationManager(category);
        foreach (ConfigVariable variable in _variables)
        {
            configuration.Add(variable);
        }

        foreach (ConfigCommand command in _commands)
        {
            configuration.Add(command);
        }

        return configuration;
    }
}
