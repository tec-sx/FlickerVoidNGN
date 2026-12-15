namespace Straylight.Extensions.Interface.Debug.Tests;

public sealed class DebugKeysTests
{
    [Fact]
    public void NamesAnImGuiKeyForEachKeyOnce()
    {
        DebugKeys.ImGuiKeys.Should().HaveCount(DebugKeys.Keys.Length);
        DebugKeys.Keys.Should().OnlyHaveUniqueItems();
        DebugKeys.ImGuiKeys.Should().OnlyHaveUniqueItems();
    }
}
