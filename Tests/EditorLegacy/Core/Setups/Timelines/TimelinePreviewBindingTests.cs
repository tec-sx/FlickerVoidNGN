using FlickerVoid.EditorLegacy.Core.Setups.Timelines;

namespace FlickerVoid.EditorLegacy.Core.Tests.Setups.Timelines;

public sealed class TimelinePreviewBindingTests
{
    [Fact]
    public void PicksFromAComboBoxUpToTwelveChoices()
    {
        TimelinePreviewBinding binding = new TimelinePreviewBindingTestsBuilder().WithInnDoors(11).Build();

        binding.IsLong.Should().BeFalse();
        binding.IsListed.Should().BeTrue();
        binding.IsSearched.Should().BeFalse();
    }

    [Fact]
    public void GroupsALongListByThePlacedEntity()
    {
        TimelinePreviewBindingTestsBuilder builder = new TimelinePreviewBindingTestsBuilder().WithInnDoors(12);
        TimelinePreviewBinding binding = builder.Build();

        binding.IsLong.Should().BeTrue();
        binding.IsSearched.Should().BeTrue();
        binding.Menu.Should().HaveCount(13);
        binding.Menu[0].Should().Match<FlickerVoid.EditorLegacy.Core.Menus.MenuChoice>(static choice => choice.Name == "Cellar Door" && choice.Group == "Cellar Door");
        binding.Menu[1].Should().Match<FlickerVoid.EditorLegacy.Core.Menus.MenuChoice>(static choice => choice.Name == "storey.0.door.0" && choice.Group == "Coaching Inn");

        binding.Menu[5].Run();

        binding.Chosen!.Label.Should().Be("Coaching Inn · storey.0.door.4");
        builder.Changes.Should().Be(1);
    }
}
