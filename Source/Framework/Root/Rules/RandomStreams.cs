using System;
using System.Collections.Generic;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Rules;

/// <summary>
/// Named streams of seeded random numbers, saved with the game, so a loaded game rolls what it would have. A stream starts from the
/// game's seed mixed with its tag's name, so it rolls the same however the tags were numbered.
/// </summary>
public sealed class RandomStreams
{
    private readonly TagRegistry _tags;
    private readonly Dictionary<Tag, int> _slotOf = new Dictionary<Tag, int>();

    /// <summary>Each stream in an array of its own, so a reference held to one is good while others are added.</summary>
    private SeededRandom[][] _streams = new SeededRandom[8][];
    private Tag[] _streamTags = new Tag[8];
    private int _count;
    private ulong _seed;

    public RandomStreams(TagRegistry tags, ulong seed)
    {
        _tags = tags;
        _seed = seed;
    }

    public ulong Seed
    {
        get
        {
            return _seed;
        }
    }

    /// <summary>The stream, started on first use; roll from the reference so the stream moves on.</summary>
    public ref SeededRandom Get(Tag stream)
    {
        int slot;
        if (!_slotOf.TryGetValue(stream, out slot))
        {
            if (_count == _streams.Length)
            {
                Array.Resize(ref _streams, _count * 2);
                Array.Resize(ref _streamTags, _count * 2);
            }

            slot = _count;
            _count++;
            _slotOf.Add(stream, slot);
            _streamTags[slot] = stream;
            _streams[slot] = new SeededRandom[] { new SeededRandom(SeedOf(stream)) };
        }

        return ref _streams[slot][0];
    }

    /// <summary>
    /// Chance for one occasion, such as a try at a check, kept by nobody: the same for the same game, name and key whatever else was
    /// rolled before, so loading a save rolls it no other way.
    /// </summary>
    public SeededRandom Make(Tag name, ulong key)
    {
        EntityId mixed = new EntityId(SeedOf(name)).Combine(new EntityId(key));
        return new SeededRandom(mixed.Value);
    }

    /// <summary>A new game's seed: every stream starts again from it.</summary>
    public void Reseed(ulong seed)
    {
        _seed = seed;
        for (int i = 0; i < _count; i++)
        {
            _streams[i][0] = new SeededRandom(SeedOf(_streamTags[i]));
        }
    }

    internal int Count
    {
        get
        {
            return _count;
        }
    }

    internal Tag GetStreamTag(int slot)
    {
        return _streamTags[slot];
    }

    internal ulong GetState(int slot)
    {
        return _streams[slot][0].State;
    }

    private ulong SeedOf(Tag stream)
    {
        string name = _tags.GetName(stream);
        ulong hash = Hash(name);
        EntityId mixed = new EntityId(_seed).Combine(new EntityId(hash));
        return mixed.Value;
    }

    /// <summary>A name as a number that is the same on every run (FNV-1a over its characters).</summary>
    public static ulong Hash(string name)
    {
        ulong hash = 14695981039346656037UL;
        for (int i = 0; i < name.Length; i++)
        {
            hash ^= name[i];
            hash *= 1099511628211UL;
        }

        return hash;
    }
}
