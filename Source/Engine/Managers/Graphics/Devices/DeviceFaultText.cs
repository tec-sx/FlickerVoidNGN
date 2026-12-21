using System;
using System.Globalization;
using System.Text;

using Silk.NET.Vulkan;

namespace Straylight.Engine.Managers.Graphics.Devices;

/// <summary>Writes a driver's fault report (VK_EXT_device_fault) as a line for the log.</summary>
internal static class DeviceFaultText
{
    /// <summary>
    /// The driver's own description, what its vendor adds (a text, a code and a number each) and the memory addresses involved, each
    /// with what was done there and how exactly the driver knows it.
    /// </summary>
    public static string Describe(string description, ReadOnlySpan<DeviceFaultAddressInfoEXT> addresses, ReadOnlySpan<string> vendorTexts, ReadOnlySpan<ulong> vendorCodes, ReadOnlySpan<ulong> vendorData)
    {
        StringBuilder text = new StringBuilder();
        text.Append("The driver's fault report: ");
        if (description.Length == 0)
        {
            text.Append("no description");
        }
        else
        {
            text.Append(description);
        }

        text.Append('.');
        for (int index = 0; index < vendorTexts.Length; index++)
        {
            text.Append(" Vendor: ");
            text.Append(vendorTexts[index]);
            text.Append(" (code 0x");
            text.Append(vendorCodes[index].ToString("X", CultureInfo.InvariantCulture));
            text.Append(", data 0x");
            text.Append(vendorData[index].ToString("X", CultureInfo.InvariantCulture));
            text.Append(").");
        }

        for (int index = 0; index < addresses.Length; index++)
        {
            DeviceFaultAddressInfoEXT address = addresses[index];
            text.Append(" Address: ");
            text.Append(NameOf(address.AddressType));
            text.Append(" at 0x");
            text.Append(address.ReportedAddress.ToString("X", CultureInfo.InvariantCulture));
            text.Append(", exact to 0x");
            text.Append(address.AddressPrecision.ToString("X", CultureInfo.InvariantCulture));
            text.Append(" bytes.");
        }

        return text.ToString();
    }

    private static string NameOf(DeviceFaultAddressTypeEXT type)
    {
        switch (type)
        {
            case DeviceFaultAddressTypeEXT.ReadInvalidExt:
                return "an invalid read";
            case DeviceFaultAddressTypeEXT.WriteInvalidExt:
                return "an invalid write";
            case DeviceFaultAddressTypeEXT.ExecuteInvalidExt:
                return "an invalid execute";
            case DeviceFaultAddressTypeEXT.InstructionPointerUnknownExt:
                return "the instruction pointer, cause unknown";
            case DeviceFaultAddressTypeEXT.InstructionPointerInvalidExt:
                return "an invalid instruction";
            case DeviceFaultAddressTypeEXT.InstructionPointerFaultExt:
                return "the instruction that faulted";
            default:
                return "no access";
        }
    }
}
