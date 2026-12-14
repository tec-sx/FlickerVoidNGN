namespace FlickerVoid.EditorLegacy.Controls;

/// <summary>A run of a marked text, bold or plain.</summary>
public readonly record struct MarkedPart(string Text, bool IsBold);
