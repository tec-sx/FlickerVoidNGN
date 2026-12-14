namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>A tag a music area asks for, on its chip in the viewport, with the theme colour of what it brings in (null when nothing open does).</summary>
public readonly record struct AreaAsk(string Tag, string? ThemeKey);
