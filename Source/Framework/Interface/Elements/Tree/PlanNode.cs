using System;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;

namespace Straylight.Framework.Elements.Tree;

/// <summary>What every element made from the same tag of a view shares.</summary>
internal sealed class PlanNode
{
    public const int None = -1;

    public readonly TemplateNode Template;
    public readonly ElementType Type;

    /// <summary>The block it is made with, its place in that, and its parent's; none for one that lies in the block's host.</summary>
    public int Block;
    public int Local;
    public int Parent = None;

    /// <summary>The first that lies in it and the next in the same, of its block.</summary>
    public int First = None;
    public int Next = None;

    /// <summary>The block made for each item of its list, or none.</summary>
    public int Items = None;

    /// <summary>Its style while no rule but the ones that always hold does.</summary>
    public int Style;

    public PlanStep[] Steps = Array.Empty<PlanStep>();

    /// <summary>The styles found for it so far.</summary>
    public StyleVariant[] Variants = Array.Empty<StyleVariant>();

    /// <summary>What its models say of its style.</summary>
    public PlanBinding[] BoundStyles = Array.Empty<PlanBinding>();

    /// <summary>What the file itself says of it.</summary>
    public PlanBinding[] Attributes = Array.Empty<PlanBinding>();

    /// <summary>The method that runs as it is pressed, the one the keys run instead, and the properties told the item in focus and the item chosen.</summary>
    public PlanBinding? Press;
    public PlanBinding? Accept;
    public PlanBinding? Focused;
    public PlanBinding? Chosen;

    /// <summary>What a slider's value, and a map's scale and middle, come from and are told to.</summary>
    public PlanBinding? Value;
    public PlanBinding? Zoom;
    public PlanBinding? Center;

    public string? Id;

    /// <summary>What it is of the slider or scroll it lies in, and that one, as the block counts them.</summary>
    public ElementPartType Part;
    public int PartOf = None;

    /// <summary>What lies in a slider or scroll as a part of it, by the kind of part; none for one it hasn't.</summary>
    public int[] Parts = Array.Empty<int>();

    public ElementStates Watched;
    public bool IsWatchedFromInside;

    /// <summary>Whether a rule asks for another element's states.</summary>
    public bool AsksOthers;

    /// <summary>Whether its place, turn, scale or solidity comes and goes, so what lies in it is best moved as one.</summary>
    public bool IsMover;

    /// <summary>Whether it takes the focus unless told otherwise.</summary>
    public bool IsControl;

    /// <summary>Whether it has a control of its own that places what lies in it, and whether the pointer acts on that.</summary>
    public bool IsActing;
    public bool TakesPointer;

    public PlanNode(TemplateNode template)
    {
        Template = template;
        Type = template.Type;
        Watched = template.Watched;
        IsWatchedFromInside = template.IsWatchedFromInside;
        IsControl = Type == ElementType.Button || Type == ElementType.Slider || Type == ElementType.Field;
        TakesPointer = Type == ElementType.Slider || Type == ElementType.Field || Type == ElementType.Scroll || Type == ElementType.PanZoom || Type == ElementType.Stage;
        IsActing = TakesPointer || Type == ElementType.Pages;
        if (IsActing)
        {
            Parts = new int[(int)ElementPartType.Caret + 1];
            Array.Fill(Parts, None);
        }
    }
}
