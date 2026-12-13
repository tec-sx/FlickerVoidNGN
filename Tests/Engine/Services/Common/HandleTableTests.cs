using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Services.Tests.Common;

public class HandleTableTests
{
    private struct Voice
    {
        public float Volume;
        public int Clip;
    }

    [Fact]
    public void GivesTheItemItselfToChange()
    {
        HandleTable<Voice> table = new HandleTable<Voice>(4);
        Voice voice = new Voice();
        voice.Volume = 1;
        Handle handle = table.Add(in voice);

        ref Voice stored = ref table.Get(handle);
        stored.Volume = 0.5f;

        table.Get(handle).Volume.Should().Be(0.5f);
    }

    [Fact]
    public void KeepsItsLiveItemsInARowAfterARemoval()
    {
        HandleTable<Voice> table = new HandleTable<Voice>(4);
        Handle first = Add(table, 1);
        Handle second = Add(table, 2);
        Handle third = Add(table, 3);

        table.Remove(first);

        table.Count.Should().Be(2);
        table.Items.Length.Should().Be(2);
        table.Items[0].Clip.Should().Be(3);
        table.Items[1].Clip.Should().Be(2);
        table.Get(third).Clip.Should().Be(3);
        table.Get(second).Clip.Should().Be(2);
    }

    [Fact]
    public void AStaleHandleThrows()
    {
        HandleTable<Voice> table = new HandleTable<Voice>(4);
        Handle handle = Add(table, 1);
        table.Remove(handle);

        Action get = () => table.Get(handle);

        get.Should().Throw<KeyNotFoundException>();
        table.Contains(handle).Should().BeFalse();
    }

    private static Handle Add(HandleTable<Voice> table, int clip)
    {
        Voice voice = new Voice();
        voice.Clip = clip;
        return table.Add(in voice);
    }
}
