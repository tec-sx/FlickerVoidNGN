using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;

namespace Straylight.Framework.Rules;

/// <summary>How deep effects are inside effects now, so lists that apply each other in a ring are stopped instead of ending the process.</summary>
internal sealed class EffectDepth
{
    /// <summary>Deeper than any chain written on purpose.</summary>
    private const int Most = 16;

    public LogCategory? Log;

    private int _depth;
    private bool _looping;
    private string _told = string.Empty;

    /// <summary>Whether the chain was found to loop: every list in it applies nothing more.</summary>
    public bool IsLooping
    {
        get
        {
            return _looping;
        }
    }

    /// <summary>A list is about to apply its effects, the first being of the type its file names.</summary>
    public void Enter(string type)
    {
        _depth++;
        if (_depth <= Most)
        {
            return;
        }

        _looping = true;
        if (Log is not null && _told != type)
        {
            _told = type;
            Log.Write(LogLevel.Warning, "Effects apply each other in a ring, so they were stopped " + Most + " deep; one of them is '" + type + "'.");
        }
    }

    public void Leave()
    {
        _depth--;
        if (_depth == 0)
        {
            _looping = false;
        }
    }
}
