using FlickerVoid.EngineLegacy.Graphics.Devices;

namespace FlickerVoid.EngineLegacy.Graphics.Commands;

/// <summary>
/// A command list for each frame in flight, handed out in turn, so beginning a frame's list waits only for the GPU to finish the
/// frame that used it last, not the one just submitted.
/// </summary>
public sealed class CommandListRing : IDisposable
{
    private readonly ICommandList[] _lists;
    private int _next;

    public CommandListRing(IGraphicsDevice device, int count)
    {
        _lists = new ICommandList[count];
        for (int index = 0; index < count; index++)
        {
            _lists[index] = device.CreateCommandList();
        }
    }

    public ICommandList Next()
    {
        ICommandList list = _lists[_next];
        _next = (_next + 1) % _lists.Length;
        return list;
    }

    public void Dispose()
    {
        foreach (ICommandList list in _lists)
        {
            list.Dispose();
        }
    }
}
