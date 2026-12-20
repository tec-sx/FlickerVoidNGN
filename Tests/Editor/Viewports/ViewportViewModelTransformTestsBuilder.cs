using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests.Viewports;

/// <summary>
/// The viewport over a lamp and two boxes, Block at the origin's foot and Wedge beside it, with the mouse seen in the middle of an
/// 800x600 view, so G, R and S have a mouse to start from.
/// </summary>
internal sealed class ViewportViewModelTransformTestsBuilder : IDisposable
{
    public const int Width = 800;
    public const int Height = 600;

    public const string Block = "{ \"id\": \"0000000000000003\", \"name\": \"Block\", \"transform\": { \"position\": [0, -0.5, 0] }, \"solid\": { \"box\": [1, 1, 1] } }";

    public const string Wedge = "{ \"id\": \"0000000000000005\", \"name\": \"Wedge\", \"transform\": { \"position\": [3, -0.5, 0] }, \"solid\": { \"box\": [1, 1, 1] } }";

    public const string Scene = ViewportViewModelGreyboxTestsBuilder.Lamp + ", " + Block + ", " + Wedge;

    public static readonly Vector2 Middle = new Vector2(400, 300);

    private readonly ViewportViewModelGreyboxTestsBuilder _greybox = new ViewportViewModelGreyboxTestsBuilder();

    public ViewportViewModel Build()
    {
        ViewportViewModel viewport = _greybox.Build(Scene);
        viewport.Camera.LookAt(Vector3.Zero, 0, 0, 10);
        viewport.PointerMoved(Middle, Width, Height);
        return viewport;
    }

    /// <summary>Presses the keys of a number, as typed while G, R or S runs.</summary>
    public static void Type(ViewportViewModel viewport, string number)
    {
        for (int index = 0; index < number.Length; index++)
        {
            ViewportKey key = ToKey(number[index]);
            viewport.KeyPressed(key, ViewportButtons.None);
        }
    }

    public void Dispose()
    {
        _greybox.Dispose();
    }

    private static ViewportKey ToKey(char letter)
    {
        switch (letter)
        {
            case '.':
                return ViewportKey.Period;
            case '-':
                return ViewportKey.Minus;
            case '1':
                return ViewportKey.One;
            case '2':
                return ViewportKey.Two;
            case '9':
                return ViewportKey.Nine;
            default:
                return ViewportKey.Zero;
        }
    }
}
