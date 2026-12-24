using System.Collections.Generic;
using Straylight.Framework.Elements.Markup;

namespace Straylight.Framework.Elements;

/// <summary>What is wrong with the views and styles in use, each told once: the interface goes on without what is wrong.</summary>
public sealed class ViewProblems
{
    private readonly List<string> _messages = new List<string>();

    public IReadOnlyList<string> Messages
    {
        get
        {
            return _messages;
        }
    }

    /// <summary>Goes up with every new one, and as they are forgotten.</summary>
    public int Version { get; private set; }

    public void Add(string message)
    {
        if (!_messages.Contains(message))
        {
            _messages.Add(message);
            Version++;
        }
    }

    public void Clear()
    {
        if (_messages.Count > 0)
        {
            _messages.Clear();
            Version++;
        }
    }

    internal void Add(MarkupAttribute place, string problem)
    {
        MarkupException told = new MarkupException(place, problem);
        Add(told.Message);
    }
}
