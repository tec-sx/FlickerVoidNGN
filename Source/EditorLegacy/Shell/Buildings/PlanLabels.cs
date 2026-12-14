using System.Collections.ObjectModel;

using FlickerVoid.EditorLegacy.Core.Buildings;

namespace FlickerVoid.EditorLegacy.Buildings;

/// <summary>
/// The plan's labels over the viewport, placed again whenever the camera moves: a label already shown is moved and changed in place,
/// so the view keeps its controls and only arranges them, and labels are added or removed only when their number changes.
/// </summary>
public sealed class PlanLabels : ObservableCollection<PlanLabelView>
{
    /// <summary>Shows a label as the one at an index, adding it when the index is past the labels shown.</summary>
    public void Place(int index, double x, double y, string title, string detail, PlanLabelKind kind, Avalonia.Media.Geometry? icon = null)
    {
        if (index >= Count)
        {
            Add(new PlanLabelView(x, y, title, detail, kind) { Icon = icon });
            return;
        }

        PlanLabelView label = this[index];
        label.X = x;
        label.Y = y;
        label.Title = title;
        label.Detail = detail;
        label.Kind = kind;
        label.Icon = icon;
    }

    /// <summary>Removes the labels past the first <paramref name="count"/>.</summary>
    public void Trim(int count)
    {
        while (Count > count)
        {
            RemoveAt(Count - 1);
        }
    }
}
