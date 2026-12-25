namespace Straylight.Framework.Rules;

/// <summary>How a <see cref="Requirement"/> ended when tried.</summary>
public enum RequirementOutcomeType : byte
{
    /// <summary>It could not be tried: a condition failed or its check is shut.</summary>
    Refused,

    /// <summary>Its check was rolled and failed.</summary>
    Failed,
    Passed,
}
