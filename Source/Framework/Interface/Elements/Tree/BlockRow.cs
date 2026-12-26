namespace Straylight.Framework.Elements.Tree;

/// <summary>Elements made together, as they are on the screen: where they stand in the tree, what they lie in and what they show.</summary>
internal struct BlockRow
{
    public ViewPlan View;
    public PlanBlock Plan;

    /// <summary>The first of its elements.</summary>
    public int Start;

    /// <summary>The block around it and the element of that one it lies in; none for a view on its own.</summary>
    public int Around;
    public int Host;

    /// <summary>The first and the last of its elements that lie in no other of it.</summary>
    public int FirstTop;
    public int LastTop;

    /// <summary>Its first row among the models read.</summary>
    public int Scopes;

    /// <summary>The model or text it shows.</summary>
    public object? Item;

    /// <summary>Whether a list being compared with its elements still has it.</summary>
    public bool IsKept;
}
