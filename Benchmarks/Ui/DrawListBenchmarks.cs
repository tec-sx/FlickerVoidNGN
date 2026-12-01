using System.Numerics;

using BenchmarkDotNet.Attributes;

using FlickerVoid.Engine.Ui.Drawing;

namespace FlickerVoid.Engine.Benchmarks.Ui;

/// <summary>
/// A frame of a HUD-sized draw list (the minimap's ring, grid and markers, the quest panel and the prompt: 60 quads) where only the
/// minimap's ring and cone turn, as they do while the player walks: two placements change and no quad is written.
/// </summary>
[MemoryDiagnoser]
public class DrawListBenchmarks
{
    private readonly DrawList _list = new();
    private int _ring;
    private int _cone;
    private int _frame;

    [GlobalSetup]
    public void Setup()
    {
        _ring = _list.AddPlacement(UiPlacement.Identity);
        _cone = _list.AddPlacement(UiPlacement.Identity);
        UiColor white = UiColor.White;
        for (int index = 0; index < 60; index++)
        {
            UiRect rect = new(index * 10, 20, 8, 8);
            int placement = index % 3;
            _list.Add(UiQuad.Box(rect, white, placement));
        }
    }

    [Benchmark]
    public int Turn()
    {
        _frame++;
        Vector2 centre = new(1800, 960);
        float angle = _frame * 0.01f;
        Matrix3x2 ring = Matrix3x2.CreateRotation(angle, centre);
        Matrix3x2 cone = Matrix3x2.CreateRotation(-angle, centre);
        _list.SetPlacement(_ring, new UiPlacement(ring));
        _list.SetPlacement(_cone, new UiPlacement(cone));
        return _list.PlacementVersion;
    }
}
