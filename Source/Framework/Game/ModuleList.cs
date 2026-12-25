using System;

namespace Straylight.Framework;

/// <summary>The loaded modules, in load order. Looked up once, when a module starts, never in a frame. Pattern: Registry.</summary>
public sealed class ModuleList
{
    private readonly GameModule[] _modules;

    internal ModuleList(GameModule[] modules)
    {
        _modules = modules;
    }

    public ReadOnlySpan<GameModule> All
    {
        get
        {
            return _modules;
        }
    }

    /// <summary>The first module of the class; throws when the game has none.</summary>
    public T Get<T>() where T : GameModule
    {
        T? module;
        if (!TryGet(out module))
        {
            throw new InvalidOperationException("The game has no " + typeof(T).Name + ": its extension or module isn't listed in Config/Build.props.");
        }

        return module!;
    }

    public bool TryGet<T>(out T? module) where T : GameModule
    {
        for (int i = 0; i < _modules.Length; i++)
        {
            module = _modules[i] as T;
            if (module is not null)
            {
                return true;
            }
        }

        module = null;
        return false;
    }
}
