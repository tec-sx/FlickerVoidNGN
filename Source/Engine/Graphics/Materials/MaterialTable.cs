using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Graphics.Materials;

/// <summary>
/// The materials on the GPU, once per device, each a row reached by a <see cref="MaterialHandle"/>: a buffer of its packed values
/// (<see cref="MaterialLayout"/>) whose bindless index draws carry, its flags and its master. The table is only pushed to: material
/// files come in through the Resource Manager (<c>Resources.Load&lt;Material&gt;</c>), which hands them to the table's loader, flattened
/// with their parents (each loaded the same way) and packed the first time, and packed again into the same row when it, a parent, its
/// master or a texture it names changes. Masters are numbered as they are first used, so a pass keeps one pipeline per master in an
/// array. Loading happens on the main thread, as it uploads.
/// </summary>
public sealed class MaterialTable : IDisposable
{
    /// <summary>The rows there are; row 0 is none.</summary>
    public const int Capacity = 8192;

    /// <summary>The scene shader's parameter below which paint is a hole.</summary>
    public const string CutoffParameter = "cutoff";

    /// <summary>The scene shader's parameter for how much of a relief's height the view sees as depth.</summary>
    public const string ParallaxParameter = "parallax";

    /// <summary>The master number of a material without one: the scene shader's own surface.</summary>
    public const int NoMaster = -1;

    // The G-buffer names a material by sixteen bits, its place in these units, so the buffer holds no more than they reach.
    private const long Unit = 32;
    private const long BufferSize = Unit << 16;

    private readonly GraphicsDevice _device;
    private readonly ResourceManager _resources;
    private readonly TextureTable _textures;
    private readonly LogCategory _log;
    private readonly List<ShaderParameter> _scene;
    private readonly SlotAllocator _rows = new SlotAllocator(1, Capacity, Handle.ReuseAfter);
    private readonly byte[] _generation = new byte[Capacity];
    private readonly GpuBuffer _buffer;
    private readonly RangeAllocator _room = new RangeAllocator(BufferSize);
    private readonly long[] _start = new long[Capacity];
    private readonly MaterialFlags[] _flags = new MaterialFlags[Capacity];
    private readonly short[] _master = new short[Capacity];
    private readonly string?[] _names = new string?[Capacity];
    private readonly uint[]?[] _values = new uint[]?[Capacity];
    private readonly Material?[] _objects = new Material?[Capacity];
    private readonly HashSet<string> _packing = new HashSet<string>(ResourcePath.Comparer);
    private readonly Dictionary<string, int> _rowOfName = new Dictionary<string, int>(ResourcePath.Comparer);
    private readonly Dictionary<string, List<int>> _rowsUsing = new Dictionary<string, List<int>>(ResourcePath.Comparer);

    // The lists of _rowsUsing each row is in, so clearing a row's uses walks its own few lists, not every file's.
    private readonly List<List<int>>?[] _listsOf = new List<List<int>>?[Capacity];
    private readonly List<string> _masterPaths = new List<string>();
    private readonly List<MasterFile> _masterFiles = new List<MasterFile>();
    private readonly List<int> _masterVersions = new List<int>();
    private int _edits;
    private readonly Dictionary<string, int> _masterOfFile = new Dictionary<string, int>(ResourcePath.Comparer);
    private readonly int _defaultRow;
    private bool _disposed;

    /// <summary>Reads the scene shader's parameters from <paramref name="shaders"/> (<c>Scene.slparams</c>) and packs the defaults.</summary>
    public MaterialTable(GraphicsDevice device, ResourceManager resources, TextureTable textures, ShaderLibrary shaders, LogCategory log)
    {
        _device = device;
        _resources = resources;
        _textures = textures;
        _log = log;
        BufferDescription description = new BufferDescription(BufferSize, BufferUsage.ShaderRead | BufferUsage.CopyDestination);
        description.Name = "Materials";
        _buffer = device.CreateBuffer(description);
        RegisterKinds();
        string parametersPath = string.Concat(shaders.Folder, "/Scene", ShaderParameters.Extension);
        _scene = new List<ShaderParameter>();
        if (resources.Exists(parametersPath))
        {
            ShaderParameters declared = resources.Load<ShaderParameters>(parametersPath);
            _scene = declared.Parameters;
        }

        _defaultRow = _rows.Allocate();
        _generation[_defaultRow] = 1;
        _master[_defaultRow] = NoMaster;
        _names[_defaultRow] = null;
        uint[] defaults = MaterialLayout.Pack(_scene, null, null, ReadOnlySpan<uint>.Empty);
        _flags[_defaultRow] = FindFlags(defaults, null);
        Upload(_defaultRow, defaults);
        Default = HandleOf(_defaultRow);
        _resources.Changed += OnFileChanged;
    }

    /// <summary>The scene shader's defaults, for mesh parts without a material and for none.</summary>
    public readonly MaterialHandle Default;

    /// <summary>The parameters every material packs first, as the scene shader declares them.</summary>
    internal IReadOnlyList<ShaderParameter> SceneParameters
    {
        get
        {
            return _scene;
        }
    }

    /// <summary>Materials in the table, the default one included.</summary>
    public int Count
    {
        get
        {
            return _rows.Used;
        }
    }

    /// <summary>The masters materials have used so far, numbered in the order they came.</summary>
    public int MasterCount
    {
        get
        {
            return _masterPaths.Count;
        }
    }

    internal bool TryFind(string path, out MaterialHandle material)
    {
        string normal = ResourcePath.Normalize(path);
        int row;
        if (_rowOfName.TryGetValue(normal, out row))
        {
            material = HandleOf(row);
            return true;
        }

        material = MaterialHandle.None;
        return false;
    }

    /// <summary>
    /// The loader's work: a material file flattened and packed into a new row, or again into its row when it changed (a broken file
    /// then keeps the last values). Throws a <see cref="ResourceException"/> when a new file, a parent or its master is missing or
    /// broken, or its parents come back to it.
    /// </summary>
    internal Material LoadFile(Stream file, string path)
    {
        _device.MainThread.Assert();
        if (_disposed)
        {
            throw new ResourceException(path, path + ": the graphics manager is gone.", null);
        }

        if (_packing.Contains(path))
        {
            throw new ResourceException(path, path + ": its parents come back to it.", null);
        }

        MaterialFile read = Parse(file, path);
        return Take(path, read);
    }

    /// <summary>
    /// A material somebody made, an instance of its parent as a file's is: it takes what it leaves from the parent and follows the
    /// parent's file. Its textures may be ones made in code, by their names, and it is given again after such a texture's
    /// <see cref="TextureTable.Update"/>. The same name again gives the same material the new values. Throws a <see cref="ResourceException"/> as a file's does.
    /// </summary>
    public Material Add(string name, MaterialFile values)
    {
        _device.MainThread.Assert();
        string path = ResourcePath.Normalize(name);
        return Take(path, values);
    }

    private Material Take(string path, MaterialFile read)
    {
        string? problem;
        int row;
        if (_rowOfName.TryGetValue(path, out row))
        {
            Material kept = _objects[row]!;
            if (!Pack(row, path, read, out problem))
            {
                if (_log.IsOn(LogLevel.Warning))
                {
                    _log.Write(LogLevel.Warning, problem! + " The material keeps its last values.");
                }

                return kept;
            }

            kept.Describe(read, _flags[row]);
            _edits++;
            return kept;
        }

        row = _rows.Allocate();
        if (_generation[row] == 0)
        {
            _generation[row] = 1;
        }

        if (!Pack(row, path, read, out problem))
        {
            ClearUses(row);
            _rows.Free(row);
            throw new ResourceException(path, problem!, null);
        }

        _names[row] = path;
        _rowOfName.Add(path, row);
        MaterialHandle handle = HandleOf(row);
        Material material = new Material(this, handle, path, read);
        material.Describe(read, _flags[row]);
        _objects[row] = material;
        return material;
    }

    /// <summary>Goes up each time a material's file, or one it is made from, gives it other values in place.</summary>
    internal int Edits => _edits;

    /// <summary>The buffer every material's values lie in.</summary>
    internal GpuBuffer Buffer => _buffer;

    /// <summary>Where the material's values lie in the buffer, counted in 32 bytes; the default's for none or a released one.</summary>
    internal uint GetPlace(MaterialHandle material)
    {
        int row = GetRowOrDefault(material);
        return (uint)(_start[row] / Unit);
    }

    internal MaterialFlags GetFlags(MaterialHandle material)
    {
        int row = GetRowOrDefault(material);
        return _flags[row];
    }

    /// <summary>The number of the master whose geometry pass draws the material, or <see cref="NoMaster"/> for the scene shader's own.</summary>
    internal int GetMaster(MaterialHandle material)
    {
        int row = GetRowOrDefault(material);
        return _master[row];
    }

    internal string? GetName(MaterialHandle material)
    {
        int row = material.Value.Index;
        if (material.IsNone || _generation[row] != material.Value.Generation)
        {
            return null;
        }

        return _names[row];
    }

    /// <summary>The values shaders read of the material, as packed, for tests and the editor's inspection.</summary>
    internal ReadOnlySpan<uint> GetValues(MaterialHandle material)
    {
        int row = GetRowOrDefault(material);
        return _values[row];
    }

    /// <summary>What a material gives a number the scene shader or its master declares, its parents' and the default counted in; 0 when neither declares one of the name.</summary>
    public float GetNumber(Material material, string parameter)
    {
        int place = FindNumber(_scene, parameter);
        int master = GetMaster(material.Handle);
        if (place < 0 && master != NoMaster)
        {
            place = FindNumber(_masterFiles[master].Parameters, parameter);
            if (place >= 0)
            {
                place += MaterialLayout.CountValues(_scene) + MaterialLayout.ModelValues;
            }
        }

        if (place < 0)
        {
            return 0;
        }

        ReadOnlySpan<uint> values = GetValues(material.Handle);
        return BitConverter.UInt32BitsToSingle(values[place]);
    }

    /// <summary>The picture a material or a parent of it names for a parameter of the scene shader's, such as the <c>texture</c> it is painted with; null for none.</summary>
    public Texture? GetTexture(Material material, string parameter)
    {
        int place = MaterialLayout.FindPlace(_scene, parameter);
        if (place < 0)
        {
            return null;
        }

        ReadOnlySpan<uint> values = GetValues(material.Handle);
        return _textures.Find(values[place]);
    }

    // Where a parameter of one value lies among those a shader declares, or -1.
    private static int FindNumber(List<ShaderParameter> parameters, string name)
    {
        int place = 0;
        for (int index = 0; index < parameters.Count; index++)
        {
            if (parameters[index].Components == 1 && parameters[index].Name == name)
            {
                return place;
            }

            place += parameters[index].Components;
        }

        return -1;
    }

    internal string GetMasterPath(int master)
    {
        return _masterPaths[master];
    }

    internal MasterFile GetMasterFile(int master)
    {
        return _masterFiles[master];
    }

    /// <summary>Goes up when the master's file or its compiled shader changes; a pass makes its pipeline again when it sees a new one.</summary>
    internal int GetMasterVersion(int master)
    {
        return _masterVersions[master];
    }

    /// <summary>Takes a disposed material out of the table; its handle names the default from now, and the Resource Manager forgets its file.</summary>
    internal void Release(Material material)
    {
        int row = material.Handle.Value.Index;
        if (_disposed || material.Handle.IsNone || _generation[row] != material.Handle.Value.Generation || _objects[row] != material)
        {
            return;
        }

        string? name = _names[row];
        if (name != null)
        {
            _rowOfName.Remove(name);
        }

        ClearUses(row);
        _room.Give(_start[row], _values[row]!.Length * sizeof(uint));
        _values[row] = null;
        _flags[row] = MaterialFlags.None;
        _names[row] = null;
        _objects[row] = null;
        byte generation = _generation[row];
        generation++;
        if (generation == 0)
        {
            generation = 1;
        }

        _generation[row] = generation;
        _rows.Free(row);
        _resources.Forget(material.Name, material);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _resources.Changed -= OnFileChanged;
        _buffer.Dispose();
        for (int row = 0; row < Capacity; row++)
        {
            Material? material = _objects[row];
            if (material != null)
            {
                material.MarkDisposed();
                _objects[row] = null;
            }
        }
    }

    private void RegisterKinds()
    {
        MaterialLoader loader = new MaterialLoader(this);
        ResourceType<Material> materials = ResourceType.Binary("Material", loader, new string[] { MaterialFile.Extension });
        ResourceType<MasterFile> masters = ResourceType.Binary("Master material", new MasterFileLoader(), new string[] { MasterFile.Extension });
        ResourceType<ShaderParameters> parameters = ResourceType.Binary("Shader parameters", new ShaderParametersLoader(), new string[] { ShaderParameters.Extension });
        _resources.Register(materials);
        _resources.Register(masters);
        _resources.Register(parameters);
    }

    /// <summary>A material file's own values and parent, as written.</summary>
    internal static MaterialFile Parse(Stream file, string path)
    {
        JsonDocument document = MaterialJson.Parse(file, path);
        try
        {
            return MaterialJson.ReadMaterial(document.RootElement, path);
        }
        finally
        {
            document.Dispose();
        }
    }

    private bool Pack(int row, string path, MaterialFile file, out string? problem)
    {
        _packing.Add(path);
        try
        {
            ClearUses(row);
            AddUse(path, row);
            MaterialFile material = Flatten(path, file, row);
            MasterFile? master = null;
            int masterNumber = NoMaster;
            if (material.Parent != null)
            {
                masterNumber = FindMaster(material.Parent);
                master = _masterFiles[masterNumber];
                AddUse(material.Parent, row);
            }

            List<string?> paths = MaterialLayout.GetTexturePaths(_scene, master, material);
            uint[] textures = new uint[paths.Count * 2];
            for (int index = 0; index < paths.Count; index++)
            {
                textures[index * 2] = MaterialLayout.NoTexture;
                textures[index * 2 + 1] = MaterialLayout.NoTexture;
                string? texturePath = paths[index];
                if (texturePath == null)
                {
                    continue;
                }

                TextureHandle made;
                if (_textures.TryFind(texturePath, out made))
                {
                    textures[index * 2] = _textures.GetIndex(made);
                    continue;
                }

                string built = TextureTable.GetBuiltPath(texturePath);
                string reliefPath = TextureTable.GetReliefPath(texturePath);
                AddUse(built, row);
                AddUse(reliefPath, row);
                Texture image = _resources.Load<Texture>(built);
                textures[index * 2] = _textures.GetIndex(image.Handle);
                Texture? relief = LoadRelief(reliefPath);
                if (relief != null)
                {
                    textures[index * 2 + 1] = _textures.GetIndex(relief.Handle);
                }
            }

            uint[] values = MaterialLayout.Pack(_scene, master, material, textures);
            MaterialFlags flags = FindFlags(values, master);
            Upload(row, values);
            _flags[row] = flags;
            _master[row] = (short)masterNumber;
            problem = null;
            return true;
        }
        catch (ResourceException exception)
        {
            problem = exception.Message;
            return false;
        }
        catch (FormatException exception)
        {
            problem = path + ": " + exception.Message;
            return false;
        }
        finally
        {
            _packing.Remove(path);
        }
    }

    // The relief the build baked from a painting's impasto, or none where it made none; a broken one is told and left out.
    private Texture? LoadRelief(string path)
    {
        if (!_resources.Exists(path))
        {
            return null;
        }

        Texture? relief;
        string? problem;
        if (!_resources.TryLoad<Texture>(path, out relief, out problem) && _log.IsOn(LogLevel.Warning))
        {
            _log.Write(LogLevel.Warning, problem!);
        }

        return relief;
    }

    /// <summary>The material with its parents' values where it sets none, its parent the chain's master or none; each parent is a material of its own.</summary>
    private MaterialFile Flatten(string path, MaterialFile material, int row)
    {
        if (material.Parent == null || MasterFile.IsMaster(material.Parent))
        {
            return material;
        }

        Dictionary<string, JsonElement> parameters = new Dictionary<string, JsonElement>(material.Parameters);
        HashSet<string> visited = new HashSet<string>(ResourcePath.Comparer);
        visited.Add(path);
        string? parentPath = material.Parent;
        while (parentPath != null && !MasterFile.IsMaster(parentPath))
        {
            if (!visited.Add(parentPath))
            {
                throw new ResourceException(path, path + ": its parents come back to " + parentPath + ".", null);
            }

            AddUse(parentPath, row);
            Material parent = _resources.Load<Material>(parentPath);
            MaterialFile parentFile = parent.File;
            foreach (KeyValuePair<string, JsonElement> pair in parentFile.Parameters)
            {
                parameters.TryAdd(pair.Key, pair.Value);
            }

            parentPath = parentFile.Parent;
        }

        MaterialFile flat = new MaterialFile();
        flat.Parent = parentPath;
        flat.Parameters = parameters;
        return flat;
    }

    private int FindMaster(string path)
    {
        string normal = ResourcePath.Normalize(path);
        for (int index = 0; index < _masterPaths.Count; index++)
        {
            if (ResourcePath.Comparer.Equals(_masterPaths[index], normal))
            {
                return index;
            }
        }

        MasterFile file = _resources.Load<MasterFile>(normal);
        int master = _masterPaths.Count;
        _masterPaths.Add(normal);
        _masterFiles.Add(file);
        _masterVersions.Add(1);
        _masterOfFile[normal] = master;
        NoteShaders(master, normal, file);
        return master;
    }

    private void NoteShaders(int master, string path, MasterFile file)
    {
        string plain = MasterFile.GetShaderPath(path, file.EntryPoint, false);
        string laid = MasterFile.GetShaderPath(path, file.EntryPoint, true);
        _masterOfFile[plain] = master;
        _masterOfFile[laid] = master;
    }

    /// <summary>
    /// What the passes must know of a material's packed values. A parallax that shows nothing is packed as 0, so shaders ask for no
    /// more than that: without a relief there is no depth, a cutout's paint stays where its holes and its shadow are, and glass and
    /// what is seen from behind have no floor to look down to.
    /// </summary>
    private MaterialFlags FindFlags(uint[] values, MasterFile? master)
    {
        MaterialFlags flags = MaterialFlags.None;
        float cutoff = GetSceneNumber(values, CutoffParameter);
        if (cutoff > 0)
        {
            flags |= MaterialFlags.Cutout;
        }

        if (master != null && master.ShadingModel == ShadingModel.Glass)
        {
            flags |= MaterialFlags.Transparent;
        }

        if (master != null && master.TwoSided)
        {
            flags |= MaterialFlags.TwoSided;
        }

        float parallax = GetSceneNumber(values, ParallaxParameter);
        if (parallax <= 0)
        {
            return flags;
        }

        float depth = GetSceneNumber(values, "reliefDepth");
        int texture = MaterialLayout.FindPlace(_scene, "texture");
        if (flags == MaterialFlags.None && depth > 0 && texture >= 0 && values[texture + 1] != MaterialLayout.NoTexture)
        {
            return MaterialFlags.Deep;
        }

        int place = MaterialLayout.FindPlace(_scene, ParallaxParameter);
        values[place] = 0;
        return flags;
    }

    /// <summary>A number of the scene shader's among a material's packed values, 0 where the shader declares none of the name.</summary>
    private float GetSceneNumber(uint[] values, string parameter)
    {
        int place = MaterialLayout.FindPlace(_scene, parameter);
        if (place < 0)
        {
            return 0;
        }

        return BitConverter.UInt32BitsToSingle(values[place]);
    }

    // An edit goes over the old values, unless another master's parameters need more or less room.
    private void Upload(int row, uint[] values)
    {
        ReadOnlySpan<uint> words = values;
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(words);
        uint[]? old = _values[row];
        if (old == null || old.Length != values.Length)
        {
            long start;
            if (!_room.TryTake(bytes.Length, Unit, out start))
            {
                throw new InvalidOperationException("The materials' parameters take more than the " + BufferSize + " bytes they share.");
            }

            if (old != null)
            {
                _room.Give(_start[row], old.Length * sizeof(uint));
            }

            _start[row] = start;
        }

        _values[row] = values;
        _device.Upload(_buffer, _start[row], bytes);
    }

    private void AddUse(string path, int row)
    {
        string normal = ResourcePath.Normalize(path);
        List<int>? rows;
        if (!_rowsUsing.TryGetValue(normal, out rows))
        {
            rows = new List<int>();
            _rowsUsing.Add(normal, rows);
        }

        if (rows.Contains(row))
        {
            return;
        }

        rows.Add(row);
        List<List<int>>? lists = _listsOf[row];
        if (lists == null)
        {
            lists = new List<List<int>>();
            _listsOf[row] = lists;
        }

        lists.Add(rows);
    }

    private void ClearUses(int row)
    {
        List<List<int>>? lists = _listsOf[row];
        if (lists == null)
        {
            return;
        }

        for (int index = 0; index < lists.Count; index++)
        {
            lists[index].Remove(row);
        }

        lists.Clear();
    }

    private MaterialHandle HandleOf(int row)
    {
        Handle handle = new Handle(row, _generation[row]);
        return new MaterialHandle(handle);
    }

    private int GetRowOrDefault(MaterialHandle material)
    {
        int row = material.Value.Index;
        if (material.IsNone || _generation[row] != material.Value.Generation || _values[row] == null)
        {
            return _defaultRow;
        }

        return row;
    }

    // A changed material file is read again through the Resource Manager, which keeps the same material for it; then every other
    // material that read the file packs again, into its own row. A master's file or shader also bumps its version so the passes make
    // its pipeline again. The texture table, made first, has already read a changed texture into its row.
    private void OnFileChanged(string path)
    {
        int master;
        if (_masterOfFile.TryGetValue(path, out master))
        {
            string masterPath = _masterPaths[master];
            if (ResourcePath.Comparer.Equals(masterPath, path))
            {
                string? problem;
                MasterFile? file = TryLoadMaster(masterPath, out problem);
                if (file != null)
                {
                    _masterFiles[master] = file;
                    NoteShaders(master, masterPath, file);
                }
                else if (_log.IsOn(LogLevel.Warning))
                {
                    _log.Write(LogLevel.Warning, problem! + " The master keeps its last values.");
                }
            }

            _masterVersions[master] = _masterVersions[master] + 1;
        }

        int own;
        if (_rowOfName.TryGetValue(path, out own))
        {
            Material? material;
            string? problem;
            if (!_resources.TryLoad<Material>(path, out material, out problem) && _log.IsOn(LogLevel.Warning))
            {
                _log.Write(LogLevel.Warning, problem! + " The material keeps its last values.");
            }
        }

        List<int>? rows;
        if (!_rowsUsing.TryGetValue(path, out rows) || rows.Count == 0)
        {
            return;
        }

        int[] packing = rows.ToArray();
        for (int index = 0; index < packing.Length; index++)
        {
            int row = packing[index];
            string? name = _names[row];
            Material? material = _objects[row];
            if (name == null || material == null || ResourcePath.Comparer.Equals(name, path))
            {
                continue;
            }

            string? problem;
            if (!Pack(row, name, material.File, out problem))
            {
                if (_log.IsOn(LogLevel.Warning))
                {
                    _log.Write(LogLevel.Warning, problem! + " The material keeps its last values.");
                }

                continue;
            }

            material.Describe(material.File, _flags[row]);
            _edits++;
        }
    }

    private MasterFile? TryLoadMaster(string path, out string? problem)
    {
        try
        {
            problem = null;
            return _resources.Load<MasterFile>(path);
        }
        catch (ResourceException exception)
        {
            problem = exception.Message;
            return null;
        }
    }
}
