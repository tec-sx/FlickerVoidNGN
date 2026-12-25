using System.Numerics;
using Straylight.Framework.Debugging;

namespace Straylight.Extensions.Senses.Tests;

/// <summary>What the senses draw in the debug lines.</summary>
public sealed class SensesLinesTests : IDisposable
{
    private const uint Sure = 0xFF3030FF;

    private readonly SensesExtensionTestsBuilder _builder = new SensesExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void OnlyWhileSomebodyShowsThem()
    {
        _builder.Build();
        _builder.Keeper(Vector3.Zero);
        _builder.Player(new Vector3(0, 0, 3));
        _builder.Run(4);
        _builder.Game.Lines.Lines.Length.Should().Be(0);

        _builder.Game.Lines.On = true;
        _builder.Frame();
        int count = _builder.Game.Lines.Lines.Length;
        count.Should().BeGreaterThan(30);
        CountOf(Sure).Should().Be(1, "the player is known and in sight");

        _builder.Frame();
        _builder.Game.Lines.Lines.Length.Should().Be(count, "each frame draws its own");
    }

    [Fact]
    public void ACrossStandsWhereOneLostWasLastKnown()
    {
        _builder.Build();
        _builder.Keeper(Vector3.Zero);
        Straylight.Framework.Entities.Entity player = _builder.Player(new Vector3(0, 0, 3));
        _builder.Run(4);
        _builder.Put(player, new Vector3(0, 0, -30));
        _builder.Game.Lines.On = true;
        _builder.Run(0.2f);

        CountOf(Sure).Should().Be(3);
    }

    private int CountOf(uint color)
    {
        int count = 0;
        ReadOnlySpan<DebugLine> lines = _builder.Game.Lines.Lines;
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Color == color)
            {
                count++;
            }
        }

        return count;
    }
}
