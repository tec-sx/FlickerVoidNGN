namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>A value a character file sets differently from the file it extends, as the property names leading to it.</summary>
public sealed class CharacterChange(IReadOnlyList<string> path)
{
    /// <summary>The property names from the file's top, each a whole name even when it holds dots, such as <c>Hit.Front</c>.</summary>
    public IReadOnlyList<string> Path { get; } = path;

    public override string ToString()
    {
        return string.Join(" · ", Path);
    }
}
