using System.Numerics;

using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Extensions.Acts;
using Straylight.Extensions.Acts.Files;

namespace Straylight.Editor.Core.Acts;

/// <summary>What the stage takes hold of: the act as edited, the version of it that is shown, whoever stands in for its roles, and how a mark or a point moved is kept.</summary>
public interface IActEditing
{
    /// <summary>The act as edited, or as it last could be played; null for one that never could.</summary>
    ActFile? File { get; }

    /// <summary>The number of the version shown in <see cref="File"/>; -1 for one that can't be played.</summary>
    int Shown { get; }

    /// <summary>The lanes of the version's parts, one after the other, which tell the time shown.</summary>
    SetupTimelinesViewModel Lanes { get; }

    /// <summary>The number of the role or thing chosen, or -1.</summary>
    int ChosenRole { get; }

    /// <summary>The number of the point chosen where hands meet, or -1.</summary>
    int ChosenMeet { get; }

    /// <summary>Counts up with every change of the file or of who stands in.</summary>
    int Revision { get; }

    /// <summary>Who or what stands in for the role; null for nobody.</summary>
    ActStandIn? GetStandIn(int role);

    /// <summary>How tall who stands in is shown, 1 as they are.</summary>
    float GetSize(int role);

    /// <summary>The size of the role's ghost, played beside whoever stands in; 0 for none.</summary>
    float GetGhost(int role);

    /// <summary>The part of the version that plays at the time of the lanes, and how long it has by then.</summary>
    ActStateType FindPart(double time, out float from);

    void ToggleGhost();

    /// <summary>Shows the lanes of the role alone, or all again.</summary>
    void ShowAlone(int role);

    /// <summary>Shows the list of what the versions lack, or puts it away.</summary>
    void ToggleLacks();

    void ChooseRole(int role);

    void ChooseMeet(int meet);

    /// <summary>Puts the role's mark so many metres to the right of the spot and ahead of it, facing so many degrees from its way.</summary>
    void MoveMark(int role, Vector2 at, float degrees);

    void MoveMeet(int meet, Vector2 at);

    /// <summary>Shows the version after the one shown.</summary>
    void ShowNextVersion();

    /// <summary>Told what each version of the file lacks with those who stand there, none for one that could play.</summary>
    void Tell(string[] lacks);
}
