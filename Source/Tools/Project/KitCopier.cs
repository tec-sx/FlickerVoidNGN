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

    private const string EngineProperty = "$(FlickerVoidEngine)";

    private readonly KitCatalog _kits;

    public KitCopier(KitCatalog kits)
    {
        _kits = kits;
    }

    /// <summary>Copies the kit, and the kits it needs, where the game has no such module, adding the name of each one copied.</summary>
    public void Copy(GameFolder game, string kit, List<string> copied)
    {
        string target = game.GetModuleFolder(kit);
        if (Directory.Exists(target))
        {
            return;
        }

        string? source = _kits.FindFolder(kit);
        if (source is null)
        {
            string names = string.Join(", ", _kits.Names);
            throw new DirectoryNotFoundException("Source/" + kit + " isn't there and the engine has no kit of that name to copy. Its kits are " + names + ".");
        }

        string? commit = GitCommand.Run(_kits.Engine, 0, "rev-parse", "HEAD");

        // Under another name until it is whole, as two builds may ask at once.
        string unfinished = target + "." + Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Write(source, unfinished, game.Name, commit);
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
        string project = game.GetModuleProject(kit);
        XDocument document = XDocument.Load(project);
        foreach (XElement reference in document.Descendants("ProjectReference"))
        {
            string path = (string)reference.Attribute("Include")!;
            string name = Path.GetFileNameWithoutExtension(path);
            if (name.StartsWith(game.Name + ".", StringComparison.Ordinal))
            {
                string needed = name.Substring(game.Name.Length + 1);
                Copy(game, needed, copied);
            }
        }
    }

    /// <summary>Writes the kit in <paramref name="source"/> as the module of the game <paramref name="name"/> into <paramref name="target"/>.</summary>
    public void Write(string source, string target, string name, string? commit)
    {
        string newPrefix = name + ".";
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source, file);
            string renamed = relative.Replace(KitCatalog.Prefix, newPrefix, StringComparison.Ordinal);
            string written = Path.Combine(target, renamed);
            string folder = Path.GetDirectoryName(written)!;
            Directory.CreateDirectory(folder);
            string type = Path.GetExtension(file);
            if (type != ".cs" && type != ".xaml" && type != ".xml" && type != ".csproj")
            {
                File.Copy(file, written);
                continue;
            }

            string text = File.ReadAllText(file);
            if (type == ".csproj")
            {
                text = MoveProject(text, source, commit);
            }

            string named = text.Replace(KitCatalog.Prefix, newPrefix, StringComparison.Ordinal);
            File.WriteAllText(written, named);
        }
    }

    /// <summary>The kit's project with its references as a game writes them: the engine by its property, a kit in the folder beside.</summary>
    private string MoveProject(string text, string source, string? commit)
    {
        XDocument document = XDocument.Parse(text, LoadOptions.PreserveWhitespace);
        foreach (XElement reference in document.Descendants("ProjectReference"))
        {
            XAttribute include = reference.Attribute("Include")!;
            string file = Path.GetFileName(include.Value);
            if (file.StartsWith(KitCatalog.Prefix, StringComparison.Ordinal))
            {
                string kit = Path.GetFileNameWithoutExtension(file).Substring(KitCatalog.Prefix.Length);
                include.Value = "../" + kit + "/" + file;
                continue;
            }

            string full = Path.GetFullPath(include.Value, source);
            string relative = Path.GetRelativePath(_kits.Engine, full);
            include.Value = EngineProperty + relative.Replace('\\', '/');
        }

        if (commit is not null)
        {
            XElement property = new XElement(CommitProperty, commit.Trim());
            XElement group = new XElement("PropertyGroup", "\n    ", property, "\n  ");
            XComment note = new XComment(" The engine's commit this copy of its kit is from: \"straylight kit compare\" shows what changed there and here since. ");
            document.Root!.AddFirst("\n  ", note, "\n  ", group);
        }

        return document.ToString(SaveOptions.DisableFormatting) + "\n";
    }
}
