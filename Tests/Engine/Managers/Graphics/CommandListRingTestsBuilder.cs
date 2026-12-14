using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;

namespace Straylight.Engine.Managers.Graphics.Tests;

/// <summary>A ring of command lists over a real device with validation on; disposing it fails the test on any error the device logged.</summary>
internal sealed class CommandListRingTestsBuilder : IDisposable
{
    private readonly GraphicsDeviceTestsBuilder _deviceBuilder = new GraphicsDeviceTestsBuilder();
    private GraphicsDevice? _device;

    public GraphicsDevice Device
    {
        get
        {
            if (_device == null)
            {
                _device = _deviceBuilder.Build();
            }

            return _device;
        }
    }

    public CommandListRing Build(int count)
    {
        return new CommandListRing(Device, count);
    }

    /// <summary>Closes the device, which reports every Vulkan object still alive as an error.</summary>
    public List<string> CloseDevice()
    {
        if (_device != null)
        {
            _device.Dispose();
            _device = null;
        }

        return _deviceBuilder.GetErrors();
    }

    public void Dispose()
    {
        if (_device != null)
        {
            _device.Dispose();
        }

        _deviceBuilder.Dispose();
    }
}
