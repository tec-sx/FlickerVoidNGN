using Straylight.Framework.Interface.UI.Menus;

namespace Straylight.Framework.Interface.UI.Tests.Menus;

/// <summary>A pager of so many items a page, over no items yet.</summary>
public static class PagerTestsBuilder
{
    public static Pager Build(int pageSize)
    {
        return new Pager(pageSize);
    }
}
