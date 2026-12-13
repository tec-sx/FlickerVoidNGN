using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.Json;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Materials;

/// <summary>
/// The materials on the GPU, once per device, each a row reached by a <see cref="MaterialHandle"/>: a buffer of its packed values
/// (<see cref="MaterialLayout"/>) whose bindless index draws carry, its flags and its master. A material file is flattened with its
/// parents and packed the first time it is loaded, and packed again into the same row when it, a parent, its master or a texture it
/// names changes. Masters are numbered as they are first used, so a pass keeps one pipeline per master in an array.
/// </summary>
public sealed class MaterialTable : IDisposable
{
    /// <summary>The rows there are; row 0 is none.</summary>
    public const int Capacity = 8192;

    /// <summary>The scene shader's parameter below which paint is a hole.</summary>
    public const string CutoffParameter = "cutoff";

    /// <summary>The master number of a material without one: the scene shader's own surface.</summary>
    public const int NoMaster = -1;

    private readonly GraphicsDevice _device;
    private readonly ResourceManager _resources;
    private readonly TextureTable _textures;
    private readonly LogCategory _log;
    private readonly List<ShaderParameter> _scene;
    private readonly SlotAllocator _rows = new SlotAllocator(1, Capacity);
    private readonly byte[] _generation = new byte[Capacity];
    private readonly GpuBuffer?[] _buffers = new GpuBuffer?[Capacity];
    private readonly uint[] _indices = new uint[Capacity];
    private readonly MaterialFlags[] _flags = new MaterialFlags[Capacity];
    private readonly short[] _master = new short[Capacity];
    private readonly string?[] _names = new string?[Capacity];
    private readonly uint[]?[] _values = new uint[]?[Capacity];
    private readonly Dictionary<string, int> _rowOfName = new Dictionary<string, int>(ResourcePath.Comparer);
    private readonly Dictionary<string, List<int>> _rowsUsing = new Dictionary<string, List<int>>(ResourcePath.Comparer);
    private readonly List<string> _masterPaths = new List<string>();
    private readonly List<MasterFile> _masterFiles = new List<MasterFile>();
    private readonly List<int> _masterVersions = new List<int>();
    private readonly Dictionary<string, int> _masterOfFile = new Dictionary<string, int>(ResourcePath.Comparer);
    private readonly int _defaultRow;
    private bool _disposed;

    /// <summary>Reads the scene shader's parameters from <paramref name="shaders"/> (<c>Scene.fvparams</c>) and packs the defaults.</summary>
    public MaterialTable(GraphicsDevice device, ResourceManager resources, TextureTable textures, ShaderLibrary shaders, LogCategory log)
    {
        _device = device;
        _resources = resources;
        _textures = textures;
        _log = log;
        RegisterKinds(resources);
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
        Upload(_defaultRow, defaults, "Default material");
        _flags[_defaultRow] = GetCutout(null);
        Default = HandleOf(_defaultRow);
        _resources.Changed += OnFileChanged;
    }

    /// <summary>The scene shader's defaults, for mesh parts without a material and for none.</summary>
    public readonly MaterialHandle Default;

    /// <summary>The parameters every material packs first, as the scene shader declares them.</summary>
    public IReadOnlyList<ShaderParameter> SceneParameters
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

    /// <summary>A material file, flattened and packed the first time; <see cref="Default"/> for none. Throws a <see cref="ResourceException"/> when it can't be.</summary>
    public MaterialHandle Load(string? path)
    {
        MaterialHandle material;
        string? problem;
        if (!TryLoad(path, out material, out problem))
        {
            throw new ResourceException(path!, problem!, null);
        }

        return material;
    }

    /// <summary>A material file, flattened and packed the first time; false with the reason when it, a parent or its master is missing or broken.</summary>
    public bool TryLoad(string? path, out MaterialHandle material, out string? problem)
    {
        if (string.IsNullOrEmpty(path))
        {
            material = Default;
            problem = null;
            return true;
        }

        string normal = ResourcePath.Normalize(path);
        int row;
        if (_rowOfName.TryGetValue(normal, out row))
        {
            material = HandleOf(row);
            problem = null;
            return true;
        }

        row = _rows.Allocate();
        if (_generation[row] == 0)
        {
            _generation[row] = 1;
        }

        if (!Pack(row, normal, out problem))
        {
            ClearUses(row);
            _rows.Free(row);
            material = MaterialHandle.None;
            return false;
        }

        _names[row] = normal;
        _rowOfName.Add(normal, row);
        material = HandleOf(row);
        return true;
    }

    public bool TryFind(string path, out MaterialHandle material)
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

    /// <summary>Where shaders read the material's values: its buffer's bindless index; the default's for none or a released one.</summary>
    public uint GetIndex(MaterialHandle material)
    {
        int row = GetRowOrDefault(material);
        return _indices[row];
    }

    public MaterialFlags GetFlags(MaterialHandle material)
    {
        int row = GetRowOrDefault(material);
        return _flags[row];
    }

    /// <summary>The number of the master whose geometry pass draws the material, or <see cref="NoMaster"/> for the scene shader's own.</summary>
    public int GetMaster(MaterialHandle material)
    {
        int row = GetRowOrDefault(material);
        return _master[row];
    }

    public string? GetName(MaterialHandle material)
    {
        int row = material.Value.Index;
        if (material.IsNone || _generation[row] != material.Value.Generation)
        {
            return null;
        }

        return _names[row];
    }

    /// <summary>The values the material's buffer holds, as packed, for tests and the editor's inspection.</summary>
    internal ReadOnlySpan<uint> GetValues(MaterialHandle material)
    {
        int row = GetRowOrDefault(material);
        return _values[row];
    }

    public string GetMasterPath(int master)
    {
        return _masterPaths[master];
    }

    public MasterFile GetMasterFile(int master)
    {
        return _masterFiles[master];
    }

    /// <summary>Goes up when the master's file or its compiled shader changes; a pass makes its pipeline again when it sees a new one.</summary>
    public int GetMasterVersion(int master)
    {
        return _masterVersions[master];
    }

    /// <summary>Takes a material out of the table; its handle names the default from now.</summary>
    public void Release(MaterialHandle material)
    {
        int row = material.Value.Index;
        if (material.IsNone || row == _defaultRow || _generation[row] != material.Value.Generation || _buffers[row] == null)
        {
            throw new ArgumentException("The handle names no material the table can release.", nameof(material));
        }

        string? name = _names[row];
        if (name != null)
        {
            _rowOfName.Remove(name);
        }

        ClearUses(row);
        GpuBuffer? buffer = _buffers[row];
        _buffers[row] = null;
        _values[row] = null;
        _indices[row] = 0;
        _flags[row] = MaterialFlags.None;
        _names[row] = null;
        byte generation = _generation[row];
        generation++;
        if (generation == 0)
        {
            generation = 1;
        }

        _generation[row] = generation;
        _rows.Free(row);
        if (buffer != null)
        {
            buffer.Dispose();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _resources.Changed -= OnFileChanged;
        for (int row = 0; row < Capacity; row++)
        {
            GpuBuffer? buffer = _buffers[row];
            if (buffer != null)
            {
                buffer.Dispose();
                _buffers[row] = null;
            }
        }
    }

    private static void RegisterKinds(ResourceManager resources)
    {
        ResourceType<MaterialFile> materials = ResourceType.Binary("Material", new MaterialFileLoader(), new string[] { MaterialFile.Extension });
        ResourceType<MasterFile> masters = ResourceType.Binary("Master material", new MasterFileLoader(), new string[] { MasterFile.Extension });
        ResourceType<ShaderParameters> parameters = ResourceType.Binary("Shader parameters", new ShaderParametersLoader(), new string[] { ShaderParameters.Extension });
        resources.Register(materials);
        resources.Register(masters);
        resources.Register(parameters);
    }

    private bool Pack(int row, string path, out string? problem)
    {
        try
        {
            ClearUses(row);
            AddUse(path, row);
            MaterialFile material = Flatten(path, row);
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

                TextureHandle image = _textures.Load(texturePath);
                TextureHandle relief = _textures.LoadRelief(texturePath);
                string built = TextureTable.GetBuiltPath(texturePath);
                string reliefPath = TextureTable.GetReliefPath(texturePath);
                AddUse(built, row);
                AddUse(reliefPath, row);
                textures[index * 2] = _textures.GetIndex(image);
                if (!relief.IsNone)
                {
                    textures[index * 2 + 1] = _textures.GetIndex(relief);
                }
            }

            uint[] values = MaterialLayout.Pack(_scene, master, material, textures);
            Upload(row, values, path);
            MaterialFlags flags = GetCutout(material);
            if (master != null && master.ShadingModel == ShadingModel.Glass)
            {
                flags |= MaterialFlags.Transparent;
            }

            if (master != null && master.TwoSided)
            {
                flags |= MaterialFlags.TwoSided;
            }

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
    }

    /// <summary>The material with its parents' values where it sets none, its parent the chain's master or none.</summary>
    private MaterialFile Flatten(string path, int row)
    {
        MaterialFile material = _resources.Load<MaterialFile>(path);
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
            MaterialFile parent = _resources.Load<MaterialFile>(parentPath);
            foreach (KeyValuePair<string, JsonElement> pair in parent.Parameters)
            {
                parameters.TryAdd(pair.Key, pair.Value);
            }

            parentPath = parent.Parent;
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
        string shader = MasterFile.GetShaderPath(normal, file.EntryPoint);
        _masterOfFile[normal] = master;
        _masterOfFile[shader] = master;
        return master;
    }

    private MaterialFlags GetCutout(MaterialFile? material)
    {
        ShaderParameter? cutoff = null;
        for (int index = 0; index < _scene.Count; index++)
        {
            if (_scene[index].Name == CutoffParameter)
            {
                cutoff = _scene[index];
            }
        }

        if (cutoff == null)
        {
            return MaterialFlags.None;
        }

        JsonElement value = cutoff.Default;
        JsonElement set;
        if (material != null && material.Parameters.TryGetValue(CutoffParameter, out set))
        {
            value = set;
        }

        if (value.ValueKind == JsonValueKind.Number && value.GetSingle() > 0)
        {
            return MaterialFlags.Cutout;
        }

        return MaterialFlags.None;
    }

    private void Upload(int row, uint[] values, string name)
    {
        ReadOnlySpan<uint> words = values;
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(words);
        BufferDescription description = new BufferDescription(bytes.Length, BufferUsage.ShaderRead);
        description.Name = name;
        GpuBuffer buffer = _device.CreateBuffer(description, bytes);
        GpuBuffer? old = _buffers[row];
        _buffers[row] = buffer;
        _values[row] = values;
        _indices[row] = buffer.BindlessIndex;
        if (old != null)
        {
            old.Dispose();
        }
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

        if (!rows.Contains(row))
        {
            rows.Add(row);
        }
    }

    private void ClearUses(int row)
    {
        foreach (KeyValuePair<string, List<int>> pair in _rowsUsing)
        {
            pair.Value.Remove(row);
        }
    }

    private MaterialHandle HandleOf(int row)
    {
        Handle handle = new Handle(row, _generation[row]);
        return new MaterialHandle(handle);
    }

    private int GetRowOrDefault(MaterialHandle material)
    {
        int row = material.Value.Index;
        if (material.IsNone || _generation[row] != material.Value.Generation || _buffers[row] == null)
        {
            return _defaultRow;
        }

        return row;
    }

    // A changed file packs again every material that read it, into the same row; a master's file or shader also bumps its version so the
    // passes make its pipeline again. The texture table, made first, has already read a changed texture into its row.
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
                    string shader = MasterFile.GetShaderPath(masterPath, file.EntryPoint);
                    _masterOfFile[shader] = master;
                }
                else if (_log.IsOn(LogLevel.Warning))
                {
                    _log.Write(LogLevel.Warning, problem! + " The master keeps its last values.");
                }
            }

            _masterVersions[master] = _masterVersions[master] + 1;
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
            if (name == null)
            {
                continue;
            }

            string? problem;
            if (!Pack(row, name, out problem) && _log.IsOn(LogLevel.Warning))
            {
                _log.Write(LogLevel.Warning, problem! + " The material keeps its last values.");
            }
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
