using FlickerVoid.EditorLegacy.Buildings;
using FlickerVoid.EditorLegacy.Core.Buildings;

namespace FlickerVoid.EditorLegacy.Tests.Buildings;

public sealed class PlanLabelsTests
{
    private readonly PlanLabelsTestsBuilder _builder = new();

    [Fact]
    public void MovesTheLabelsItShowsInsteadOfMakingNewOnes()
    {
        PlanLabels labels = _builder.WithLabels(2).Build();
        PlanLabelView first = labels[0];

        labels.Place(0, 50, 60, "Hall", "12 m²", PlanLabelKind.Room);
        labels.Trim(2);

        labels[0].Should().BeSameAs(first, "the view keeps its controls and only moves them");
        labels[0].X.Should().Be(50);
        labels[0].Y.Should().Be(60);
        labels[0].Left.Should().Be(50 - (PlanLabelView.BoxWidth / 2));
        _builder.Changes.Should().Be(0, "no label was added or removed");
    }

    [Fact]
    public void AddsLabelsPastTheOnesItShowsAndRemovesTheRest()
    {
        PlanLabels labels = _builder.WithLabels(3).Build();

        labels.Place(0, 1, 1, "A", "", PlanLabelKind.Dimension);
        labels.Trim(1);
        labels.Place(1, 2, 2, "B", "", PlanLabelKind.Drag);
        labels.Trim(2);

        labels.Should().HaveCount(2);
        labels[1].Title.Should().Be("B");
        labels[1].IsDrag.Should().BeTrue();
    }

    [Fact]
    public void TellsTheViewWhatChanged()
    {
        PlanLabels labels = _builder.WithLabels(1).Build();
        List<string?> changed = [];
        labels[0].PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        labels.Place(0, 7, 0, "Room 0", "", PlanLabelKind.Room);

        changed.Should().Contain([nameof(PlanLabelView.X), nameof(PlanLabelView.Left)]);
        changed.Should().NotContain(nameof(PlanLabelView.Title), "the title is the same");
    }
}
