using System;
using System.IO;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Behaviour;

/// <summary>Reads <c>.slstates</c> files for the Resource Manager, each task through the kind its type names.</summary>
internal sealed class StateTreeLoader : IResourceLoader<StateTree>
{
    private readonly BehaviourTaskTypes _types;
    private readonly RuleTypes _rules;
    private readonly TagRegistry _tags;

    public StateTreeLoader(BehaviourTaskTypes types, RuleTypes rules, TagRegistry tags)
    {
        _types = types;
        _rules = rules;
        _tags = tags;
    }

    public bool CanSave
    {
        get
        {
            return false;
        }
    }

    public StateTree Load(Stream file, string path)
    {
        MemoryStream copy = new MemoryStream();
        file.CopyTo(copy);
        ReadOnlySpan<byte> text = copy.GetBuffer().AsSpan(0, (int)copy.Length);
        if (text.Length >= 3 && text[0] == 0xEF && text[1] == 0xBB && text[2] == 0xBF)
        {
            text = text.Slice(3);
        }

        return StateTree.Read(text, path, _types, _rules, _tags);
    }

    public void Save(StateTree resource, Stream file)
    {
        throw new NotSupportedException("State trees are written by the editor.");
    }
}
