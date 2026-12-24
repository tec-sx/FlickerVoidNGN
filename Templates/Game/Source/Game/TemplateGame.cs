using Straylight.Framework;

namespace Template;

/// <summary>Template as a game: what ties its modules (<c>Config/Build.props</c>) together goes into its Load and Start.</summary>
public sealed class TemplateGame : GameSetup
{
    protected override GameModule[] CreateModules()
    {
        return GameModules.Create();
    }
}
