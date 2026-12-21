using Silk.NET.Vulkan;

using Straylight.Engine.Managers.Graphics.Devices;

namespace Straylight.Engine.Managers.Graphics.Tests.Devices;

public sealed class DeviceFaultTextTests
{
    [Fact]
    public void WritesTheDriversDescriptionItsVendorsEntriesAndTheAddresses()
    {
        DeviceFaultAddressInfoEXT[] addresses = new DeviceFaultAddressInfoEXT[2];
        addresses[0].AddressType = DeviceFaultAddressTypeEXT.ReadInvalidExt;
        addresses[0].ReportedAddress = 0x7F001000;
        addresses[0].AddressPrecision = 0x1000;
        addresses[1].AddressType = DeviceFaultAddressTypeEXT.InstructionPointerFaultExt;
        addresses[1].ReportedAddress = 0x40;
        addresses[1].AddressPrecision = 1;
        string[] vendorTexts = new string[] { "Xid 79: the GPU fell off the bus" };
        ulong[] vendorCodes = new ulong[] { 79 };
        ulong[] vendorData = new ulong[] { 0xBEEF };

        string text = DeviceFaultText.Describe("The channel hung", addresses, vendorTexts, vendorCodes, vendorData);

        text.Should().Be(
            "The driver's fault report: The channel hung. Vendor: Xid 79: the GPU fell off the bus (code 0x4F, data 0xBEEF)."
            + " Address: an invalid read at 0x7F001000, exact to 0x1000 bytes. Address: the instruction that faulted at 0x40, exact to 0x1 bytes.");
    }

    [Fact]
    public void SaysSoWhenTheDriverDescribesNothing()
    {
        string text = DeviceFaultText.Describe("", default, default, default, default);

        text.Should().Be("The driver's fault report: no description.");
    }
}
