using System.Numerics;
using Hexa.NET.ImGui;
using Straylight.Framework.Elements;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.UI;

namespace Straylight.Extensions.Debug;

/// <summary>
/// The card that comes up as a view or a style is wrong, over the last good version of it: each mistake with its file and line, which a
/// click opens. It goes as the mistake does, and comes though the page is hidden.
/// </summary>
public sealed class ProblemsWindow : DebugWindow
{
    private static readonly Vector4 Wrong = new Vector4(1, 0.55f, 0.45f, 1);

    private readonly UIManager _ui;
    private readonly SourceOpener _opener;
    private int _seen;

    public ProblemsWindow(UIManager ui, SourceOpener opener)
        : base("Problems", "Views")
    {
        _ui = ui;
        _opener = opener;
        FirstSize = new Vector2(620, 0);
        FirstPlace = new Vector2(20, -200);
        IsUrgent = true;
    }

    /// <summary>Comes up at each new mistake, and stays away once it is closed until there is another.</summary>
    public override void Update()
    {
        ViewProblems problems = _ui.Views.Problems;
        if (problems.Version != _seen)
        {
            _seen = problems.Version;
            IsOpen = problems.Messages.Count > 0;
        }
    }

    public override void Draw()
    {
        ViewProblems problems = _ui.Views.Problems;
        if (problems.Messages.Count == 0)
        {
            ImGui.TextUnformatted("Nothing is wrong with the views."u8);
            return;
        }

        for (int i = 0; i < problems.Messages.Count; i++)
        {
            MarkupException? place = problems.GetPlace(i);
            ImGui.PushID(i);
            if (place is null)
            {
                ImGui.TextWrapped(problems.Messages[i]);
            }
            else
            {
                PlaceLink.Draw(_ui, _opener, place.Path, place.Line);
                ImGui.PushStyleColor(ImGuiCol.Text, Wrong);
                ImGui.TextWrapped(place.Problem);
                ImGui.PopStyleColor();
            }

            ImGui.PopID();
        }
    }
}
