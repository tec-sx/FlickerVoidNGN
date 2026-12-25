using Straylight.Engine.Services.Resources;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Tests.Saves;

public sealed class SaveManagerTestsBuilder : IDisposable
{
    public SaveManagerTestsBuilder()
    {
        Resources = new TestResources();
        Folder = new MemoryFileSource("saves");
        Tags = new TagRegistry();
    }

    public TestResources Resources { get; }

    public MemoryFileSource Folder { get; }

    public TagRegistry Tags { get; }

    /// <summary>Whether the disk takes no more: opening a file to write throws.</summary>
    public bool IsFull { get; set; }

    /// <summary>The saves on a disk that <see cref="IsFull"/> can fill.</summary>
    public SaveManager BuildOnDisk()
    {
        IFileSource disk = Substitute.For<IFileSource>();
        disk.Exists(Arg.Any<string>()).Returns(call => Folder.Exists(call.Arg<string>()));
        disk.OpenRead(Arg.Any<string>()).Returns(call => Folder.OpenRead(call.Arg<string>()));
        disk.OpenWrite(Arg.Any<string>()).Returns(call => IsFull ? throw new IOException("There is not enough space on the disk.") : Folder.OpenWrite(call.Arg<string>()));
        disk.When(source => source.CloseWrite(Arg.Any<Stream>(), Arg.Any<bool>())).Do(call => Folder.CloseWrite(call.Arg<Stream>(), call.Arg<bool>()));
        disk.When(source => source.Delete(Arg.Any<string>())).Do(call => Folder.Delete(call.Arg<string>()));
        disk.When(source => source.Move(Arg.Any<string>(), Arg.Any<string>())).Do(call => Folder.Move(call.ArgAt<string>(0), call.ArgAt<string>(1)));
        return new SaveManager(disk, Tags, Resources.Log.Category("Saves"));
    }

    public SaveManager Build()
    {
        return new SaveManager(Folder, Tags, Resources.Log.Category("Saves"));
    }

    public byte[] ReadBytes(string path)
    {
        using Stream file = Folder.OpenRead(path);
        byte[] bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        return bytes;
    }

    public void WriteBytes(string path, byte[] bytes)
    {
        Stream file = Folder.OpenWrite(path);
        file.Write(bytes);
        Folder.CloseWrite(file, true);
    }

    /// <summary>Changes one byte of the file, counted from its end when below zero.</summary>
    public void Damage(string path, int at)
    {
        byte[] bytes = ReadBytes(path);
        if (at < 0)
        {
            at += bytes.Length;
        }

        bytes[at] ^= 0x55;
        WriteBytes(path, bytes);
    }

    public void Dispose()
    {
        Resources.Dispose();
    }

    /// <summary>A part's state: numbers it writes in order, and how it was last read back.</summary>
    public sealed class CounterSection : SaveSection
    {
        private readonly string _name;
        private readonly int _version;

        public CounterSection(string name, int version)
        {
            _name = name;
            _version = version;
        }

        public int Value;
        public int ReadVersion = -1;
        public bool WasReset;

        /// <summary>A value whose reading throws, as a part's bug would.</summary>
        public int BreaksOn = -1;

        public override string Name
        {
            get
            {
                return _name;
            }
        }

        public override int Version
        {
            get
            {
                return _version;
            }
        }

        public override void Write(SaveWriter writer)
        {
            writer.Write(Value);
        }

        public override void Read(ref SaveReader reader, int version)
        {
            Value = reader.ReadInt();
            ReadVersion = version;
            if (Value == BreaksOn)
            {
                throw new KeyNotFoundException("The well is not there.");
            }
        }

        public override void Reset()
        {
            Value = 0;
            WasReset = true;
        }
    }
}
