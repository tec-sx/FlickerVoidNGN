namespace Straylight.Extensions.Props.Files;

/// <summary>What a person does with a loose prop: what its weight and size allow, or only that.</summary>
public enum PropHandleType : byte
{
    Auto,
    None,
    Carry,
    Drag,
}
