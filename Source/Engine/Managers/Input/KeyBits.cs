using System.Runtime.CompilerServices;

namespace Straylight.Engine.Managers.Input;

/// <summary>One bit per key, for key numbers 0 to 255.</summary>
[InlineArray(4)]
internal struct KeyBits
{
    private ulong _element;
}
