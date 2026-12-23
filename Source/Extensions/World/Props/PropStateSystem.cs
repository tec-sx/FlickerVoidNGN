using Straylight.Framework;

namespace Straylight.Extensions.Props;

/// <summary>
/// After the bodies have moved: takes the knocks, follows the parts that move, burns what burns and tells what befell the props since
/// the last time; props of files changed on disk are made again, while editing too.
/// </summary>
internal sealed class PropStateSystem : GameSystem
{
    private readonly PropTable _props;

    public PropStateSystem(PropTable props)
        : base("Prop state")
    {
        _props = props;
        RunsWhileEditing = true;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        _props.FollowFiles();
        if (time.Seconds > 0)
        {
            _props.Contacts.Update(time.Seconds);
            _props.Parts.Update(time.Seconds);
            _props.Elements.Update(time.Seconds);
            _props.Lights.Update(time.Seconds);
            _props.Seats.Update(time.Seconds);
        }

        _props.PublishEvents();
    }
}
