namespace Straylight.Engine.Services.Configuration;

/// <summary>What a variable holds, and how a settings file writes it.</summary>
public enum ConfigValueKind : byte
{
    Boolean,
    Integer,
    Number,
    Text,
    Choice,
}
