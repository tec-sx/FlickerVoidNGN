using FlickerVoid.EngineLegacy.Gameplay.Localization;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Runtime.Content;

/// <summary>What a <see cref="ContentWalker"/> finds in a content file's value, each with where in the value it was.</summary>
public interface IContentVisitor
{
    /// <summary>A content file a property marked <see cref="ContentFileAttribute"/> names; never empty.</summary>
    void VisitFile(string file, string at, ContentFileAttribute wanted);

    /// <summary>A tag a property of type <c>Tag</c> holds; never empty.</summary>
    void VisitTag(string tag, string at);

    /// <summary>A keyed text.</summary>
    void VisitText(LocalizedText text, string at);
}
