using System.ComponentModel.Composition;
using Microsoft.VisualStudio.LanguageServer.Client;
using Microsoft.VisualStudio.Utilities;

namespace Straylight.Tools.VisualStudio;

/// <summary>
/// The files the language server is asked about, those a game writes schemas for. The other files of a game are only coloured, by the
/// extensions in the grammar. Visual Studio reads and sets these fields itself.
/// </summary>
internal static class StraylightContent
{
    public const string Name = "straylight";

    [Export]
    [Name(Name)]
    [BaseDefinition(CodeRemoteContentDefinition.CodeRemoteContentTypeName)]
    internal static ContentTypeDefinition? Type;

    [Export]
    [FileExtension(".sldata")]
    [ContentType(Name)]
    internal static FileExtensionToContentTypeDefinition? Data;

    [Export]
    [FileExtension(".slquest")]
    [ContentType(Name)]
    internal static FileExtensionToContentTypeDefinition? Quest;

    [Export]
    [FileExtension(".slspeaker")]
    [ContentType(Name)]
    internal static FileExtensionToContentTypeDefinition? Speaker;

    [Export]
    [FileExtension(".slproject")]
    [ContentType(Name)]
    internal static FileExtensionToContentTypeDefinition? Project;

    [Export]
    [FileExtension(".slsettings")]
    [ContentType(Name)]
    internal static FileExtensionToContentTypeDefinition? Settings;

    [Export]
    [FileExtension(".slinput")]
    [ContentType(Name)]
    internal static FileExtensionToContentTypeDefinition? Input;

    [Export]
    [FileExtension(".sltags")]
    [ContentType(Name)]
    internal static FileExtensionToContentTypeDefinition? Tags;
}
