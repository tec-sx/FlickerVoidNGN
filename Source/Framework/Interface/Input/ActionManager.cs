using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Graphics.Windowing;
using Straylight.Engine.Managers.Input;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Presentation.Direction;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.Input;

/// <summary>
/// What the player means, from what the devices did: actions named by tags and the bindings that drive them, the contexts that say
/// which actions are read now, holds and taps, listening for a key to bind, the player's own bindings, the keys' names for hints,
/// and the pointer with what is under it. The game runs it first in the frame; its map is laid out once into flat tables (a row an
/// action, its bindings side by side, a mask of read actions a context), so a frame's reading is a walk of them and a question
/// about an action is two array reads.
/// </summary>
public sealed class ActionManager : IDisposable
{
    public readonly Pointer Pointer;
    public readonly KeyHints Hints;
    public readonly UserBindings Bindings;

    private const int KeyWords = 4;
    private const int PadButtons = 16;
    private const int PadAxes = 6;
    private const int LeftAxes = (1 << (int)GamepadAxis.LeftX) | (1 << (int)GamepadAxis.LeftY);
    private const int RightAxes = (1 << (int)GamepadAxis.RightX) | (1 << (int)GamepadAxis.RightY);

    /// <summary>Pixels the mouse travels before it is the device used, and how many a second are forgotten, so a nudge or a drift is not a use.</summary>
    private const float MouseTravel = 8;
    private const float MouseForgotten = 20;


    private readonly InputManager _input;
    private readonly TagRegistry _tags;
    private readonly ResourceManager _resources;
    private readonly LogCategory _log;
    private readonly List<string> _problems;
    private readonly List<Tag> _missing;
    private readonly Action<string> _changed;
    private InputMap _map;
    private string? _mapPath;
    private bool _mapChanged;
    private int _mapVersion;
    private int _actionCount;
    private Tag[] _actions;
    private float[] _holds;
    private int[] _firstBindings;
    private int[] _bindingCounts;
    private InputBinding[] _bindings;
    private int _bindingCount;
    private PressRead[] _keys;
    private int _keyCount;
    private PressRead[] _buttons;
    private int _buttonCount;
    private PressRead[] _pads;
    private int _padCount;
    private InputBinding[] _analogs;
    private int[] _analogRows;
    private int _analogCount;
    private PressRead[] _readKeys;
    private int _readKeyCount;
    private PressRead[] _readButtons;
    private int _readButtonCount;
    private PressRead[] _readPads;
    private int _readPadCount;
    private InputBinding[] _readAnalogs;
    private int[] _readAnalogRows;
    private int _readAnalogCount;
    private ulong[] _down;
    private ulong[] _pressed;
    private Vector2[] _values;
    private Vector2[] _moved;
    private float _seconds;
    private ActionState[] _states;
    private int[] _rowsByTag;
    private int _words;
    private Tag[] _contexts;
    private int _contextCount;
    private ulong[] _contextActions;
    private int _world;
    private Tag[] _held;
    private int _heldCount;
    private ulong[] _read;
    private ulong[] _fresh;
    private int _captures;
    private bool _wasCaptured;
    private ActionEvent[] _events;
    private int _eventCount;
    private bool _listening;
    private InputBinding _heard;
    private readonly ulong[] _waitingKeys;
    private int _waitingButtons;
    private int _waitingPad;
    private int _waitingAxes;
    private bool _waiting;
    private InputDeviceType _device;
    private int _pad;
    private float _mouseTravel;
    private bool _disposed;

    public ActionManager(
        InputManager input,
        TagRegistry tags,
        TextManager texts,
        PhysicsManager? physics,
        DirectionManager? direction,
        ResourceManager resources,
        string? userBindingsFile,
        LogCategory log)
    {
        _input = input;
        _tags = tags;
        _resources = resources;
        _log = log;
        _problems = new List<string>();
        _missing = new List<Tag>();
        _map = new InputMap();
        _actions = Array.Empty<Tag>();
        _holds = Array.Empty<float>();
        _firstBindings = Array.Empty<int>();
        _bindingCounts = Array.Empty<int>();
        _bindings = Array.Empty<InputBinding>();
        _keys = Array.Empty<PressRead>();
        _buttons = Array.Empty<PressRead>();
        _pads = Array.Empty<PressRead>();
        _analogs = Array.Empty<InputBinding>();
        _analogRows = Array.Empty<int>();
        _readKeys = Array.Empty<PressRead>();
        _readButtons = Array.Empty<PressRead>();
        _readPads = Array.Empty<PressRead>();
        _readAnalogs = Array.Empty<InputBinding>();
        _readAnalogRows = Array.Empty<int>();
        _down = Array.Empty<ulong>();
        _pressed = Array.Empty<ulong>();
        _values = Array.Empty<Vector2>();
        _moved = Array.Empty<Vector2>();
        _states = Array.Empty<ActionState>();
        _rowsByTag = Array.Empty<int>();
        _contexts = Array.Empty<Tag>();
        _contextActions = Array.Empty<ulong>();
        _world = -1;
        _held = new Tag[8];
        _read = Array.Empty<ulong>();
        _fresh = Array.Empty<ulong>();
        _events = new ActionEvent[32];
        _waitingKeys = new ulong[KeyWords];
        Pointer = new Pointer(input, physics, direction);
        Bindings = new UserBindings(this, tags, resources, userBindingsFile);
        Hints = new KeyHints(this, input, texts);
        InputNames.Declare(texts);
        _changed = HandleChanged;
        _resources.Changed += _changed;
    }

    /// <summary>The map read now: the project's with the player's bindings in place. Change it through <see cref="Bindings"/>.</summary>
    public InputMap Map
    {
        get
        {
            return _map;
        }
    }

    /// <summary>Goes up each time the map read changes: loaded, read again or bound anew.</summary>
    public int MapVersion
    {
        get
        {
            return _mapVersion;
        }
    }

    /// <summary>The keyboard with the mouse, or a gamepad, whichever the player last used for an action.</summary>
    public InputDeviceType Device
    {
        get
        {
            return _device;
        }
    }

    /// <summary>How the pointer looks now: as the control under it asks, as the game asks over the world, and hidden while a gamepad is used.</summary>
    public CursorShape Cursor
    {
        get
        {
            if (_device == InputDeviceType.Gamepad)
            {
                return CursorShape.Hidden;
            }

            if (Pointer.IsOverInterface)
            {
                return Pointer.InterfaceShape;
            }

            return Pointer.Shape;
        }
    }

    /// <summary>Whose buttons the gamepad that drives the actions has.</summary>
    internal GamepadKind PadKind
    {
        get
        {
            ReadOnlySpan<GamepadInfo> pads = _input.Gamepads;
            for (int i = 0; i < pads.Length; i++)
            {
                if (pads[i].Index == _pad)
                {
                    return pads[i].Kind;
                }
            }

            return GamepadKind.Unknown;
        }
    }

    /// <summary>What befell the actions this frame, in the order the map lists them.</summary>
    public ReadOnlySpan<ActionEvent> Events
    {
        get
        {
            return new ReadOnlySpan<ActionEvent>(_events, 0, _eventCount);
        }
    }

    /// <summary>The innermost context held; none outside them all.</summary>
    public Tag Context
    {
        get
        {
            if (_heldCount == 0)
            {
                return Tag.None;
            }

            return _held[_heldCount - 1];
        }
    }

    /// <summary>The contexts held, outermost first.</summary>
    public ReadOnlySpan<Tag> Contexts
    {
        get
        {
            return new ReadOnlySpan<Tag>(_held, 0, _heldCount);
        }
    }

    /// <summary>Something has the keyboard, such as a text field: keys then drive no action.</summary>
    public bool KeyboardCaptured
    {
        get
        {
            return _captures > 0;
        }
    }

    public bool IsListening
    {
        get
        {
            return _listening;
        }
    }

    /// <summary>What was used first since <see cref="Listen"/>; none until something is.</summary>
    public InputBinding Heard
    {
        get
        {
            return _heard;
        }
    }

    /// <summary>
    /// The project's map, an <c>.slinput</c> path for the Resource Manager, with the player's bindings over it. One that can't be read
    /// throws <see cref="ResourceException"/>; the file is read again when it changes, and the map kept when it can't be read then.
    /// </summary>
    public void LoadMap(string path)
    {
        _mapPath = ResourcePath.Normalize(path);
        InputMap? project = ReadMap(_mapPath);
        if (project is null)
        {
            throw new ResourceException(_mapPath, "The game can't be played without its input map: " + _problems[0], null);
        }

        Apply(project);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsDown(Tag action)
    {
        int row = FindRow(action);
        return row >= 0 && _states[row].Down;
    }

    /// <summary>Pressed this frame, even if let go in the same frame.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool WasPressed(Tag action)
    {
        int row = FindRow(action);
        return row >= 0 && _states[row].Pressed;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool WasReleased(Tag action)
    {
        int row = FindRow(action);
        return row >= 0 && _states[row].Released;
    }

    /// <summary>Down for its hold or longer (for an action with no hold, down).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsHeld(Tag action)
    {
        int row = FindRow(action);
        return row >= 0 && _states[row].Held;
    }

    /// <summary>Seconds by the clock it has been down, from the frame after it was pressed; 0 while up.</summary>
    public float GetHeldSeconds(Tag action)
    {
        int row = FindRow(action);
        if (row < 0)
        {
            return 0;
        }

        return _states[row].Seconds;
    }

    /// <summary>The first number of <see cref="GetVector"/>: how far a press, a trigger or an axis drives it.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float GetValue(Tag action)
    {
        int row = FindRow(action);
        if (row < 0)
        {
            return 0;
        }

        return _states[row].Value.X;
    }

    /// <summary>How far it is held now, its keys, buttons and sticks added up: a way to walk. The mouse and the wheel are moved, not held: <see cref="GetMovement"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector2 GetVector(Tag action)
    {
        int row = FindRow(action);
        if (row < 0)
        {
            return Vector2.Zero;
        }

        return _states[row].Value;
    }

    /// <summary>
    /// How far it goes this frame, as a camera is turned by: what is held times the frame's seconds, so a binding's value is a
    /// second's way, and what the mouse and the wheel moved, whose value is a pixel's or a notch's. The same at every frame rate.
    /// </summary>
    public Vector2 GetMovement(Tag action)
    {
        int row = FindRow(action);
        if (row < 0)
        {
            return Vector2.Zero;
        }

        return (_values[row] * _seconds) + _moved[row];
    }

    /// <summary>Whether the action is read now: in the innermost context held, or outside them all in the world.</summary>
    public bool IsRead(Tag action)
    {
        int row = FindRow(action);
        return row >= 0 && IsReadRow(row);
    }

    public bool IsHeldContext(Tag context)
    {
        return FindHeld(context) >= 0;
    }

    /// <summary>Told true once by whatever takes the keyboard and false once as it gives it back, so several may have it at a time.</summary>
    public void CaptureKeyboard(bool captured)
    {
        if (captured)
        {
            _captures++;
        }
        else
        {
            _captures--;
        }
    }

    /// <summary>
    /// Holds a context innermost from now until it is popped or another is pushed; pushing one already held makes it innermost. Only
    /// its actions are read from now (none for a context the map lacks); a held action it does not read is released next frame, and one it begins to read with its
    /// key down is down, but not pressed until the key was let go. This frame's presses are spent on what pushed it.
    /// </summary>
    public void PushContext(Tag context)
    {
        int found = FindHeld(context);
        if (found >= 0)
        {
            RemoveHeld(found);
        }

        if (_heldCount == _held.Length)
        {
            Array.Resize(ref _held, _held.Length * 2);
        }

        _held[_heldCount] = context;
        _heldCount++;
        if (_actionCount > 0 && FindContextIndex(context) < 0 && !_missing.Contains(context))
        {
            _missing.Add(context);
            _log.Write(LogLevel.Warning, "The input map has no context " + _tags.GetName(context) + ", so no action is read while it is held.");
        }

        LayOutRead();
        SpendPresses();
    }

    /// <summary>Lets the context go, wherever it is among those held.</summary>
    public void PopContext(Tag context)
    {
        int found = FindHeld(context);
        if (found < 0)
        {
            return;
        }

        RemoveHeld(found);
        LayOutRead();
        SpendPresses();
    }

    /// <summary>
    /// Listens for the next key, mouse button or gamepad button pressed, trigger pulled or stick pushed half its way, or turn of the
    /// wheel, from the next frame on and whatever has the keyboard or the pointer, reading no action meanwhile; listening again forgets
    /// what was heard.
    /// </summary>
    public void Listen()
    {
        _listening = true;
        _heard = InputBinding.None;
        _waitingAxes = FindPushed();
    }

    /// <summary>Reads the actions again from the next frame, but not by the keys, buttons and axes down now, such as the one heard, until they are let go.</summary>
    public void StopListening()
    {
        _listening = false;
        _heard = InputBinding.None;
        for (int code = 1; code < 256; code++)
        {
            if (_input.IsDown((Key)code))
            {
                _waitingKeys[code >> 6] |= 1UL << code;
                _waiting = true;
            }
        }

        for (int code = 1; code < 8; code++)
        {
            if (_input.IsDown((MouseButton)code))
            {
                _waitingButtons |= 1 << code;
                _waiting = true;
            }
        }

        for (int code = 0; code < PadButtons; code++)
        {
            if (_input.IsDown((GamepadButton)code, _pad))
            {
                _waitingPad |= 1 << code;
                _waiting = true;
            }
        }

        _waitingAxes = FindPushed();
        _waiting |= _waitingAxes != 0;
    }

    /// <summary>
    /// First in the frame, after the Engine applied what the devices did: reads every action through its bindings, by the seconds of
    /// the clock (holds count while the game is paused), and tells what befell them in <see cref="Events"/>.
    /// </summary>
    public void Update(float seconds)
    {
        _eventCount = 0;
        Pointer.Advance();
        if (_mapChanged)
        {
            _mapChanged = false;
            Reload();
        }

        ChoosePad();
        ReadMouseTravel(seconds);
        if (_listening)
        {
            _waitingAxes &= FindPushed();
            if (_heard.IsNone)
            {
                _heard = FindUsed();
            }
        }

        if (_waiting)
        {
            ForgetLetGo();
        }

        bool captured = KeyboardCaptured;
        if (_wasCaptured && !captured)
        {
            Array.Fill(_fresh, ulong.MaxValue);
        }

        _wasCaptured = captured;
        Array.Clear(_down);
        Array.Clear(_pressed);
        Array.Clear(_values);
        Array.Clear(_moved);
        _seconds = seconds;
        if (!_listening)
        {
            if (!captured)
            {
                ReadKeys();
            }

            ReadButtons();
            ReadPads();
            ReadAnalogs(Pointer.IsOverInterface);
        }

        ActionState[] states = _states;
        for (int row = 0; row < _actionCount; row++)
        {
            ulong bit = 1UL << row;
            int word = row >> 6;
            bool down = (_down[word] & bit) != 0;
            bool pressed = (_pressed[word] & bit) != 0;
            ref ActionState state = ref states[row];
            state.Value = _values[row];

            // Most actions stay up from frame to frame: only last frame's release is cleared.
            if (!down && !pressed && !state.Down)
            {
                state.Pressed = false;
                state.Released = false;
                continue;
            }

            Advance(ref state, row, down, pressed, (_fresh[word] & bit) != 0, seconds);
        }

        Array.Clear(_fresh);
    }

    public void GetStatistics(ref InputStatistics statistics)
    {
        statistics.Actions = _actionCount;
        statistics.Bindings = _bindingCount;
        statistics.Contexts = _contextCount;
        statistics.ContextsHeld = _heldCount;
        statistics.Events = _eventCount;
        statistics.Casts = Pointer.Casts;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _resources.Changed -= _changed;
    }

    /// <summary>The action's row in the tables; -1 for an action the map lacks.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal int FindRow(Tag action)
    {
        int index = action.Index;
        if ((uint)index >= (uint)_rowsByTag.Length)
        {
            return -1;
        }

        return _rowsByTag[index];
    }

    internal int ActionCount
    {
        get
        {
            return _actionCount;
        }
    }

    internal ReadOnlySpan<InputBinding> GetBindings(int row)
    {
        return new ReadOnlySpan<InputBinding>(_bindings, _firstBindings[row], _bindingCounts[row]);
    }

    /// <summary>Lays the map out into the tables, keeping each action's state across by its tag, so a key held through a rebinding stays held.</summary>
    internal void Apply(InputMap map)
    {
        ActionState[] oldStates = _states;
        int[] oldRows = _rowsByTag;
        List<ActionBindings> actions = map.Actions;
        int count = actions.Count;
        int bindingCount = 0;
        int largestTag = 0;
        for (int i = 0; i < count; i++)
        {
            bindingCount += actions[i].Bindings.Count;
            largestTag = Math.Max(largestTag, actions[i].Action.Index);
        }

        Tag[] tags = new Tag[count];
        float[] holds = new float[count];
        int[] firsts = new int[count];
        int[] counts = new int[count];
        InputBinding[] bindings = new InputBinding[bindingCount];
        ActionState[] states = new ActionState[count];
        int[] rows = new int[largestTag + 1];
        Array.Fill(rows, -1);
        int next = 0;
        for (int row = 0; row < count; row++)
        {
            ActionBindings action = actions[row];
            tags[row] = action.Action;
            holds[row] = action.Hold;
            firsts[row] = next;
            counts[row] = action.Bindings.Count;
            for (int b = 0; b < action.Bindings.Count; b++)
            {
                bindings[next] = action.Bindings[b];
                next++;
            }

            rows[action.Action.Index] = row;
            int index = action.Action.Index;
            if (index < oldRows.Length && oldRows[index] >= 0)
            {
                states[row] = oldStates[oldRows[index]];
            }
        }

        int keyCount = 0;
        int buttonCount = 0;
        int padCount = 0;
        int analogCount = 0;
        for (int b = 0; b < bindingCount; b++)
        {
            BindingKindType kind = bindings[b].Kind;
            if (kind == BindingKindType.Key)
            {
                keyCount++;
            }
            else if (kind == BindingKindType.MouseButton)
            {
                buttonCount++;
            }
            else if (kind == BindingKindType.GamepadButton)
            {
                padCount++;
            }
            else
            {
                analogCount++;
            }
        }

        PressRead[] keys = new PressRead[keyCount];
        PressRead[] buttons = new PressRead[buttonCount];
        PressRead[] pads = new PressRead[padCount];
        InputBinding[] analogs = new InputBinding[analogCount];
        int[] analogRows = new int[analogCount];
        keyCount = 0;
        buttonCount = 0;
        padCount = 0;
        analogCount = 0;
        for (int row = 0; row < count; row++)
        {
            int end = firsts[row] + counts[row];
            for (int b = firsts[row]; b < end; b++)
            {
                InputBinding binding = bindings[b];
                PressRead press = new PressRead(row, binding.Code, binding.Value);
                if (binding.Kind == BindingKindType.Key)
                {
                    keys[keyCount] = press;
                    keyCount++;
                }
                else if (binding.Kind == BindingKindType.MouseButton)
                {
                    buttons[buttonCount] = press;
                    buttonCount++;
                }
                else if (binding.Kind == BindingKindType.GamepadButton)
                {
                    pads[padCount] = press;
                    padCount++;
                }
                else
                {
                    analogs[analogCount] = binding;
                    analogRows[analogCount] = row;
                    analogCount++;
                }
            }
        }

        int words = (count + 63) >> 6;
        List<InputContext> contexts = map.Contexts;
        Tag[] contextTags = new Tag[contexts.Count];
        ulong[] masks = new ulong[contexts.Count * words];
        int world = -1;
        for (int c = 0; c < contexts.Count; c++)
        {
            InputContext context = contexts[c];
            contextTags[c] = context.Context;
            if (context.Context == map.World)
            {
                world = c;
            }

            for (int a = 0; a < context.Actions.Count; a++)
            {
                int index = context.Actions[a].Index;
                if (index < rows.Length && rows[index] >= 0)
                {
                    int row = rows[index];
                    masks[(c * words) + (row >> 6)] |= 1UL << row;
                }
            }
        }

        _map = map;
        _actionCount = count;
        _actions = tags;
        _holds = holds;
        _firstBindings = firsts;
        _bindingCounts = counts;
        _bindings = bindings;
        _bindingCount = bindingCount;
        _keys = keys;
        _keyCount = keyCount;
        _buttons = buttons;
        _buttonCount = buttonCount;
        _pads = pads;
        _padCount = padCount;
        _analogs = analogs;
        _analogRows = analogRows;
        _analogCount = analogCount;
        _readKeys = new PressRead[keyCount];
        _readButtons = new PressRead[buttonCount];
        _readPads = new PressRead[padCount];
        _readAnalogs = new InputBinding[analogCount];
        _readAnalogRows = new int[analogCount];
        _down = new ulong[words];
        _pressed = new ulong[words];
        _values = new Vector2[count];
        _moved = new Vector2[count];
        _states = states;
        _rowsByTag = rows;
        _words = words;
        _contexts = contextTags;
        _contextCount = contexts.Count;
        _contextActions = masks;
        _world = world;
        if (map.World.IsNone)
        {
            _world = -2;
        }

        _read = new ulong[words];
        _fresh = new ulong[words];
        LayOutRead();
        _mapVersion++;
    }

    // The read mask: the innermost context's actions; outside every context the world's, or every action when the map names none.
    // A context the map lacks, or a world it names but does not list, reads nothing.
    private void LayOutRead()
    {
        for (int word = 0; word < _words; word++)
        {
            _fresh[word] |= ~_read[word];
        }

        int context = _world;
        if (_heldCount > 0)
        {
            context = FindContextIndex(_held[_heldCount - 1]);
        }

        if (context == -2)
        {
            Array.Fill(_read, ulong.MaxValue);
        }
        else if (context < 0)
        {
            Array.Clear(_read);
        }
        else
        {
            Array.Copy(_contextActions, context * _words, _read, 0, _words);
        }

        _readKeyCount = Gather(_keys, _keyCount, _readKeys);
        _readButtonCount = Gather(_buttons, _buttonCount, _readButtons);
        _readPadCount = Gather(_pads, _padCount, _readPads);
        _readAnalogCount = 0;
        for (int i = 0; i < _analogCount; i++)
        {
            if (IsReadRow(_analogRows[i]))
            {
                _readAnalogs[_readAnalogCount] = _analogs[i];
                _readAnalogRows[_readAnalogCount] = _analogRows[i];
                _readAnalogCount++;
            }
        }
    }

    /// <summary>Copies the bindings of the actions read now side by side, so a frame walks only those.</summary>
    private int Gather(PressRead[] all, int count, PressRead[] into)
    {
        int gathered = 0;
        for (int i = 0; i < count; i++)
        {
            if (IsReadRow(all[i].Row))
            {
                into[gathered] = all[i];
                gathered++;
            }
        }

        return gathered;
    }

    private int FindContextIndex(Tag context)
    {
        for (int i = 0; i < _contextCount; i++)
        {
            if (_contexts[i] == context)
            {
                return i;
            }
        }

        return -1;
    }

    private int FindHeld(Tag context)
    {
        for (int i = 0; i < _heldCount; i++)
        {
            if (_held[i] == context)
            {
                return i;
            }
        }

        return -1;
    }

    private void RemoveHeld(int index)
    {
        _heldCount--;
        Array.Copy(_held, index + 1, _held, index, _heldCount - index);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsReadRow(int row)
    {
        return (_read[row >> 6] & (1UL << row)) != 0;
    }

    // Each kind of binding in a tight loop of its own over a packed array of the actions read now (gathered when the contexts or the
    // map change): a key's two bits, a button's two bits, then what moves.
    private void ReadKeys()
    {
        InputManager input = _input;
        PressRead[] keys = _readKeys;
        bool pressedAny = false;
        for (int i = 0; i < _readKeyCount; i++)
        {
            ref readonly PressRead binding = ref keys[i];
            int row = binding.Row;
            ulong bit = 1UL << row;
            int word = row >> 6;
            int code = binding.Code;
            if (_waiting && (_waitingKeys[code >> 6] & (1UL << code)) != 0)
            {
                continue;
            }

            Key key = (Key)code;
            if (input.IsDown(key))
            {
                _down[word] |= bit;
                _values[row] += binding.Value;
            }

            if (input.WasPressed(key))
            {
                _pressed[word] |= bit;
                pressedAny = true;
            }
        }

        if (pressedAny)
        {
            _device = InputDeviceType.Keyboard;
        }
    }

    private void ReadButtons()
    {
        InputManager input = _input;
        PressRead[] buttons = _readButtons;
        bool pressedAny = false;
        for (int i = 0; i < _readButtonCount; i++)
        {
            ref readonly PressRead binding = ref buttons[i];
            int row = binding.Row;
            ulong bit = 1UL << row;
            int word = row >> 6;
            if (((_waitingButtons | Pointer.InterfaceButtons) & (1 << binding.Code)) != 0)
            {
                continue;
            }

            MouseButton button = (MouseButton)binding.Code;
            if (input.IsDown(button))
            {
                _down[word] |= bit;
                _values[row] += binding.Value;
            }

            if (input.WasPressed(button))
            {
                _pressed[word] |= bit;
                pressedAny = true;
            }
        }

        if (pressedAny)
        {
            _device = InputDeviceType.Keyboard;
        }
    }

    private void ReadPads()
    {
        InputManager input = _input;
        PressRead[] pads = _readPads;
        bool pressedAny = false;
        for (int i = 0; i < _readPadCount; i++)
        {
            ref readonly PressRead binding = ref pads[i];
            int row = binding.Row;
            ulong bit = 1UL << row;
            int word = row >> 6;
            if ((_waitingPad & (1 << binding.Code)) != 0)
            {
                continue;
            }

            GamepadButton button = (GamepadButton)binding.Code;
            if (input.IsDown(button, _pad))
            {
                _down[word] |= bit;
                _values[row] += binding.Value;
            }

            if (input.WasPressed(button, _pad))
            {
                _pressed[word] |= bit;
                pressedAny = true;
            }
        }

        if (pressedAny)
        {
            _device = InputDeviceType.Gamepad;
        }
    }

    // The gamepad used last drives the actions: another takes its place as something on it is pressed or pushed.
    private void ChoosePad()
    {
        ReadOnlySpan<GamepadInfo> pads = _input.Gamepads;
        for (int i = 0; i < pads.Length; i++)
        {
            int pad = pads[i].Index;
            if (pad == _pad)
            {
                continue;
            }

            bool used = false;
            for (int code = 0; code < PadButtons; code++)
            {
                used |= _input.WasPressed((GamepadButton)code, pad);
            }

            for (int code = 0; code < PadAxes; code++)
            {
                used |= MathF.Abs(_input.GetAxis((GamepadAxis)code, pad)) > InputBinding.HalfTravel;
            }

            if (used && !IsPadHeld())
            {
                _pad = pad;
                return;
            }
        }
    }

    private bool IsPadHeld()
    {
        for (int code = 0; code < PadButtons; code++)
        {
            if (_input.IsDown((GamepadButton)code, _pad))
            {
                return true;
            }
        }

        return FindPushed() != 0;
    }

    // The keyboard's side takes over from the gamepad once the mouse was really moved, and never while the gamepad is held.
    private void ReadMouseTravel(float seconds)
    {
        if (_device == InputDeviceType.Keyboard)
        {
            return;
        }

        _mouseTravel = MathF.Max(_mouseTravel - (MouseForgotten * seconds), 0) + _input.MouseDelta.Length();
        if (_mouseTravel <= MouseTravel)
        {
            return;
        }

        _mouseTravel = 0;
        if (!IsPadHeld())
        {
            _device = InputDeviceType.Keyboard;
        }
    }

    /// <summary>A bit for each axis of the gamepad past half its way, either way.</summary>
    private int FindPushed()
    {
        int pushed = 0;
        for (int code = 0; code < PadAxes; code++)
        {
            if (MathF.Abs(_input.GetAxis((GamepadAxis)code, _pad)) > InputBinding.HalfTravel)
            {
                pushed |= 1 << code;
            }
        }

        return pushed;
    }

    // The mouse's movement and wheel, the axes and the sticks: few, so one loop by kind; an axis or a stick past its travel is down.
    private void ReadAnalogs(bool pointerTaken)
    {
        InputManager input = _input;
        for (int i = 0; i < _readAnalogCount; i++)
        {
            int row = _readAnalogRows[i];
            ulong bit = 1UL << row;
            int word = row >> 6;
            ref readonly InputBinding binding = ref _readAnalogs[i];
            switch (binding.Kind)
            {
                case BindingKindType.MouseMovement:
                    _moved[row] += input.MouseDelta * binding.Value;
                    break;
                case BindingKindType.Scroll:
                    if (!pointerTaken)
                    {
                        _moved[row] += binding.Value * input.ScrollDelta;
                    }

                    break;
                case BindingKindType.GamepadAxis:
                {
                    if ((_waitingAxes & (1 << binding.Code)) != 0)
                    {
                        break;
                    }

                    float amount = input.GetAxis((GamepadAxis)binding.Code, _pad);
                    _values[row] += binding.Value * amount;
                    if (amount > binding.Travel)
                    {
                        _down[word] |= bit;
                        _device = InputDeviceType.Gamepad;
                    }

                    break;
                }

                case BindingKindType.GamepadStick:
                {
                    GamepadStick read = GamepadStick.Left;
                    int axes = LeftAxes;
                    if (binding.Code == (byte)GamepadStickType.Right)
                    {
                        read = GamepadStick.Right;
                        axes = RightAxes;
                    }

                    if ((_waitingAxes & axes) != 0)
                    {
                        break;
                    }

                    Vector2 pushed = input.GetStick(read, _pad);
                    Vector2 stick = new Vector2(pushed.X, -pushed.Y);
                    _values[row] += stick * binding.Value;
                    if (stick.LengthSquared() > binding.Travel * binding.Travel)
                    {
                        _down[word] |= bit;
                        _device = InputDeviceType.Gamepad;
                    }

                    break;
                }
            }
        }
    }

    // A press is a rise, or a press and a release within the frame; a hold is reached by the seconds counted from the frame after.
    // What was down before the action began to be read is quiet: down, and nothing more until it was let go.
    private void Advance(ref ActionState state, int row, bool down, bool pressed, bool fresh, float seconds)
    {
        bool was = state.Down;
        if (!was)
        {
            state.Quiet = fresh && down && !pressed;
        }

        if (state.Quiet)
        {
            if (!pressed)
            {
                state.Down = down;
                state.Quiet = down;
                return;
            }

            state.Quiet = false;
            was = false;
        }

        bool rose = !was && (down || pressed);
        bool fell = (was && !down) || (rose && !down);
        float hold = _holds[row];
        state.Pressed = rose;
        state.Released = fell;
        if (rose)
        {
            state.Seconds = 0;
            AddEvent(row, ActionPhaseType.Pressed);
        }
        else if (down)
        {
            state.Seconds += seconds;
        }

        if (down && !state.Held && state.Seconds >= hold)
        {
            state.Held = true;
            if (hold > 0)
            {
                AddEvent(row, ActionPhaseType.Held);
            }
        }

        if (fell)
        {
            AddEvent(row, ActionPhaseType.Released);
            if (hold > 0 && !state.Held)
            {
                AddEvent(row, ActionPhaseType.Tapped);
            }

            state.Held = false;
            state.Seconds = 0;
        }

        state.Down = down;
    }

    private void SpendPresses()
    {
        for (int row = 0; row < _actionCount; row++)
        {
            _states[row].Pressed = false;
        }
    }

    private void AddEvent(int row, ActionPhaseType phase)
    {
        if (_eventCount == _events.Length)
        {
            GrowEvents();
        }

        _events[_eventCount] = new ActionEvent(_actions[row], phase);
        _eventCount++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void GrowEvents()
    {
        Array.Resize(ref _events, _events.Length * 2);
    }

    private InputBinding FindUsed()
    {
        ReadOnlySpan<InputEvent> events = _input.FrameEvents;
        for (int i = 0; i < events.Length; i++)
        {
            ref readonly InputEvent item = ref events[i];
            if (item.Type == InputEventType.KeyDown && item.Code != 0 && _input.WasPressed((Key)item.Code))
            {
                return InputBinding.OfKey((Key)item.Code);
            }

            if (item.Type == InputEventType.ButtonDown)
            {
                return InputBinding.OfMouseButton((MouseButton)item.Code);
            }

            if (item.Type == InputEventType.GamepadButtonDown && item.Device == _pad)
            {
                return InputBinding.OfGamepadButton((GamepadButton)item.Code);
            }

            if (item.Type == InputEventType.Scrolled && item.X != 0)
            {
                return InputBinding.OfScroll(Vector2.UnitX);
            }
        }

        int pushed = FindPushed() & ~_waitingAxes;
        if ((pushed & (1 << (int)GamepadAxis.LeftTrigger)) != 0)
        {
            return InputBinding.OfGamepadAxis(GamepadAxis.LeftTrigger, Vector2.UnitX);
        }

        if ((pushed & (1 << (int)GamepadAxis.RightTrigger)) != 0)
        {
            return InputBinding.OfGamepadAxis(GamepadAxis.RightTrigger, Vector2.UnitX);
        }

        if ((pushed & LeftAxes) != 0)
        {
            return InputBinding.OfGamepadStick(GamepadStickType.Left, Vector2.One);
        }

        if (pushed != 0)
        {
            return InputBinding.OfGamepadStick(GamepadStickType.Right, Vector2.One);
        }

        return InputBinding.None;
    }

    private void ForgetLetGo()
    {
        bool waiting = false;
        for (int word = 0; word < KeyWords; word++)
        {
            ulong bits = _waitingKeys[word];
            while (bits != 0)
            {
                int bit = BitOperations.TrailingZeroCount(bits);
                bits &= bits - 1;
                int code = (word << 6) + bit;
                if (!_input.IsDown((Key)code))
                {
                    _waitingKeys[word] &= ~(1UL << bit);
                }
            }

            waiting |= _waitingKeys[word] != 0;
        }

        for (int code = 1; code < 8; code++)
        {
            if ((_waitingButtons & (1 << code)) != 0 && !_input.IsDown((MouseButton)code))
            {
                _waitingButtons &= ~(1 << code);
            }
        }

        for (int code = 0; code < PadButtons; code++)
        {
            if ((_waitingPad & (1 << code)) != 0 && !_input.IsDown((GamepadButton)code, _pad))
            {
                _waitingPad &= ~(1 << code);
            }
        }

        _waitingAxes &= FindPushed();
        _waiting = waiting || _waitingButtons != 0 || _waitingPad != 0 || _waitingAxes != 0;
    }

    private void Reload()
    {
        InputMap? project = ReadMap(_mapPath!);
        if (project is null || project.Actions.Count == 0)
        {
            _log.Write(LogLevel.Warning, _mapPath + " reads no action now, so the actions stay as they were.");
            return;
        }

        Apply(project);
    }

    /// <summary>The project's map with the player's bindings in place, its problems told; null when the project's can't be read.</summary>
    private InputMap? ReadMap(string path)
    {
        _problems.Clear();
        InputMap? map = null;
        try
        {
            string json = _resources.ReadText(path);
            map = InputMap.Read(json, path, _tags, _problems);
        }
        catch (Exception exception) when (exception is IOException || exception is ResourceException || exception is UnauthorizedAccessException)
        {
            _problems.Add(path + " could not be read: " + exception.Message);
        }

        if (map is not null)
        {
            map = Bindings.Load(map, _problems);
        }

        for (int i = 0; i < _problems.Count; i++)
        {
            _log.Write(LogLevel.Warning, _problems[i]);
        }

        return map;
    }

    private void HandleChanged(string path)
    {
        if (_mapPath is not null && ResourcePath.Comparer.Equals(path, _mapPath))
        {
            _mapChanged = true;
        }
    }

    /// <summary>A key or a button read for an action: its row, its number and the value it adds while down, in sixteen bytes.</summary>
    private readonly struct PressRead
    {
        public readonly Vector2 Value;
        public readonly int Row;
        public readonly int Code;

        public PressRead(int row, int code, Vector2 value)
        {
            Value = value;
            Row = row;
            Code = code;
        }
    }

    private struct ActionState
    {
        public Vector2 Value;
        public float Seconds;
        public bool Down;
        public bool Pressed;
        public bool Released;
        public bool Held;
        public bool Quiet;
    }
}
