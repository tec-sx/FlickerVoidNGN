using System.Globalization;
using System.Xml.Linq;

namespace Straylight.Tools.Project;

/// <summary>
/// Copies a kit into a game, where it becomes the game's own module under the game's name (<c>Straylight.Kits.Story</c> is
/// <c>Bleeders.Story</c> then). A module's folder that is there is never written to.
/// </summary>
public sealed class KitCopier
{
    /// <summary>The property of a copied kit's project that names the engine's commit it is from.</summary>
    public const string CommitProperty = "KitCommit";

    private readonly ProjectCatalog _kits;

    public KitCopier(ProjectCatalog kits)
    {
        _kits = kits;
    }

    /// <summary>Copies the kit, and the kits it uses, where the game has no such module, adding the name of each one copied.</summary>
    public void Copy(GameFolder game, string kit, List<string> copied)
    {
        string target = game.GetModuleFolder(kit);
        if (Directory.Exists(target))
        {
            return;
        }

        if (_kits.FindFolder(kit) is null)
        {
            string names = string.Join(", ", _kits.Names);
            throw new DirectoryNotFoundException("Source/" + kit + " isn't there and the engine has no kit of that name to copy. Its kits are " + names + ".");
        }

        string? commit = GitCommand.Run(_kits.Engine, 0, "rev-parse", "HEAD");

        // Under another name until it is whole, as two builds may ask at once.
        string unfinished = target + "." + Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
        Write(kit, unfinished, game.Name, commit);
        try
        {
            Directory.Move(unfinished, target);
        }
        catch (IOException) when (Directory.Exists(target))
        {
            Directory.Delete(unfinished, true);
            return;
        }

        copied.Add(kit);
        foreach (string used in _kits.FindUses(kit, _kits))
        {
            Copy(game, used, copied);
        }
    }

    /// <summary>Writes the kit as the module of the game <paramref name="name"/> into the folder <paramref name="target"/>.</summary>
    public void Write(string kit, string target, string name, string? commit)
    {
        string source = _kits.FindFolder(kit)!;
        RenamedCopy.Write(source, target, _kits.Prefix, name + ".");
        string project = Path.Combine(target, name + "." + kit + ".csproj");
        XDocument document = XDocument.Load(project, LoadOptions.PreserveWhitespace);
        foreach (XElement reference in document.Descendants("ProjectReference"))
        {
            XAttribute include = reference.Attribute("Include")!;
            include.Value = MoveReference(include.Value, source, name);
        }

        foreach (XElement import in document.Descendants("Import"))
        {
            XAttribute path = import.Attribute("Project")!;
            path.Value = MoveReference(path.Value, source, name);
        }

        if (commit is not null)
        {
            XElement property = new XElement(CommitProperty, commit.Trim());
            XElement group = new XElement("PropertyGroup", "\n    ", property, "\n  ");
            XComment note = new XComment(" The engine's commit this copy of its kit is from: \"straylight kit compare\" shows what changed there and here since. ");
            document.Root!.AddFirst("\n  ", note, "\n  ", group);
        }

        File.WriteAllText(project, document.ToString(SaveOptions.DisableFormatting));
    }

    /// <summary>A kit's reference as a game writes it: the engine's projects by the engine's property, another kit in the folder beside.</summary>
    private string MoveReference(string path, string source, string name)
    {
        string project = Path.GetFileNameWithoutExtension(path);
        if (project.StartsWith(name + ".", StringComparison.Ordinal))
        {
            string kit = project.Substring(name.Length + 1);
            return "../" + kit + "/" + project + ".csproj";
        }

        string full = Path.GetFullPath(path, source);
        string relative = Path.GetRelativePath(_kits.Engine, full);
        return "$(FlickerVoidEngine)" + relative.Replace('\\', '/');
    }
}
