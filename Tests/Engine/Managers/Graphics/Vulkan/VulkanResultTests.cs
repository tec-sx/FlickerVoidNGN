using Silk.NET.Vulkan;

using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Vulkan;

namespace Straylight.Engine.Managers.Graphics.Tests.Vulkan;

public sealed class VulkanResultTests
{
    [Fact]
    public void PassesASuccess()
    {
        Action check = () => VulkanResult.Check(Result.Success);

        check.Should().NotThrow();
    }

    [Theory]
    [InlineData(Result.ErrorOutOfDeviceMemory, "VK_ERROR_OUT_OF_DEVICE_MEMORY", true, false)]
    [InlineData(Result.ErrorOutOfHostMemory, "VK_ERROR_OUT_OF_HOST_MEMORY", true, false)]
    [InlineData(Result.ErrorDeviceLost, "VK_ERROR_DEVICE_LOST", false, true)]
    [InlineData(Result.ErrorFormatNotSupported, "VK_ERROR_FORMAT_NOT_SUPPORTED", false, false)]
    public void AFailureIsAnExceptionThatCarriesTheResult(Result result, string name, bool outOfMemory, bool deviceLost)
    {
        Action check = () => VulkanResult.Check(result);

        GraphicsException thrown = check.Should().Throw<GraphicsException>().Which;
        thrown.Code.Should().Be((int)result);
        thrown.ResultName.Should().Be(name);
        thrown.IsOutOfMemory.Should().Be(outOfMemory);
        thrown.IsDeviceLost.Should().Be(deviceLost);
        thrown.Message.Should().Be("Vulkan call failed: " + name + ".");
        thrown.Should().BeAssignableTo<InvalidOperationException>("code that caught the old exception still does");
    }
}
