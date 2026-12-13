using System;

using Straylight.Engine.Managers.Graphics.Devices;

namespace Straylight.Engine.Managers.Graphics.Commands;

/// <summary>
/// A command list for each frame in flight, handed out in turn, so beginning a frame's list waits only for the GPU to finish the
/// frame that used it last, not the one just submitted.
/// </summary>
public sealed class CommandListRing : IDisposable
{
    private readonly CommandList[] _lists;
    private int _next;

    public CommandListRing(GraphicsDevice device, int count)
    {
        _lists = new CommandList[count];
        for (int index = 0; index < count; index++)
        {
            _lists[index] = device.CreateCommandList();
        }
    }

    public CommandList Next()
    {
        CommandList list = _lists[_next];
        _next = (_next + 1) % _lists.Length;
        return list;
    }

    public void Dispose()
    {
        foreach (CommandList list in _lists)
        {
            list.Dispose();
        }
    }
}
