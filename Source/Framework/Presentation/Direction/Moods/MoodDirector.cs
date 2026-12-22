using System;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;

namespace Straylight.Framework.Presentation.Direction.Moods;

/// <summary>
/// Builds the frame's mood from layers over the Engine's defaults, lowest priority first, each its weight of the way, and the lens
/// of the camera shown over them all. Whoever lays a layer owns it: a mood file read once, or one made in code whose values its
/// writer changes and then marks (<see cref="MarkChanged"/>), as the world's light over the day is. A changed lens blends
/// from what was shown over the seconds given; a layer's weight moves to its new one over its seconds, and a removed layer fades
/// out first. Nothing is built in a frame where nothing could have changed. Pattern: Layers.
/// </summary>
public sealed class MoodDirector
{
    /// <summary>The world's light of the hour, lowest.</summary>
    public const int WorldPriority = 0;
    public const int ScenePriority = 100;
    public const int AreaPriority = 200;
    public const int StoryPriority = 300;

    /// <summary>A camera's own mood, under its lens.</summary>
    public const int CameraPriority = 400;

    /// <summary>The mood shown, the Engine's object the main view draws with, filled in place.</summary>
    public readonly LightingMood Current = new LightingMood();

    private readonly MoodSample _defaults = MoodSample.CreateDefaults();
    private readonly MoodSample _work = new MoodSample();
    private readonly MoodSample _from = new MoodSample();
    private readonly MoodSample _shown = new MoodSample();
    private Lens? _lens;
    private MoodFile? _top;
    private MoodFile?[] _moods = new MoodFile?[8];
    private float[] _weights = new float[8];
    private float[] _targets = new float[8];
    private float[] _rates = new float[8];
    private int[] _priorities = new int[8];
    private long[] _orders = new long[8];
    private uint[] _generations = new uint[8];
    private bool[] _removing = new bool[8];
    private int[] _sorted = new int[8];
    private int _sortedCount;
    private int _layerCount;
    private bool _sortDirty;
    private long _nextOrder;
    private float _blend = 1;
    private float _blendRate;
    private bool _dirty = true;
    private long _builds;

    public MoodDirector()
    {
        _shown.CopyFrom(_defaults);
        MoodValues.Write(_shown, Current);
    }

    public Lens? Lens
    {
        get
        {
            return _lens;
        }
    }

    /// <summary>The layers laid, fading ones too.</summary>
    public int LayerCount
    {
        get
        {
            return _layerCount;
        }
    }

    /// <summary>Whether a change of lens is still blending in.</summary>
    public bool IsBlending
    {
        get
        {
            return _blend < 1;
        }
    }

    /// <summary>The mood shown, as the row of numbers it was built in.</summary>
    public MoodSample Shown
    {
        get
        {
            return _shown;
        }
    }

    /// <summary>How many times the mood was built; a frame where nothing could change builds none.</summary>
    public long Builds
    {
        get
        {
            return _builds;
        }
    }

    /// <summary>The lens of the camera shown, over every layer; none leaves the layers as they are.</summary>
    public void SetLens(Lens? lens, float seconds)
    {
        if (ReferenceEquals(lens, _lens))
        {
            return;
        }

        _lens = lens;
        StartBlend(seconds);
    }

    /// <summary>A mood laid over every layer and the lens at once, such as the editor's View tab or a game started with <c>--mood</c>; null for none.</summary>
    public MoodFile? Top
    {
        get { return _top; }
        set
        {
            if (ReferenceEquals(value, _top))
            {
                return;
            }

            _top = value;
            _dirty = true;
        }
    }

    /// <summary>
    /// Lays a mood over the others, from no weight to <paramref name="weight"/> over the seconds; of two at one priority the later
    /// lies over the earlier.
    /// </summary>
    public MoodLayerHandle AddLayer(MoodFile mood, float weight, int priority, float seconds)
    {
        int slot = FindFreeSlot();
        _moods[slot] = mood;
        _priorities[slot] = priority;
        _orders[slot] = _nextOrder;
        _nextOrder++;
        _removing[slot] = false;
        _weights[slot] = 0;
        SetTarget(slot, weight, seconds);
        _layerCount++;
        _sortDirty = true;
        _dirty = true;
        return new MoodLayerHandle(slot, _generations[slot]);
    }

    /// <summary>Moves the layer's weight to the new one over the seconds.</summary>
    public void SetWeight(MoodLayerHandle layer, float weight, float seconds)
    {
        if (!IsLayer(layer) || _removing[layer.Slot])
        {
            return;
        }

        SetTarget(layer.Slot, weight, seconds);
        _dirty = true;
    }

    /// <summary>Fades the layer out over the seconds, then takes it away; its handle is stale at once.</summary>
    public void RemoveLayer(MoodLayerHandle layer, float seconds)
    {
        if (!IsLayer(layer))
        {
            return;
        }

        int slot = layer.Slot;
        _removing[slot] = true;
        _generations[slot]++;
        if (_generations[slot] == 0)
        {
            _generations[slot] = 1;
        }

        SetTarget(slot, 0, seconds);
        _dirty = true;
    }

    public bool IsLayer(MoodLayerHandle layer)
    {
        return !layer.IsNone && layer.Slot < _moods.Length && _moods[layer.Slot] is not null && _generations[layer.Slot] == layer.Generation && !_removing[layer.Slot];
    }

    /// <summary>The weight the layer has now; 0 for a stale handle.</summary>
    public float GetWeight(MoodLayerHandle layer)
    {
        if (!IsLayer(layer))
        {
            return 0;
        }

        return _weights[layer.Slot];
    }

    public MoodFile? GetMood(MoodLayerHandle layer)
    {
        if (!IsLayer(layer))
        {
            return null;
        }

        return _moods[layer.Slot];
    }

    /// <summary>The weight the layer is going to.</summary>
    public float GetTargetWeight(MoodLayerHandle layer)
    {
        if (!IsLayer(layer))
        {
            return 0;
        }

        return _targets[layer.Slot];
    }

    public int GetPriority(MoodLayerHandle layer)
    {
        if (!IsLayer(layer))
        {
            return 0;
        }

        return _priorities[layer.Slot];
    }

    /// <summary>Takes every layer away at once and forgets the lens.</summary>
    public void Clear()
    {
        for (int slot = 0; slot < _moods.Length; slot++)
        {
            if (_moods[slot] is not null)
            {
                FreeSlot(slot);
            }
        }

        _sortedCount = 0;
        _layerCount = 0;
        _lens = null;
        _blend = 1;
        _dirty = true;
    }

    /// <summary>
    /// Once a frame: the layers' weights move on, and the mood is built and written into <see cref="Current"/> when anything could
    /// have changed it. True when it was.
    /// </summary>
    public bool Update(float seconds)
    {
        bool ramping = MoveWeights(seconds);
        if (!_dirty && !ramping && _blend >= 1)
        {
            return false;
        }

        _dirty = false;
        if (_sortDirty)
        {
            Sort();
        }

        Build();
        if (_blend < 1)
        {
            _blend = MathF.Min(1, _blend + (_blendRate * seconds));
            float eased = _blend * _blend * (3 - (2 * _blend));
            _shown.Blend(_from, _work, eased);
        }
        else
        {
            _shown.CopyFrom(_work);
        }

        MoodValues.Write(_shown, Current);
        _builds++;
        return true;
    }

    /// <summary>A layer's writer changed the values of its mood: the next update builds the mood again.</summary>
    public void MarkChanged()
    {
        _dirty = true;
    }

    private void Build()
    {
        _work.CopyFrom(_defaults);
        for (int i = 0; i < _sortedCount; i++)
        {
            int slot = _sorted[i];
            _moods[slot]!.Blend(_work, _weights[slot]);
        }

        if (_lens is not null)
        {
            _lens.Apply(_work);
        }

        if (_top is not null)
        {
            _top.Blend(_work, 1);
        }
    }

    private void StartBlend(float seconds)
    {
        _dirty = true;
        if (seconds <= 0)
        {
            _blend = 1;
            return;
        }

        _from.CopyFrom(_shown);
        _blend = 0;
        _blendRate = 1 / seconds;
    }

    private void SetTarget(int slot, float weight, float seconds)
    {
        _targets[slot] = Math.Clamp(weight, 0, 1);
        if (seconds <= 0)
        {
            _weights[slot] = _targets[slot];
            _rates[slot] = 0;
            return;
        }

        _rates[slot] = MathF.Abs(_targets[slot] - _weights[slot]) / seconds;
    }

    // True while any weight is still on its way.
    private bool MoveWeights(float seconds)
    {
        bool moving = false;
        for (int slot = 0; slot < _moods.Length; slot++)
        {
            if (_moods[slot] is null)
            {
                continue;
            }

            float weight = _weights[slot];
            float target = _targets[slot];
            if (weight != target)
            {
                moving = true;
                float step = _rates[slot] * seconds;
                if (weight < target)
                {
                    weight = MathF.Min(target, weight + step);
                }
                else
                {
                    weight = MathF.Max(target, weight - step);
                }

                _weights[slot] = weight;
            }

            if (_removing[slot] && weight <= 0)
            {
                FreeSlot(slot);
                _layerCount--;
                _sortDirty = true;
                moving = true;
            }
        }

        return moving;
    }

    private void Sort()
    {
        _sortDirty = false;
        _sortedCount = 0;
        for (int slot = 0; slot < _moods.Length; slot++)
        {
            if (_moods[slot] is null)
            {
                continue;
            }

            int at = _sortedCount;
            while (at > 0 && IsAbove(_sorted[at - 1], slot))
            {
                _sorted[at] = _sorted[at - 1];
                at--;
            }

            _sorted[at] = slot;
            _sortedCount++;
        }
    }

    private bool IsAbove(int slot, int other)
    {
        if (_priorities[slot] != _priorities[other])
        {
            return _priorities[slot] > _priorities[other];
        }

        return _orders[slot] > _orders[other];
    }

    private int FindFreeSlot()
    {
        for (int slot = 0; slot < _moods.Length; slot++)
        {
            if (_moods[slot] is null)
            {
                if (_generations[slot] == 0)
                {
                    _generations[slot] = 1;
                }

                return slot;
            }
        }

        int free = _moods.Length;
        int size = free * 2;
        Array.Resize(ref _moods, size);
        Array.Resize(ref _weights, size);
        Array.Resize(ref _targets, size);
        Array.Resize(ref _rates, size);
        Array.Resize(ref _priorities, size);
        Array.Resize(ref _orders, size);
        Array.Resize(ref _generations, size);
        Array.Resize(ref _removing, size);
        Array.Resize(ref _sorted, size);
        _generations[free] = 1;
        return free;
    }

    private void FreeSlot(int slot)
    {
        _moods[slot] = null;
        _removing[slot] = false;
        _weights[slot] = 0;
        _targets[slot] = 0;
        _generations[slot]++;
        if (_generations[slot] == 0)
        {
            _generations[slot] = 1;
        }
    }
}
