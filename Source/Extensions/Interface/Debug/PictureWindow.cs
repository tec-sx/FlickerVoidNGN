using Straylight.Framework.Presentation.Direction;
using Straylight.Framework.Presentation.Graphics;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>What is drawn and how it is shown: the looks, lights and poses written for the views, the cameras and the mood.</summary>
public sealed class PictureWindow : TextWindow
{
    private readonly RenderManager _graphics;
    private readonly DirectionManager? _direction;

    public PictureWindow(RenderManager graphics, DirectionManager? direction)
        : base("Picture", "Framework")
    {
        _graphics = graphics;
        _direction = direction;
    }

    protected override void Write(DebugText line)
    {
        ref readonly GraphicsStatistics drawn = ref _graphics.Statistics;
        line.Add("Looks ").Add(drawn.Looks).Add(", lights ").Add(drawn.Lights).Add(", volumes ").Add(drawn.Volumes).Add(", batches ").Add(drawn.Batches).End();
        line.Add("Moved ").Add(drawn.MovedRows).Add(", poses ").Add(drawn.Poses).Add(", changed ").Add(drawn.PosesChanged).Add(", views ").Add(drawn.Views).End();
        line.AddTime("Write", drawn.WriteMilliseconds).End();
        line.AddTime("Draw", drawn.DrawMilliseconds).End();
        if (_direction is null)
        {
            return;
        }

        line.End();
        DirectionStatistics shown = new DirectionStatistics();
        _direction.GetStatistics(ref shown);
        line.Add("Cameras ").Add(shown.Cameras).Add(", booms ").Add(shown.Booms).Add(", riders ").Add(shown.Riders).Add(", cuts ").Add(shown.Cuts).End();
        line.Add("Sequences ").Add(shown.Sequences).Add(", mood layers ").Add(shown.Layers).Add(", mood built ").Add(shown.MoodBuilds).End();
    }
}
