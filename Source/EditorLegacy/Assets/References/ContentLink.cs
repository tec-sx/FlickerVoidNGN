namespace FlickerVoid.EditorLegacy.Assets.References;

/// <summary>One file naming another, where in it (<c>Innkeeper › dialogue</c>) and how.</summary>
public sealed record ContentLink(string From, string To, string Where, ContentLinkKind Kind);
