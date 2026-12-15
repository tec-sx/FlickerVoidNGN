using AwesomeAssertions;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>The item whose control has the focus is handed to the view model, the last one kept while the focus is away.</summary>
public sealed class FocusedItemTests
{
    [Fact]
    public void HandsTheItemInFocusToTheViewModel()
    {
        using FocusedItemTestsBuilder builder = new FocusedItemTestsBuilder();
        FocusedItemTestsBuilder.Item second = builder.Model.Items[1];

        builder.Focus(second);

        builder.Model.Focused.Should().BeSameAs(second);
    }

    [Fact]
    public void FollowsTheFocusFromItemToItem()
    {
        using FocusedItemTestsBuilder builder = new FocusedItemTestsBuilder();

        builder.Focus(builder.Model.Items[0]);
        builder.Focus(builder.Model.Items[2]);

        builder.Model.Focused.Should().BeSameAs(builder.Model.Items[2]);
    }

    [Fact]
    public void KeepsTheLastItemWhenTheFocusLeavesThePart()
    {
        using FocusedItemTestsBuilder builder = new FocusedItemTestsBuilder();

        builder.Focus(builder.Model.Items[0]);
        builder.Focus(null);

        builder.Model.Focused.Should().BeSameAs(builder.Model.Items[0], "the card shows the last row in focus while the focus is away");
    }
}
