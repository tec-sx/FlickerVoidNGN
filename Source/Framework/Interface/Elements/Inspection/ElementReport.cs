using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Inspection;

/// <summary>What an element is, where it lies and why it looks as it does.</summary>
public sealed class ElementReport
{
    /// <summary>Its tag with its classes and its id, as a style would name it: <c>Row.card.wide#first</c>.</summary>
    public string Name = string.Empty;

    /// <summary>The tags that make it, each with where it stands: its own, then those of the components it is the outermost element of.</summary>
    public readonly List<ReportLine> Tags = new List<ReportLine>();

    /// <summary>The elements it lies in, the nearest first.</summary>
    public readonly List<string> Around = new List<string>();

    /// <summary>Where it lies in the one around it and how large it is, in the view's units.</summary>
    public Vector2 Position;
    public Vector2 Size;

    /// <summary>The states it is in now, and their names as a style asks for them.</summary>
    public ElementStates States;
    public string StateNames = string.Empty;

    /// <summary>What its models give it: the attribute as the file writes it, and what it is now.</summary>
    public readonly List<ReportLine> Readings = new List<ReportLine>();

    /// <summary>The rules that can speak of it, the one with the last word first.</summary>
    public readonly List<ReportRule> Rules = new List<ReportRule>();
}
