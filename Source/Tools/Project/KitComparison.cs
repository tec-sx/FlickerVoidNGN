using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace Straylight.Tools.Project;

/// <summary>
/// What changed in a game's copied kits, in the engine and in the game, since each was copied. The kit is written again as it was
/// at the commit its project names and as it is now, both under the game's name, and git compares the three.
/// </summary>
public sealed class KitComparison : IDisposable
{
    private readonly KitCatalog _kits;
    private readonly GameFolder _game;
    private readonly DirectoryInfo _work;

    public KitComparison(KitCatalog kits, GameFolder game)
    {
        _kits = kits;
        _game = game;
        _work = Directory.CreateTempSubdirectory("straylight-kits-");
    }

    public void Dispose()
    {
        _work.Delete(true);
    }

    /// <summary>One line for each copied kit: its commit, and how many files changed in the engine and in the game.</summary>
    public string Tell()
    {
        StringBuilder text = new StringBuilder();
        text.AppendLine("Kit           Copied at  Changed in the engine  Changed here");
        foreach (string kit in _kits.Names)
        {
            string? commit = FindCommit(kit);
            if (commit is null)
            {
                continue;
            }

            Write(kit, commit);
            string engine = Count("a", "b", kit);
            string here = Count("a", _game.Root, kit);
            text.Append(kit.PadRight(14));
            text.Append(commit.AsSpan(0, 8));
            text.Append("   ");
            text.Append(engine.PadRight(23));
            text.AppendLine(here);
        }

        return text.ToString();
    }

    /// <summary>What changed in the engine's kit since it was copied, as a patch for the game's copy.</summary>
    public string Tell(string kit)
    {
        string? commit = FindCommit(kit);
        if (commit is null)
        {
            throw new InvalidOperationException("Source/" + kit + " is no copied kit: its project names no " + KitCopier.CommitProperty + ".");
        }

        Write(kit, commit);
        return Compare("--patch", "a", "b", kit);
    }

    private string? FindCommit(string kit)
    {
        string project = _game.GetModuleProject(kit);
        if (!File.Exists(project))
        {
            return null;
        }

        XDocument document = XDocument.Load(project);
        foreach (XElement property in document.Descendants(KitCopier.CommitProperty))
        {
            return property.Value.Trim();
        }

        return null;
    }

    /// <summary>Writes the kit as it was copied into the work folder's <c>a</c>, and as the engine has it now into <c>b</c>.</summary>
    private void Write(string kit, string commit)
    {
        string old = Path.Combine(_work.FullName, commit);
        if (!Directory.Exists(old))
        {
            Extract(commit, old);
        }

        KitCatalog oldKits = new KitCatalog(old);
        string? was = oldKits.FindFolder(kit);
        if (was is not null)
        {
            string a = Path.Combine(_work.FullName, "a", "Source", kit);
            KitCopier copier = new KitCopier(oldKits);
            copier.Write(was, a, _game.Name, commit);
        }

        string b = Path.Combine(_work.FullName, "b", "Source", kit);
        KitCopier newCopier = new KitCopier(_kits);
        newCopier.Write(_kits.FindFolder(kit)!, b, _game.Name, commit);
    }

    private void Extract(string commit, string folder)
    {
        string archive = folder + ".zip";
        string[] arguments = new string[] { "archive", "--format=zip", "--output=" + archive, commit, "Source/Kits" };
        if (GitCommand.Run(_kits.Engine, 0, arguments) is null)
        {
            // A clone made after the branch was squashed into main doesn't hold the commit, but GitHub still gives it.
            GitCommand.Run(_kits.Engine, 0, "fetch", "origin", commit);
            if (GitCommand.Run(_kits.Engine, 0, arguments) is null)
            {
                throw new InvalidOperationException("The engine's repository has no commit " + commit + ".");
            }
        }

        ZipFile.ExtractToDirectory(archive, folder);
    }

    private string Count(string from, string to, string kit)
    {
        string changes = Compare("--numstat", from, to, kit);
        int count = 0;
        foreach (string line in changes.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            // A file whose line ends alone differ has no line added or taken out.
            if (!line.StartsWith("0\t0\t", StringComparison.Ordinal))
            {
                count++;
            }
        }

        if (count == 0)
        {
            return "nothing";
        }

        string number = count.ToString(CultureInfo.InvariantCulture);
        if (count == 1)
        {
            return number + " file";
        }

        return number + " files";
    }

    private string Compare(string kind, string from, string to, string kit)
    {
        string module = "Source/" + kit;
        string? changes = GitCommand.Run(_work.FullName, 1, "diff", "--no-index", "--no-prefix", "--no-renames", "--ignore-cr-at-eol", kind, from + "/" + module, to + "/" + module);
        if (changes is null)
        {
            throw new InvalidOperationException("git could not compare " + module + ".");
        }

        return changes;
    }
}
