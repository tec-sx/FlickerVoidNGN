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

    public SaveManager Build()
    {
        return new SaveManager(Folder, Tags, Resources.Log.Category("Saves"));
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
        }

        public override void Reset()
        {
            Value = 0;
            WasReset = true;
        }
    }
}
