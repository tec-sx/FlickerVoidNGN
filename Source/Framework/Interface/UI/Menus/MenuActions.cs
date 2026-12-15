using Straylight.Framework.Rules;

namespace Straylight.Framework.Interface.UI.Menus;

/// <summary>
/// The actions the top menu reads, named by the kit's input map: Back, Accept and Navigate (a vector, up positive, which moves the
/// focus as a gamepad's directions do), the pages and up to three sections. An action left none is not read.
/// </summary>
public sealed class MenuActions
{
    public const int SectionCount = 3;

    public Tag Back;
    public Tag Accept;
    public Tag Navigate;
    public Tag NextPage;
    public Tag PreviousPage;

    /// <summary>The keys that open a page's first, second and third section.</summary>
    public readonly Tag[] Sections = new Tag[SectionCount];

    /// <summary>How long a direction is held before the focus moves again, in seconds.</summary>
    public float RepeatDelay = 0.4f;

    /// <summary>The time between moves while a direction stays held, in seconds.</summary>
    public float RepeatInterval = 0.1f;
}
