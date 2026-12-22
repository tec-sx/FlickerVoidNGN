using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Saves;

/// <summary>
/// Writes saves, lays them back and lists them, in a folder of its own apart from the content. A save is a header (what a list
/// shows) and the registered sections, each a named block with its version. Writing and loading are asked for at any time and done
/// at the frame's end, in <see cref="Update"/>, when no system is in the middle of a table.
/// </summary>
public sealed class SaveManager
{
    public const string Extension = ".slsave";

    /// <summary>How many automatic saves are kept: the newest in its slot, the ones before it in <c>slot-2</c> and <c>slot-3</c>.</summary>
    public const int AutomaticKept = 3;

    private const string NewEnd = ".new";
    private const string BackupEnd = ".bak";
    private const int FormatVersion = 2;

    /// <summary>Where the checksum stands, and where what it covers begins: after the mark, the format and itself.</summary>
    private const int ChecksumStart = 8;
    private const int ChecksumEnd = 16;
    private static readonly byte[] Magic = new byte[] { (byte)'F', (byte)'V', (byte)'S', (byte)'V' };

    private readonly IFileSource _folder;
    private readonly TagRegistry _tags;
    private readonly LogCategory _log;
    private readonly SaveWriter _writer;
    private readonly List<SaveSection> _sections = new List<SaveSection>();
    private readonly List<Tag> _holds = new List<Tag>();
    private readonly List<string> _paths = new List<string>();
    private SaveEvent[] _events = new SaveEvent[4];
    private int _eventCount;
    private string? _writeSlot;
    private SaveKindType _writeKind;
    private string? _loadSlot;
    private byte[]? _loadBytes;

    public SaveManager(IFileSource folder, TagRegistry tags, LogCategory log)
    {
        _folder = folder;
        _tags = tags;
        _log = log;
        _writer = new SaveWriter(tags);
        About = string.Empty;
        Scene = string.Empty;
    }

    /// <summary>What the next save is about, as the list shows it; kits keep it current.</summary>
    public string About { get; set; }

    /// <summary>The main scene's path, as the list shows it.</summary>
    public string Scene { get; set; }

    /// <summary>Time played in this game; kept in saves and set back by a load.</summary>
    public double PlaySeconds { get; set; }

    /// <summary>False while anything holds saving off.</summary>
    public bool CanSave
    {
        get
        {
            return _holds.Count == 0;
        }
    }

    /// <summary>What happened at the last frame's end: written, loaded, failed.</summary>
    public ReadOnlySpan<SaveEvent> Events
    {
        get
        {
            return new ReadOnlySpan<SaveEvent>(_events, 0, _eventCount);
        }
    }

    public void Register(SaveSection section)
    {
        for (int i = 0; i < _sections.Count; i++)
        {
            if (string.Equals(_sections[i].Name, section.Name, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The save section '" + section.Name + "' was registered twice.");
            }
        }

        _sections.Add(section);
    }

    /// <summary>Asks for a save at the frame's end; false, and nothing asked, while saving is held off.</summary>
    public bool Write(string slot, SaveKindType kind)
    {
        CheckSlot(slot);
        if (!CanSave)
        {
            return false;
        }

        _writeSlot = slot;
        _writeKind = kind;
        return true;
    }

    /// <summary>
    /// Reads the save now and lays it back at the frame's end; false with the problem when it is missing, broken, newer than this game or
    /// needs a file the game no longer has. A broken one gives way to the save its slot held before, with a warning.
    /// </summary>
    public bool Load(string slot, out string problem)
    {
        CheckSlot(slot);
        byte[]? bytes = ReadSave(slot, out problem);
        if (bytes is null || !CheckSections(bytes, slot, out problem))
        {
            return false;
        }

        _loadSlot = slot;
        _loadBytes = bytes;
        return true;
    }

    public void Delete(string slot)
    {
        CheckSlot(slot);
        string path = slot + Extension;
        DeleteFile(path);
        DeleteFile(path + BackupEnd);
    }

    /// <summary>The saves there are, newest first, each read from its header. Broken saves are left out.</summary>
    public SaveInfo[] List()
    {
        _paths.Clear();
        _folder.List(string.Empty, "*" + Extension, _paths);
        List<SaveInfo> found = new List<SaveInfo>(_paths.Count);
        for (int i = 0; i < _paths.Count; i++)
        {
            string path = _paths[i];
            string slot = path.Substring(0, path.Length - Extension.Length);
            SaveInfo info;
            if (TryReadInfo(path, slot, out info) || TryReadInfo(path + BackupEnd, slot, out info))
            {
                found.Add(info);
            }
        }

        found.Sort(CompareNewestFirst);
        return found.ToArray();
    }

    /// <summary>What the section wrote in the save, for a list to show without loading it; empty when the save can't be read or hasn't the section.</summary>
    public ReadOnlySpan<byte> ReadSection(string slot, string section)
    {
        CheckSlot(slot);
        string problem;
        byte[]? bytes = ReadSave(slot, out problem);
        if (bytes is null)
        {
            return default;
        }

        SaveReader reader = new SaveReader(bytes, _tags);
        ReadHeader(ref reader, slot);
        int count = reader.ReadInt();
        for (int i = 0; i < count; i++)
        {
            string name = reader.ReadText();
            reader.ReadInt();
            ReadOnlySpan<byte> block = reader.ReadBytes();
            if (string.Equals(name, section, StringComparison.Ordinal))
            {
                return block;
            }
        }

        return default;
    }

    /// <summary>Who holds saving off, by tag (a cutscene, a conversation); saving is on again when no one does.</summary>
    public void Hold(Tag reason, bool held)
    {
        int at = _holds.IndexOf(reason);
        if (held && at < 0)
        {
            _holds.Add(reason);
        }
        else if (!held && at >= 0)
        {
            _holds.RemoveAt(at);
        }
    }

    /// <summary>A new game: every section starts again and the time played is zero.</summary>
    public void Reset()
    {
        for (int i = 0; i < _sections.Count; i++)
        {
            _sections[i].Reset();
        }

        PlaySeconds = 0;
    }

    /// <summary>The saves' turn at the frame's end: the save asked for is written, then the load asked for is laid back.</summary>
    public void Update()
    {
        _eventCount = 0;
        if (_writeSlot is not null)
        {
            string slot = _writeSlot;
            _writeSlot = null;
            WriteNow(slot, _writeKind);
        }

        if (_loadSlot is not null)
        {
            string slot = _loadSlot;
            byte[] bytes = _loadBytes!;
            _loadSlot = null;
            _loadBytes = null;
            LoadNow(slot, bytes);
        }
    }

    private void WriteNow(string slot, SaveKindType kind)
    {
        WriteGame(kind);
        string path = slot + Extension;
        string made = path + NewEnd;
        try
        {
            // Written whole beside the slot first, so a write that fails leaves the save there was.
            Stream file = _folder.OpenWrite(made);
            bool whole = false;
            try
            {
                file.Write(_writer.Written);
                whole = true;
            }
            finally
            {
                _folder.CloseWrite(file, whole);
            }

            if (kind == SaveKindType.Automatic)
            {
                for (int age = AutomaticKept; age > 2; age--)
                {
                    MoveOver(slot + "-" + (age - 1) + Extension, slot + "-" + age + Extension);
                }

                MoveOver(path, slot + "-2" + Extension);
            }
            else
            {
                MoveOver(path, path + BackupEnd);
            }

            MoveOver(made, path);
        }
        catch (Exception exception) when (IsFilesProblem(exception))
        {
            _log.Write(LogLevel.Error, "The save " + slot + " was not written: " + exception.Message);
            AddEvent(SaveEventType.Failed, slot);
            return;
        }

        AddEvent(SaveEventType.Written, slot);
    }

    // The running game as a save's bytes, into the writer.
    private void WriteGame(SaveKindType kind)
    {
        _writer.Reset();
        _writer.WriteRaw(Magic);
        _writer.Write(FormatVersion);
        _writer.Write(0UL);
        int header = _writer.BeginBlock();
        _writer.Write((byte)kind);
        _writer.Write((ulong)DateTime.UtcNow.Ticks);
        _writer.Write(PlaySeconds);
        _writer.Write(About);
        _writer.Write(Scene);
        _writer.EndBlock(header);
        _writer.Write(_sections.Count);
        for (int i = 0; i < _sections.Count; i++)
        {
            SaveSection section = _sections[i];
            _writer.Write(section.Name);
            _writer.Write(section.Version);
            int block = _writer.BeginBlock();
            section.Write(_writer);
            _writer.EndBlock(block);
        }

        ulong checksum = Sum(_writer.Written);
        _writer.WriteAt(ChecksumStart, checksum);
    }

    private void LoadNow(string slot, byte[] bytes)
    {
        // The running game is kept, to be laid back should a section break halfway.
        WriteGame(SaveKindType.Automatic);
        byte[] running = _writer.Written.ToArray();
        try
        {
            LayBack(slot, bytes);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _log.Write(LogLevel.Error, "The save " + slot + " broke while it was laid back, so the game goes on as it was.", exception);
            AddEvent(SaveEventType.Failed, slot);
            LayBack(slot, running);
            return;
        }

        AddEvent(SaveEventType.Loaded, slot);
    }

    private void LayBack(string slot, byte[] bytes)
    {
        SaveReader reader = new SaveReader(bytes, _tags);
        SaveInfo info = ReadHeader(ref reader, slot);
        int count = reader.ReadInt();
        string[] names = new string[count];
        int[] versions = new int[count];
        int[] starts = new int[count];
        int[] lengths = new int[count];
        for (int i = 0; i < count; i++)
        {
            names[i] = reader.ReadText();
            versions[i] = reader.ReadInt();
            int rest = reader.Rest.Length;
            SaveReader block = reader.ReadBlock();
            starts[i] = bytes.Length - rest + 4;
            lengths[i] = block.Rest.Length;
        }

        for (int s = 0; s < _sections.Count; s++)
        {
            SaveSection section = _sections[s];
            int at = Array.IndexOf(names, section.Name);
            if (at < 0)
            {
                section.Reset();
                continue;
            }

            SaveReader block = new SaveReader(new ReadOnlySpan<byte>(bytes, starts[at], lengths[at]), _tags);
            section.Read(ref block, versions[at]);
        }

        for (int i = 0; i < count; i++)
        {
            if (Find(names[i]) is null)
            {
                _log.Write(LogLevel.Warning, "The save " + slot + " has a section '" + names[i] + "' that no part registered; it was skipped.");
            }
        }

        PlaySeconds = info.PlaySeconds;
        About = info.About;
        Scene = info.Scene;
    }

    // Whether this game has all the save names, asked of each section before anything is laid back.
    private bool CheckSections(byte[] bytes, string slot, out string problem)
    {
        try
        {
            SaveReader reader = new SaveReader(bytes, _tags);
            ReadHeader(ref reader, slot);
            int count = reader.ReadInt();
            for (int i = 0; i < count; i++)
            {
                string name = reader.ReadText();
                int version = reader.ReadInt();
                SaveReader block = reader.ReadBlock();
                SaveSection? section = Find(name);
                if (section is null)
                {
                    continue;
                }

                if (version > section.Version)
                {
                    problem = "The save " + slot + " was made by a newer game: its section '" + name + "' is version " + version + ".";
                    return false;
                }

                if (!section.Check(ref block, version, out problem))
                {
                    problem = "The save " + slot + " can't be loaded: " + problem;
                    return false;
                }
            }
        }
        catch (InvalidDataException exception)
        {
            problem = "The save " + slot + " is broken: " + exception.Message;
            return false;
        }

        problem = string.Empty;
        return true;
    }

    // The save's bytes, or those of the one its slot held before when it is missing or broken; null with the problem when neither is whole.
    private byte[]? ReadSave(string slot, out string problem)
    {
        string path = slot + Extension;
        byte[]? bytes = ReadWhole(path, slot, out problem);
        if (bytes is null)
        {
            string backupProblem;
            bytes = ReadWhole(path + BackupEnd, slot, out backupProblem);
            if (bytes is not null)
            {
                _log.Write(LogLevel.Warning, problem + " The save before it is read instead.");
            }
        }

        return bytes;
    }

    // The file's bytes, or null with the problem when it can't be read or isn't what was written.
    private byte[]? ReadWhole(string path, string slot, out string problem)
    {
        problem = "The save " + slot + " is missing.";
        if (!_folder.Exists(path))
        {
            return null;
        }

        try
        {
            byte[] bytes = ReadAll(path);
            SaveReader reader = new SaveReader(bytes, _tags);
            ReadHeader(ref reader, slot);
            ulong written = BinaryPrimitives.ReadUInt64LittleEndian(new ReadOnlySpan<byte>(bytes, ChecksumStart, 8));
            if (written != Sum(bytes))
            {
                throw new InvalidDataException("it was changed since it was written.");
            }

            return bytes;
        }
        catch (Exception exception) when (exception is InvalidDataException || IsFilesProblem(exception))
        {
            problem = "The save " + slot + " is broken: " + exception.Message;
            return null;
        }
    }

    private static ulong Sum(ReadOnlySpan<byte> save)
    {
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(save.Slice(ChecksumEnd), hash);
        return BinaryPrimitives.ReadUInt64LittleEndian(hash);
    }

    private void MoveOver(string path, string newPath)
    {
        if (_folder.Exists(path))
        {
            DeleteFile(newPath);
            _folder.Move(path, newPath);
        }
    }

    private void DeleteFile(string path)
    {
        if (_folder.Exists(path))
        {
            _folder.Delete(path);
        }
    }

    private static bool IsFilesProblem(Exception exception)
    {
        return exception is IOException || exception is UnauthorizedAccessException;
    }

    private static SaveInfo ReadHeader(ref SaveReader reader, string slot)
    {
        ReadOnlySpan<byte> magic = reader.ReadRaw(4);
        if (!magic.SequenceEqual(Magic))
        {
            throw new InvalidDataException("it is not a save.");
        }

        int format = reader.ReadInt();
        if (format != FormatVersion)
        {
            throw new InvalidDataException("its format " + format + " is not known.");
        }

        reader.ReadLong();
        SaveReader header = reader.ReadBlock();
        SaveInfo info = new SaveInfo();
        info.Slot = slot;
        info.Kind = (SaveKindType)header.ReadByte();
        ulong ticks = header.ReadLong();
        if (ticks > (ulong)DateTime.MaxValue.Ticks)
        {
            throw new InvalidDataException("its time is no time.");
        }

        info.Written = new DateTime((long)ticks, DateTimeKind.Utc);
        info.PlaySeconds = header.ReadDouble();
        info.About = header.ReadText();
        info.Scene = header.ReadText();
        return info;
    }

    // The file's header alone; false when it can't be read.
    private bool TryReadInfo(string path, string slot, out SaveInfo info)
    {
        const int Start = ChecksumEnd + 4;
        info = default;
        if (!_folder.Exists(path))
        {
            return false;
        }

        try
        {
            using Stream file = _folder.OpenRead(path);
            byte[] start = new byte[Start];
            file.ReadExactly(start);
            int length = BinaryPrimitives.ReadInt32LittleEndian(new ReadOnlySpan<byte>(start, ChecksumEnd, 4));
            if (length < 0 || length > 1 << 20)
            {
                return false;
            }

            if (length < 0 || length > file.Length - Start)
            {
                return false;
            }

            byte[] bytes = new byte[Start + length];
            Array.Copy(start, bytes, Start);
            file.ReadExactly(new Span<byte>(bytes, Start, length));
            SaveReader reader = new SaveReader(bytes, _tags);
            info = ReadHeader(ref reader, slot);
            return true;
        }
        catch (Exception exception) when (exception is InvalidDataException || IsFilesProblem(exception))
        {
            return false;
        }
    }

    private static int CompareNewestFirst(SaveInfo left, SaveInfo right)
    {
        int byTime = right.Written.CompareTo(left.Written);
        if (byTime != 0)
        {
            return byTime;
        }

        return string.CompareOrdinal(left.Slot, right.Slot);
    }

    private byte[] ReadAll(string path)
    {
        using Stream file = _folder.OpenRead(path);
        return BuiltReader.ReadAll(file);
    }

    private SaveSection? Find(string name)
    {
        for (int i = 0; i < _sections.Count; i++)
        {
            if (string.Equals(_sections[i].Name, name, StringComparison.Ordinal))
            {
                return _sections[i];
            }
        }

        return null;
    }

    private void AddEvent(SaveEventType type, string slot)
    {
        if (_eventCount == _events.Length)
        {
            Array.Resize(ref _events, _eventCount * 2);
        }

        _events[_eventCount] = new SaveEvent(type, slot);
        _eventCount++;
    }

    private static void CheckSlot(string slot)
    {
        if (slot.Length == 0)
        {
            throw new ArgumentException("A save slot has a name.", nameof(slot));
        }

        for (int i = 0; i < slot.Length; i++)
        {
            char c = slot[i];
            bool plain = char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_';
            if (!plain)
            {
                throw new ArgumentException("A save slot is a plain file name: letters, digits, '-' and '_'.", nameof(slot));
            }
        }
    }
}
