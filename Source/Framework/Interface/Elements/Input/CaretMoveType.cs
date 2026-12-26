namespace Straylight.Framework.Elements.Input;

/// <summary>Where a caret goes from where it is, and what is erased with it.</summary>
public enum CaretMoveType : byte
{
    /// <summary>To the letter before it or after it.</summary>
    Before,
    After,

    /// <summary>To where the word before it begins, and to where the next one does.</summary>
    WordBefore,
    WordAfter,

    Start,
    End,
}
