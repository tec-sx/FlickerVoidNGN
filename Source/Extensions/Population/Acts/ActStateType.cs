namespace Straylight.Extensions.Acts;

/// <summary>How far an act has come.</summary>
public enum ActStateType
{
    None,

    /// <summary>Those who take part walk to their marks, and those who are there wait.</summary>
    Approach,

    /// <summary>They begin; a short act is this alone.</summary>
    Enter,

    /// <summary>It lasts, going round until somebody ends it.</summary>
    Hold,

    /// <summary>They end it.</summary>
    Leave,
}
