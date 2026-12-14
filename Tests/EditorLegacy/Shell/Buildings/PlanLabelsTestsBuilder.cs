using FlickerVoid.EditorLegacy.Buildings;
using FlickerVoid.EditorLegacy.Core.Buildings;

namespace FlickerVoid.EditorLegacy.Tests.Buildings;

/// <summary>Builds plan labels already showing rooms named "Room 0", "Room 1" and so on at the origin, counting adds and removes after that.</summary>
internal sealed class PlanLabelsTestsBuilder
{
    private int _count;

    /// <summary>Labels added or removed since <see cref="Build"/>.</summary>
    public int Changes { get; private set; }

    public PlanLabelsTestsBuilder WithLabels(int count)
    {
        _count = count;
        return this;
    }

    public PlanLabels Build()
    {
        PlanLabels labels = [];
        for (int index = 0; index < _count; index++)
        {
            labels.Place(index, 0, 0, $"Room {index}", "", PlanLabelKind.Room);
        }

        labels.CollectionChanged += (_, _) => Changes++;
        return labels;
    }
}
