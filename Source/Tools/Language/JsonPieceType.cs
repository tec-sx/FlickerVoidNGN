namespace Straylight.Tools.Language;

/// <summary>What a part of a JSON text is; missing where a value was not written yet.</summary>
internal enum JsonPieceType
{
    Missing,
    Object,
    Array,
    Text,
    Number,
    True,
    False,
    Null,
}
