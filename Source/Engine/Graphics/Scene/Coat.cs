using System;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Graphics.Scene;

/// <summary>
/// How much of each layer of paint lies where on a thing: amounts at the corners of small cells, kept in bricks of
/// <see cref="CellsAcross"/> by <see cref="CellsAcross"/> cells, <see cref="CellsDeep"/> deep, only where paint is, and apart for each
/// of the six ways a surface faces, so the two faces of a thin wall are painted apart. Read and written through the Resource Manager
/// as a <c>.slcoat</c> file.
/// </summary>
public sealed class Coat : IDisposable
{
    public const string Extension = ".slcoat";

    /// <summary>The most layers a coat has, numbered from 1; a later one lies over an earlier.</summary>
    public const int MostLayers = 15;

    /// <summary>The most layers that lie in one brick.</summary>
    public const int BrickLayers = 4;

    /// <summary>The ways a surface faces: along x, against x, along y, against y, along z and against z.</summary>
    public const int Sides = 6;

    public const int CellsAcross = 8;
    public const int CellsDeep = 2;

    /// <summary>The corners of a brick's cells; those on its border are kept by the brick beside it too.</summary>
    public const int CornersAcross = CellsAcross + 1;
    public const int CornersDeep = CellsDeep + 1;
    public const int BrickCorners = CornersAcross * CornersAcross * CornersDeep;
    public const int BrickBytes = BrickCorners * BrickLayers;

    public const int MostBricks = ushort.MaxValue;

    public const float DefaultCell = 0.1f;

    /// <summary>
    /// How far the cells stand off the thing's origin, in cells: walls stand at round numbers of centimetres, and there a surface on
    /// the border between two bricks would be painted in either, by the last bit of its place.
    /// </summary>
    public const float Offset = 0.35f;

    // "SLCT".
    private const uint Magic = 0x54434C53;
    private const int FileVersion = 1;
    private const uint NoValue = uint.MaxValue;
    private const int LeastSlots = 64;

    // How many slots a brick has to be found in: a search then ends after one and a quarter on average.
    private const int SlotsPerBrick = 4;

    /// <summary>The size of a cell, in metres of the thing as it stood when it was first painted.</summary>
    public readonly float Cell;

    /// <summary>The thing's size in the world when it was first painted; paint stretches with a thing that is made larger later.</summary>
    public readonly Vector3 Scale;

    // Where a key's brick is: the key in the low half; in the high half the brick's number and, above it, its layers, 4 bits each.
    private ulong[] _slots;
    private int _shift;

    private uint[] _keys = Array.Empty<uint>();
    private ushort[] _layers = Array.Empty<ushort>();
    private uint[] _samples = Array.Empty<uint>();
    private bool[] _changed = Array.Empty<bool>();
    private int _count;
    private uint _changes;

    private Bounds _box = Bounds.Empty;
    private bool _boxIsOld;

    private GpuBuffer? _buffer;
    private bool _slotsChanged = true;
    private uint _sent;

    public Coat()
        : this(DefaultCell, Vector3.One)
    {
    }

    public Coat(float cell, Vector3 scale)
    {
        Cell = cell;
        Scale = scale;
        _slots = MakeSlots(LeastSlots);
        _shift = GetShift(LeastSlots);
    }

    /// <summary>How many bricks it has.</summary>
    public int Count
    {
        get { return _count; }
    }

    /// <summary>Another number after each change.</summary>
    public uint Changes
    {
        get { return _changes; }
    }

    /// <summary>
    /// A brick's key: the side it is of and its place, counted in bricks from the thing's origin. On the sides along x a brick lies
    /// across along z and up along y; on those along y across along x and up along z; on those along z across along x and up along y.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint KeyOf(int side, int across, int up, int deep)
    {
        return ((uint)side << 29) | (((uint)deep & 0x7FF) << 18) | (((uint)up & 0x1FF) << 9) | ((uint)across & 0x1FF);
    }

    public static void ReadKey(uint key, out int side, out int across, out int up, out int deep)
    {
        side = (int)(key >> 29);
        deep = (int)(key << 3) >> 21;
        up = (int)(key << 14) >> 23;
        across = (int)(key << 23) >> 23;
    }

    /// <summary>The number of a key's brick, or -1.</summary>
    public int Find(uint key)
    {
        int slot = FindSlot(key);
        return slot < 0 ? -1 : (int)((_slots[slot] >> 32) & 0xFFFF);
    }

    /// <summary>The number of a key's brick, made without paint when there is none, or -1 when there is no room for more.</summary>
    public int Add(uint key)
    {
        int found = Find(key);
        if (found >= 0 || _count == MostBricks)
        {
            return found;
        }

        if (_count == _keys.Length)
        {
            int grown = Math.Max(_count * 2, LeastSlots / SlotsPerBrick);
            grown = Math.Min(grown, MostBricks);
            SetRoom(grown);
        }

        int brick = _count;
        _count++;
        _keys[brick] = key;
        _layers[brick] = 0;
        Span<uint> samples = GetWords(brick);
        samples.Clear();
        Enter(key, brick, 0);
        _boxIsOld = true;
        MarkChanged(brick);
        return brick;
    }

    /// <summary>Takes a brick away; the last one takes its number.</summary>
    public void Remove(int brick)
    {
        int slot = FindSlot(_keys[brick]);
        Leave(slot);
        _count--;
        if (brick != _count)
        {
            uint key = _keys[_count];
            _keys[brick] = key;
            _layers[brick] = _layers[_count];
            Span<uint> last = GetWords(_count);
            Span<uint> gone = GetWords(brick);
            last.CopyTo(gone);
            int moved = FindSlot(key);
            _slots[moved] = PackSlot(key, brick, _layers[brick]);
            _changed[brick] = true;
        }

        _slotsChanged = true;
        _boxIsOld = true;
        _changes++;
    }

    public uint GetKey(int brick)
    {
        return _keys[brick];
    }

    /// <summary>A brick's layers, 4 bits each from the lowest, in the order they lie in; 0 where there is none.</summary>
    public ushort GetLayers(int brick)
    {
        return _layers[brick];
    }

    /// <summary>
    /// A brick's amounts, 0 to 255: <see cref="BrickLayers"/> for each corner of its cells, across first, then up, then deep. Who
    /// writes them calls <see cref="MarkChanged"/> after.
    /// </summary>
    public Span<byte> GetSamples(int brick)
    {
        Span<uint> words = GetWords(brick);
        return MemoryMarshal.AsBytes(words);
    }

    /// <summary>Which of a corner's amounts is a layer's, or -1 where the brick has none of it.</summary>
    public int FindChannel(int brick, int layer)
    {
        ushort layers = _layers[brick];
        for (int channel = 0; channel < BrickLayers; channel++)
        {
            if (GetLayer(layers, channel) == layer)
            {
                return channel;
            }
        }

        return -1;
    }

    /// <summary>Gives a layer room in a brick, with none of it yet, and tells which of a corner's amounts is its; -1 when four others have it.</summary>
    public int AddLayer(int brick, int layer)
    {
        int found = FindChannel(brick, layer);
        ushort layers = _layers[brick];
        if (found >= 0 || GetLayer(layers, BrickLayers - 1) != 0)
        {
            return found;
        }

        int channel = 0;
        while (GetLayer(layers, channel) != 0 && GetLayer(layers, channel) < layer)
        {
            channel++;
        }

        uint under = (1u << (channel * 8)) - 1;
        Span<uint> samples = GetWords(brick);
        for (int corner = 0; corner < samples.Length; corner++)
        {
            uint amounts = samples[corner];
            samples[corner] = (amounts & under) | ((amounts & ~under) << 8);
        }

        int underLayers = (1 << (channel * 4)) - 1;
        int moved = (layers & underLayers) | ((layers & ~underLayers) << 4) | (layer << (channel * 4));
        SetLayers(brick, (ushort)moved);
        MarkChanged(brick);
        return channel;
    }

    /// <summary>Frees a layer's room in a brick, and what was left of it.</summary>
    public void RemoveLayer(int brick, int layer)
    {
        int channel = FindChannel(brick, layer);
        if (channel < 0)
        {
            return;
        }

        Span<uint> samples = GetWords(brick);
        ushort left = TakeOut(samples, _layers[brick], channel);
        SetLayers(brick, left);
        MarkChanged(brick);
    }

    /// <summary>Frees the room of layers of which nothing is left in a brick, and takes the brick away when that was all; false when it is gone.</summary>
    public bool Trim(int brick)
    {
        Span<uint> samples = GetWords(brick);
        ushort layers = _layers[brick];
        ushort left = TakeOutUnused(samples, layers);
        if (left == 0)
        {
            Remove(brick);
            return false;
        }

        if (left != layers)
        {
            SetLayers(brick, left);
            MarkChanged(brick);
        }

        return true;
    }

    /// <summary>The same paint apart from it, such as what a stroke that is taken back is compared with.</summary>
    public Coat Copy()
    {
        Coat copy = new Coat(Cell, Scale);
        copy.SetRoom(_count);
        Array.Copy(_keys, copy._keys, _count);
        Array.Copy(_layers, copy._layers, _count);
        Array.Copy(_samples, copy._samples, _count * BrickCorners);
        for (int brick = 0; brick < _count; brick++)
        {
            copy.Enter(_keys[brick], brick, _layers[brick]);
        }

        copy._count = _count;
        copy._boxIsOld = true;
        return copy;
    }

    /// <summary>
    /// Makes a key's brick what <see cref="GetLayers"/> and <see cref="GetSamples"/> gave of it in a copy; one of no layers is taken
    /// away. False when there is no room for one more.
    /// </summary>
    public bool Put(uint key, ushort layers, ReadOnlySpan<byte> samples)
    {
        int brick = Find(key);
        if (layers == 0)
        {
            if (brick >= 0)
            {
                Remove(brick);
            }

            return true;
        }

        if (samples.Length != BrickBytes || !AreInOrder(layers))
        {
            throw new ArgumentException("A brick has " + BrickBytes + " amounts, and its layers from the lowest up.");
        }

        if (brick < 0)
        {
            brick = Add(key);
        }

        if (brick < 0)
        {
            return false;
        }

        SetLayers(brick, layers);
        Span<byte> kept = GetSamples(brick);
        samples.CopyTo(kept);
        MarkChanged(brick);
        return true;
    }

    /// <summary>
    /// Gives the layers other numbers, their paint going along: what each is from now, by the number it had. 0, and none at all, takes
    /// a layer's paint away.
    /// </summary>
    public void Renumber(ReadOnlySpan<byte> numbers)
    {
        for (int layer = 1; layer < numbers.Length; layer++)
        {
            ReadOnlySpan<byte> others = numbers.Slice(layer + 1);
            if (numbers[layer] > MostLayers || (numbers[layer] != 0 && others.Contains(numbers[layer])))
            {
                throw new ArgumentException("Two layers can't be one, and none is past " + MostLayers + ".", nameof(numbers));
            }
        }

        // From the last down: what takes the place of a brick that goes was seen already.
        for (int brick = _count - 1; brick >= 0; brick--)
        {
            Renumber(brick, numbers);
        }
    }

    /// <summary>Tells that a brick's amounts were written, so what is drawn follows.</summary>
    public void MarkChanged(int brick)
    {
        _changed[brick] = true;
        _changes++;
    }

    /// <summary>Where a place of the thing's own space lies, counted in cells.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector3 ToCells(Vector3 place)
    {
        return (place * Scale / Cell) + new Vector3(Offset);
    }

    /// <summary>What turns a place in the world into cells of the thing that stands there so.</summary>
    public Matrix4x4 GetWorldToCells(in Matrix4x4 world)
    {
        Matrix4x4 own;
        Matrix4x4.Invert(world, out own);
        Vector3 cells = Scale / Cell;
        Matrix4x4 counted = Matrix4x4.CreateScale(cells);
        counted.Translation = new Vector3(Offset);
        return own * counted;
    }

    /// <summary>
    /// A place in cells as a side's bricks count it, across, up and deep; done twice it is the place again. The sides along x lie
    /// across along z, those along y and z across along x.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector3 Turn(int side, Vector3 cells)
    {
        int axis = side >> 1;
        if (axis == 0)
        {
            return new Vector3(cells.Z, cells.Y, cells.X);
        }

        if (axis == 1)
        {
            return new Vector3(cells.X, cells.Z, cells.Y);
        }

        return cells;
    }

    /// <summary>The box of the thing's own space that holds every brick; empty when there is none.</summary>
    public Bounds GetBox()
    {
        if (_boxIsOld)
        {
            Bounds cells = Bounds.Empty;
            for (int brick = 0; brick < _count; brick++)
            {
                Vector3 least;
                Vector3 most;
                GetCells(_keys[brick], out least, out most);
                cells = cells.Include(least);
                cells = cells.Include(most);
            }

            Vector3 offset = new Vector3(Offset);
            Vector3 size = new Vector3(Cell) / Scale;
            _box = cells.IsEmpty ? cells : new Bounds((cells.Min - offset) * size, (cells.Max - offset) * size);
            _boxIsOld = false;
        }

        return _box;
    }

    /// <summary>Lets go of its copy on the graphics card; it is sent again if it is drawn again.</summary>
    public void Dispose()
    {
        _buffer?.Dispose();
        _buffer = null;
    }

    /// <summary>How many bits of a key's hash are left out to find its first slot.</summary>
    internal int Shift
    {
        get { return _shift; }
    }

    /// <summary>Where the bricks' amounts start in its buffer, after the slots.</summary>
    internal int SamplesStart
    {
        get { return _slots.Length * sizeof(ulong); }
    }

    /// <summary>Its buffer on the graphics card, holding it as it is now: the slots, then the bricks. What changed since the last call goes ahead of what is submitted next.</summary>
    internal GpuBuffer Send(GraphicsDevice device)
    {
        long size = SamplesStart + ((long)_samples.Length * sizeof(uint));
        if (_buffer == null || _buffer.Description.Size != size)
        {
            _buffer?.Dispose();
            BufferDescription description = new BufferDescription(size, BufferUsage.ShaderRead | BufferUsage.CopyDestination);
            description.Name = "Coat";
            _buffer = device.CreateBuffer(description);
            _slotsChanged = true;
            Array.Fill(_changed, true, 0, _count);
        }
        else if (_sent == _changes)
        {
            return _buffer;
        }

        if (_slotsChanged)
        {
            ReadOnlySpan<byte> slots = MemoryMarshal.AsBytes(_slots.AsSpan());
            device.Upload(_buffer, 0, slots);
            _slotsChanged = false;
        }

        int brick = 0;
        while (brick < _count)
        {
            int end = brick;
            while (end < _count && _changed[end])
            {
                _changed[end] = false;
                end++;
            }

            if (end > brick)
            {
                Span<uint> words = _samples.AsSpan(brick * BrickCorners, (end - brick) * BrickCorners);
                Span<byte> bytes = MemoryMarshal.AsBytes(words);
                device.Upload(_buffer, SamplesStart + ((long)brick * BrickBytes), bytes);
            }

            brick = end + 1;
        }

        _sent = _changes;
        return _buffer;
    }

    /// <summary>
    /// Writes the <c>.slcoat</c> file: a mark, the version and how many bricks, then packed the cell, the scale, every brick's key, every
    /// brick's layers and every brick's amounts, one layer after another, as paint is most like what is beside it. They are sorted by key
    /// and without what has no paint left, so the same paint is the same file.
    /// </summary>
    public void Save(Stream stream)
    {
        uint[] keys = new uint[_count];
        int[] order = new int[_count];
        Array.Copy(_keys, keys, _count);
        for (int brick = 0; brick < _count; brick++)
        {
            order[brick] = brick;
        }

        Array.Sort(keys, order);
        ushort[] layers = new ushort[_count];
        byte[] amounts = new byte[_count * BrickBytes];
        int kept = 0;
        int end = 0;
        for (int index = 0; index < _count; index++)
        {
            int brick = order[index];
            int left = 0;
            int channels = 0;
            for (int channel = 0; channel < BrickLayers; channel++)
            {
                int layer = GetLayer(_layers[brick], channel);
                Span<byte> room = amounts.AsSpan(end, BrickCorners);
                if (layer != 0 && ReadLayer(brick, channel, room))
                {
                    left |= layer << (channels * 4);
                    channels++;
                    end += BrickCorners;
                }
            }

            if (left != 0)
            {
                keys[kept] = keys[index];
                layers[kept] = (ushort)left;
                kept++;
            }
        }

        Span<uint> head = stackalloc uint[3];
        head[0] = Magic;
        head[1] = FileVersion;
        head[2] = (uint)kept;
        Span<float> size = stackalloc float[4];
        size[0] = Cell;
        size[1] = Scale.X;
        size[2] = Scale.Y;
        size[3] = Scale.Z;
        Write<uint>(stream, head);
        using (ZLibStream packed = new ZLibStream(stream, CompressionLevel.Optimal, true))
        {
            Write<float>(packed, size);
            Write<uint>(packed, keys.AsSpan(0, kept));
            Write<ushort>(packed, layers.AsSpan(0, kept));
            packed.Write(amounts, 0, end);
        }
    }

    /// <summary>Reads a <c>.slcoat</c> file as <see cref="Save"/> wrote it, or tells what is wrong with it.</summary>
    public static Coat Read(Stream stream)
    {
        Span<uint> head = stackalloc uint[3];
        ReadWhole(stream, head);
        if (head[0] != Magic)
        {
            throw new InvalidDataException("The file is not a coat.");
        }

        if (head[1] != FileVersion)
        {
            throw new InvalidDataException("The coat is version " + head[1] + "; this engine reads version " + FileVersion + ".");
        }

        if (head[2] > MostBricks)
        {
            throw new InvalidDataException("The coat is damaged: it counts " + head[2] + " bricks, and a coat has at most " + MostBricks + ".");
        }

        using (ZLibStream packed = new ZLibStream(stream, CompressionMode.Decompress, true))
        {
            Span<float> size = stackalloc float[4];
            ReadWhole(packed, size);
            BuiltReader.CheckNumbers(size);
            if (size[0] <= 0 || size[1] <= 0 || size[2] <= 0 || size[3] <= 0)
            {
                throw new InvalidDataException("The coat is damaged: its cells have no size.");
            }

            Vector3 scale = new Vector3(size[1], size[2], size[3]);
            Coat coat = new Coat(size[0], scale);
            coat.SetRoom((int)head[2]);
            ReadWhole<uint>(packed, coat._keys);
            ReadWhole<ushort>(packed, coat._layers);
            coat.EnterRead();
            coat.ReadAmounts(packed);
            // The end is where the packing checks its sum over all of it.
            if (packed.ReadByte() >= 0)
            {
                throw new InvalidDataException("The coat is damaged: it goes on after its last brick.");
            }

            return coat;
        }
    }

    private static void Write<T>(Stream stream, ReadOnlySpan<T> values)
        where T : unmanaged
    {
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(values);
        stream.Write(bytes);
    }

    private static void ReadWhole<T>(Stream stream, Span<T> values)
        where T : unmanaged
    {
        Span<byte> bytes = MemoryMarshal.AsBytes(values);
        int read = stream.ReadAtLeast(bytes, bytes.Length, false);
        if (read < bytes.Length)
        {
            throw new InvalidDataException("The coat is damaged: it ends too early.");
        }
    }

    // The bricks as a file has them, each once and in order, with layers a brick can have.
    private void EnterRead()
    {
        _count = _keys.Length;
        for (int brick = 0; brick < _count; brick++)
        {
            uint key = _keys[brick];
            ushort layers = _layers[brick];
            bool inOrder = brick == 0 || key > _keys[brick - 1];
            if (!inOrder || key >> 29 >= Sides || !AreInOrder(layers))
            {
                throw new InvalidDataException("The coat is damaged: its brick " + brick + " can't be.");
            }

            Enter(key, brick, layers);
        }

        _boxIsOld = true;
    }

    private void ReadAmounts(Stream packed)
    {
        Span<byte> amounts = stackalloc byte[BrickBytes];
        for (int brick = 0; brick < _count; brick++)
        {
            int channels = 0;
            while (channels < BrickLayers && GetLayer(_layers[brick], channels) != 0)
            {
                channels++;
            }

            Span<byte> read = amounts.Slice(0, channels * BrickCorners);
            ReadWhole(packed, read);
            Span<byte> samples = GetSamples(brick);
            for (int channel = 0; channel < channels; channel++)
            {
                ReadOnlySpan<byte> layer = read.Slice(channel * BrickCorners, BrickCorners);
                for (int corner = 0; corner < layer.Length; corner++)
                {
                    samples[(corner * BrickLayers) + channel] = layer[corner];
                }
            }
        }
    }

    // One layer's amounts of a brick alone; false when it has none of it left.
    private bool ReadLayer(int brick, int channel, Span<byte> amounts)
    {
        ReadOnlySpan<byte> samples = GetSamples(brick);
        int any = 0;
        for (int corner = 0; corner < amounts.Length; corner++)
        {
            byte amount = samples[(corner * BrickLayers) + channel];
            amounts[corner] = amount;
            any |= amount;
        }

        return any != 0;
    }

    // From the lowest up, each above the one before, and none after the first there is none of: so the shader lays them.
    private static bool AreInOrder(ushort layers)
    {
        int before = 0;
        bool ended = false;
        for (int channel = 0; channel < BrickLayers; channel++)
        {
            int layer = GetLayer(layers, channel);
            if (layer == 0)
            {
                ended = true;
                continue;
            }

            if (ended || layer <= before)
            {
                return false;
            }

            before = layer;
        }

        return before > 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetLayer(ushort layers, int channel)
    {
        return (layers >> (channel * 4)) & 0xF;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong PackSlot(uint key, int brick, ushort layers)
    {
        return ((ulong)layers << 48) | ((ulong)brick << 32) | key;
    }

    // What lay over the layer moves down in its place.
    private static ushort TakeOut(Span<uint> samples, ushort layers, int channel)
    {
        uint under = (1u << (channel * 8)) - 1;
        for (int corner = 0; corner < samples.Length; corner++)
        {
            uint amounts = samples[corner];
            samples[corner] = (amounts & under) | ((amounts >> 8) & ~under);
        }

        int underLayers = (1 << (channel * 4)) - 1;
        return (ushort)((layers & underLayers) | ((layers >> 4) & ~underLayers));
    }

    private static ushort TakeOutUnused(Span<uint> samples, ushort layers)
    {
        uint any = 0;
        for (int corner = 0; corner < samples.Length; corner++)
        {
            any |= samples[corner];
        }

        for (int channel = BrickLayers - 1; channel >= 0; channel--)
        {
            bool unused = ((any >> (channel * 8)) & 0xFF) == 0;
            if (unused && GetLayer(layers, channel) != 0)
            {
                layers = TakeOut(samples, layers, channel);
            }
        }

        return layers;
    }

    private void Renumber(int brick, ReadOnlySpan<byte> numbers)
    {
        ushort layers = _layers[brick];
        Span<int> from = stackalloc int[BrickLayers];
        Span<int> to = stackalloc int[BrickLayers];
        int kept = 0;
        for (int channel = 0; channel < BrickLayers; channel++)
        {
            int layer = GetLayer(layers, channel);
            int number = layer < numbers.Length ? numbers[layer] : 0;
            if (layer == 0 || number == 0)
            {
                continue;
            }

            int place = kept;
            while (place > 0 && to[place - 1] > number)
            {
                to[place] = to[place - 1];
                from[place] = from[place - 1];
                place--;
            }

            to[place] = number;
            from[place] = channel;
            kept++;
        }

        if (kept == 0)
        {
            Remove(brick);
            return;
        }

        int renumbered = 0;
        for (int channel = 0; channel < kept; channel++)
        {
            renumbered |= to[channel] << (channel * 4);
        }

        Span<uint> samples = GetWords(brick);
        for (int corner = 0; corner < samples.Length; corner++)
        {
            uint amounts = samples[corner];
            uint moved = 0;
            for (int channel = 0; channel < kept; channel++)
            {
                moved |= ((amounts >> (from[channel] * 8)) & 0xFF) << (channel * 8);
            }

            samples[corner] = moved;
        }

        SetLayers(brick, (ushort)renumbered);
        MarkChanged(brick);
    }

    // The box of a brick, in cells along the thing's own axes.
    private static void GetCells(uint key, out Vector3 least, out Vector3 most)
    {
        int side;
        int across;
        int up;
        int deep;
        ReadKey(key, out side, out across, out up, out deep);
        Vector3 size = new Vector3(CellsAcross, CellsAcross, CellsDeep);
        Vector3 corner = new Vector3(across, up, deep) * size;
        least = Turn(side, corner);
        most = Turn(side, corner + size);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Span<uint> GetWords(int brick)
    {
        return _samples.AsSpan(brick * BrickCorners, BrickCorners);
    }

    /// <summary>Gives a brick its layers as they are, for the slot and the brick to agree.</summary>
    internal void SetLayers(int brick, ushort layers)
    {
        uint key = _keys[brick];
        int slot = FindSlot(key);
        _layers[brick] = layers;
        _slots[slot] = PackSlot(key, brick, layers);
        _slotsChanged = true;
    }

    // A key times the golden ratio's bits: keys that follow one another, as a wall's bricks do, land far apart.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int GetFirstSlot(uint key)
    {
        return (int)((key * 0x9E3779B1u) >> _shift);
    }

    private int FindSlot(uint key)
    {
        int mask = _slots.Length - 1;
        int slot = GetFirstSlot(key);
        while ((uint)(_slots[slot] >> 32) != NoValue)
        {
            if ((uint)_slots[slot] == key)
            {
                return slot;
            }

            slot = (slot + 1) & mask;
        }

        return -1;
    }

    private void Enter(uint key, int brick, ushort layers)
    {
        int mask = _slots.Length - 1;
        int slot = GetFirstSlot(key);
        while ((uint)(_slots[slot] >> 32) != NoValue)
        {
            slot = (slot + 1) & mask;
        }

        _slots[slot] = PackSlot(key, brick, layers);
        _slotsChanged = true;
    }

    // Those after the freed slot whose search passes it move up into it, so no search ends before what it looks for.
    private void Leave(int slot)
    {
        int mask = _slots.Length - 1;
        int hole = slot;
        int next = (slot + 1) & mask;
        while ((uint)(_slots[next] >> 32) != NoValue)
        {
            int first = GetFirstSlot((uint)_slots[next]);
            if (((next - first) & mask) >= ((next - hole) & mask))
            {
                _slots[hole] = _slots[next];
                hole = next;
            }

            next = (next + 1) & mask;
        }

        _slots[hole] = (ulong)NoValue << 32;
    }

    private static ulong[] MakeSlots(int count)
    {
        ulong[] slots = new ulong[count];
        Array.Fill(slots, (ulong)NoValue << 32);
        return slots;
    }

    private static int GetShift(int slots)
    {
        return 32 - BitOperations.Log2((uint)slots);
    }

    private void SetRoom(int bricks)
    {
        Array.Resize(ref _keys, bricks);
        Array.Resize(ref _layers, bricks);
        Array.Resize(ref _samples, bricks * BrickCorners);
        Array.Resize(ref _changed, bricks);
        uint least = (uint)Math.Max(bricks * SlotsPerBrick, LeastSlots);
        int slots = (int)BitOperations.RoundUpToPowerOf2(least);
        if (slots == _slots.Length)
        {
            return;
        }

        _slots = MakeSlots(slots);
        _shift = GetShift(slots);
        for (int brick = 0; brick < _count; brick++)
        {
            Enter(_keys[brick], brick, _layers[brick]);
        }
    }
}
