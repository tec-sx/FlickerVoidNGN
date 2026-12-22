using Straylight.Engine.Managers.Graphics.Commands;

namespace Straylight.Engine.Managers.Graphics.Tests.Commands;

public class ListNumbersTests
{
    [Fact]
    public void FinishesListsAsTheTimelinePassesTheirValues()
    {
        ListNumbers numbers = new ListNumbers();
        ulong first = numbers.Begin();
        numbers.Send(first, 10);
        ulong second = numbers.Begin();
        numbers.Send(second, 11);

        numbers.Finish(9).Should().Be(0);
        numbers.Finish(10).Should().Be(first);
        numbers.Finish(11).Should().Be(second);
        numbers.Last.Should().Be(second);
    }

    [Fact]
    public void AListStillRecordedHoldsBackTheOnesBegunAfterIt()
    {
        ListNumbers numbers = new ListNumbers();
        ulong first = numbers.Begin();
        ulong second = numbers.Begin();
        numbers.Send(second, 1);

        ulong whileRecorded = numbers.Finish(5);
        numbers.Send(first, 6);
        ulong after = numbers.Finish(6);

        whileRecorded.Should().Be(0);
        after.Should().Be(second);
    }

    [Fact]
    public void ADroppedListHoldsNothingBack()
    {
        ListNumbers numbers = new ListNumbers();
        ulong first = numbers.Begin();
        ulong second = numbers.Begin();
        numbers.Send(second, 3);

        numbers.Drop(first);

        numbers.Finish(3).Should().Be(second);
    }

    [Fact]
    public void DroppingAListThatWasSentChangesNothing()
    {
        ListNumbers numbers = new ListNumbers();
        ulong first = numbers.Begin();
        numbers.Send(first, 3);

        numbers.Drop(first);

        numbers.Finish(2).Should().Be(0);
    }

    [Fact]
    public void KeepsItsPlaceAsMoreListsRunThanItHadRoomFor()
    {
        ListNumbers numbers = new ListNumbers();
        for (ulong value = 1; value <= 100; value++)
        {
            ulong number = numbers.Begin();
            numbers.Send(number, value);
            if (value == 20)
            {
                numbers.Finish(10).Should().Be(10);
            }
        }

        numbers.Finish(57).Should().Be(57);
        numbers.Finish(100).Should().Be(100);
    }
}
