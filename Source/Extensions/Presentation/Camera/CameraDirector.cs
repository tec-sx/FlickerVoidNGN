using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Rendering.Post;
using Straylight.Extensions.Presentation.Camera.Transitions;
using Straylight.Framework.Curves;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Direction;
using Straylight.Framework.Presentation.Graphics.Views;
using Straylight.Framework.Saves;

namespace Straylight.Extensions.Presentation.Camera;

/// <summary>
/// Which camera is live: a stack of cameras, the top one live, and the transition from the picture shown to it. A switch takes the
/// top's place, a push lays a camera over it and a pop goes back to the one under; each is told to Direction as its transition
/// goes: a cut at once, a blend moving the picture there, a fade going dark and cutting while dark, a dissolve keeping the last
/// picture and melting it away over the new one. A new switch ends the transition running where it is. A fade of the screen alone
/// lies over it all. Requests are numbered, so a script can wait for its own to end. Pattern: State.
/// </summary>
public sealed class CameraDirector
{
    private readonly DirectionManager _direction;
    private readonly EntityNames _names;
    private readonly RenderView? _view;
    private Entity[] _stack = new Entity[4];
    private EntityId[] _ids = new EntityId[4];
    private int _count;
    private PhaseType _phase;
    private CameraTransition _transition;
    private float _time;
    private CameraSetup _from;
    private float _fadeFrom;
    private float _fade;
    private Vector3 _fadeColor;
    private float _dissolve;
    private int _numbers;
    private int _switchNumber;
    private float _screen;
    private float _screenFrom;
    private float _screenTo;
    private float _screenSeconds;
    private float _screenTime;
    private Vector3 _screenColor;
    private int _screenNumber;
    private CameraEvent[] _events = new CameraEvent[4];
    private int _eventCount;
    private long _switches;

    public CameraDirector(DirectionManager direction, EntityNames names, RenderView? view)
    {
        _direction = direction;
        _names = names;
        _view = view;
    }

    private enum PhaseType : byte
    {
        None,
        Start,
        Blending,
        FadingOut,
        FadingIn,
        Holding,
        Dissolving,
    }

    /// <summary>The live camera, the top of the stack; none before the first switch.</summary>
    public Entity Live
    {
        get
        {
            if (_count == 0)
            {
                return Entity.None;
            }

            return _stack[_count - 1];
        }
    }

    /// <summary>How many cameras are on the stack.</summary>
    public int Count
    {
        get
        {
            return _count;
        }
    }

    public bool IsTransitioning
    {
        get
        {
            return _phase != PhaseType.None;
        }
    }

    /// <summary>What lies over the picture this frame: the fade's colour and amount, and how much of the last camera's picture still shows.</summary>
    public ScreenTransition Transition
    {
        get
        {
            ScreenTransition transition = new ScreenTransition();
            transition.Dissolve = _dissolve;
            transition.Fade = _fade;
            transition.FadeColor = _fadeColor;
            if (_screen > _fade)
            {
                transition.Fade = _screen;
                transition.FadeColor = _screenColor;
            }

            return transition;
        }
    }

    /// <summary>What it did in its last update: cameras gone live and transitions ended.</summary>
    public ReadOnlySpan<CameraEvent> Events
    {
        get
        {
            return new ReadOnlySpan<CameraEvent>(_events, 0, _eventCount);
        }
    }

    /// <summary>Switches, pushes and pops since the game began.</summary>
    public long Switches
    {
        get
        {
            return _switches;
        }
    }

    public Entity GetCamera(int depth)
    {
        return _stack[_count - 1 - depth];
    }

    /// <summary>The camera takes the live one's place (or is the first), shown by the transition; returns the switch's number.</summary>
    public int Switch(Entity camera, in CameraTransition transition)
    {
        if (camera.IsNone)
        {
            return 0;
        }

        if (_count == 0)
        {
            return Push(camera, in transition);
        }

        Set(_count - 1, camera);
        return Begin(in transition);
    }

    /// <summary>The camera is laid over the live one, which waits under it for a pop; the live one pushed again changes nothing, and 0 is returned.</summary>
    public int Push(Entity camera, in CameraTransition transition)
    {
        if (camera.IsNone || camera == Live)
        {
            return 0;
        }

        if (_count == _stack.Length)
        {
            Array.Resize(ref _stack, _count * 2);
            Array.Resize(ref _ids, _count * 2);
        }

        _count++;
        Set(_count - 1, camera);
        return Begin(in transition);
    }

    /// <summary>The live camera is taken off and the one under it shown by the transition; the last camera stays, and 0 is returned.</summary>
    public int Pop(in CameraTransition transition)
    {
        if (_count <= 1)
        {
            return 0;
        }

        _count--;
        _stack[_count] = Entity.None;
        _ids[_count] = EntityId.None;
        return Begin(in transition);
    }

    /// <summary>Puts another camera in the place of one that waits under the live one, or takes it out for none; false when it does not wait there.</summary>
    internal bool ReplaceUnder(Entity camera, Entity by)
    {
        for (int i = _count - 2; i >= 0; i--)
        {
            if (_stack[i] != camera)
            {
                continue;
            }

            if (!by.IsNone)
            {
                Set(i, by);
                return true;
            }

            _count--;
            Array.Copy(_stack, i + 1, _stack, i, _count - i);
            Array.Copy(_ids, i + 1, _ids, i, _count - i);
            _stack[_count] = Entity.None;
            _ids[_count] = EntityId.None;
            return true;
        }

        return false;
    }

    public int Request(CameraSwitchType type, Entity camera, in CameraTransition transition)
    {
        switch (type)
        {
            case CameraSwitchType.Push:
                return Push(camera, in transition);
            case CameraSwitchType.Pop:
                return Pop(in transition);
            default:
                return Switch(camera, in transition);
        }
    }

    /// <summary>Fades the screen alone to the amount of the colour over the seconds, from where it is; returns the fade's number.</summary>
    public int FadeScreen(Vector3 color, float amount, float seconds)
    {
        _numbers++;
        _screenNumber = _numbers;
        _screenFrom = _screen;
        _screenTo = Math.Clamp(amount, 0, 1);
        _screenColor = color;
        _screenSeconds = Math.Max(seconds, 0);
        _screenTime = 0;
        if (_screenSeconds == 0)
        {
            _screen = _screenTo;
            _screenNumber = 0;
        }

        return _numbers;
    }

    /// <summary>Whether the switch or fade of the number has ended, or was ended by a later one.</summary>
    public bool HasEnded(int number)
    {
        if (number <= 0)
        {
            return true;
        }

        return number != _switchNumber && number != _screenNumber;
    }

    /// <summary>Once a frame, before the picture is presented, by real seconds: the transition goes on and Direction is told what to show.</summary>
    public void Update(float seconds)
    {
        _eventCount = 0;
        Refind();
        Entity live = Live;
        switch (_phase)
        {
            case PhaseType.Start:
                Start(live);
                break;
            case PhaseType.Blending:
                _time += seconds;
                Blend(live);
                break;
            case PhaseType.FadingOut:
                _time += seconds;
                FadeOut(live);
                break;
            case PhaseType.FadingIn:
                _time += seconds;
                FadeIn(live);
                break;
            case PhaseType.Holding:
                _direction.Show(live);
                Tell(CameraEventType.Live, live, _switchNumber);
                _dissolve = 1;
                _time = 0;
                _phase = PhaseType.Dissolving;
                break;
            case PhaseType.Dissolving:
                _time += seconds;
                Dissolve(live);
                break;
        }

        MoveScreenFade(seconds);
        if (_view is not null)
        {
            _view.Renderer.Transition = Transition;
        }
    }

    public void Save(SaveWriter writer)
    {
        writer.Write(_count);
        for (int i = 0; i < _count; i++)
        {
            writer.Write(_ids[i]);
        }
    }

    /// <summary>Lays a saved stack back, the live camera cut to with nothing fading; a camera no longer found is left out.</summary>
    public void Load(ref SaveReader reader)
    {
        Reset();
        int count = reader.ReadInt();
        for (int i = 0; i < count; i++)
        {
            EntityId id = reader.ReadId();
            Entity camera = _names.Find(id);
            if (camera.IsNone)
            {
                continue;
            }

            Push(camera, CameraTransition.Cut());
        }
    }

    /// <summary>No camera on the stack and nothing over the picture.</summary>
    public void Reset()
    {
        for (int i = 0; i < _count; i++)
        {
            _stack[i] = Entity.None;
            _ids[i] = EntityId.None;
        }

        _count = 0;
        _phase = PhaseType.None;
        _switchNumber = 0;
        _screenNumber = 0;
        _fade = 0;
        _dissolve = 0;
        _screen = 0;
    }

    private void Set(int index, Entity camera)
    {
        _stack[index] = camera;
        _ids[index] = _names.GetId(camera);
    }

    private int Begin(in CameraTransition transition)
    {
        _numbers++;
        _switchNumber = _numbers;
        _transition = transition;
        _phase = PhaseType.Start;
        _switches++;
        return _numbers;
    }

    private void Start(Entity live)
    {
        _time = 0;
        _dissolve = 0;
        CameraTransitionType type = _transition.Type;
        if (_direction.Shown.IsNone)
        {
            type = CameraTransitionType.Cut;
        }

        if (type != CameraTransitionType.Fade)
        {
            _fade = 0;
        }

        switch (type)
        {
            case CameraTransitionType.Blend:
                _from = _direction.Picture;
                _phase = PhaseType.Blending;
                Tell(CameraEventType.Live, live, _switchNumber);
                Blend(live);
                break;
            case CameraTransitionType.Fade:
                _fadeFrom = _fade;
                _fadeColor = _transition.Color;
                _phase = PhaseType.FadingOut;
                FadeOut(live);
                break;
            case CameraTransitionType.Dissolve:
                if (_view is not null)
                {
                    _view.Renderer.HoldPicture();
                }

                _phase = PhaseType.Holding;
                break;
            default:
                _direction.Show(live);
                Tell(CameraEventType.Live, live, _switchNumber);
                End(live);
                break;
        }
    }

    private void Blend(Entity live)
    {
        float seconds = _transition.Seconds;
        if (_time >= seconds)
        {
            _direction.Show(live);
            End(live);
            return;
        }

        float weight = Ease.Apply(_transition.Ease, _time / seconds);
        _direction.ShowBetween(in _from, live, weight, seconds);
    }

    private void FadeOut(Entity live)
    {
        float seconds = _transition.Seconds;
        if (_time >= seconds)
        {
            _fade = 1;
            _direction.Show(live);
            Tell(CameraEventType.Live, live, _switchNumber);
            _time = 0;
            _phase = PhaseType.FadingIn;
            if (_transition.InSeconds <= 0)
            {
                _fade = 0;
                End(live);
            }

            return;
        }

        float fraction = _time / seconds;
        _fade = _fadeFrom + ((1 - _fadeFrom) * fraction);
    }

    private void FadeIn(Entity live)
    {
        float seconds = _transition.InSeconds;
        if (_time >= seconds)
        {
            _fade = 0;
            End(live);
            return;
        }

        _fade = 1 - (_time / seconds);
    }

    private void Dissolve(Entity live)
    {
        float seconds = _transition.Seconds;
        if (_time >= seconds)
        {
            _dissolve = 0;
            End(live);
            return;
        }

        float fraction = Ease.Apply(_transition.Ease, _time / seconds);
        _dissolve = 1 - fraction;
    }

    private void End(Entity live)
    {
        _phase = PhaseType.None;
        Tell(CameraEventType.TransitionEnded, live, _switchNumber);
        _switchNumber = 0;
    }

    private void MoveScreenFade(float seconds)
    {
        if (_screenNumber == 0)
        {
            return;
        }

        _screenTime += seconds;
        if (_screenTime >= _screenSeconds)
        {
            _screen = _screenTo;
            Tell(CameraEventType.TransitionEnded, Live, _screenNumber);
            _screenNumber = 0;
            return;
        }

        float fraction = _screenTime / _screenSeconds;
        _screen = _screenFrom + ((_screenTo - _screenFrom) * fraction);
    }

    // A camera that is no camera any more is found again by its id (its scene laid back or come back to), or leaves the stack; when
    // the live one left, the one now on top is cut to.
    private void Refind()
    {
        bool liveLeft = false;
        int kept = 0;
        for (int i = 0; i < _count; i++)
        {
            Entity camera = _stack[i];
            if (!_direction.Cameras.Has(camera))
            {
                camera = _names.Find(_ids[i]);
            }

            if (camera.IsNone || !_direction.Cameras.Has(camera))
            {
                if (i == _count - 1)
                {
                    liveLeft = true;
                }

                continue;
            }

            _stack[kept] = camera;
            _ids[kept] = _ids[i];
            kept++;
        }

        for (int i = kept; i < _count; i++)
        {
            _stack[i] = Entity.None;
            _ids[i] = EntityId.None;
        }

        _count = kept;
        if (liveLeft && _count > 0)
        {
            Begin(CameraTransition.Cut());
        }
    }

    private void Tell(CameraEventType type, Entity camera, int number)
    {
        if (_eventCount == _events.Length)
        {
            Array.Resize(ref _events, _eventCount * 2);
        }

        _events[_eventCount] = new CameraEvent(type, camera, number);
        _eventCount++;
    }
}
