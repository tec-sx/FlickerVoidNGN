namespace Straylight.Tools.Project.Tests;

/// <summary>
/// An engine of two kits, Quests and Perks, which needs it, kept in git, and beside it a game named Harbour with no module but its
/// own Game, all under a new temporary folder that is deleted when disposed.
/// </summary>
internal sealed class KitTestsBuilder : IDisposable
{
    public const string QuestsKit = "Engine/Source/Kits/Narrative/Quests/QuestsKit.cs";

    private readonly string _root = Directory.CreateTempSubdirectory("straylight-tests-").FullName;

    public KitTestsBuilder()
    {
        Write("Engine/Source/Kits/Narrative/Quests/Straylight.Kits.Quests.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="../../../Framework/Root/Straylight.Framework.csproj" />
              </ItemGroup>
              <Import Project="../../../Straylight.Views.targets" />
            </Project>
            """);
        Write(QuestsKit, """
            using Straylight.Framework;

            namespace Straylight.Kits.Quests;

            public sealed class QuestsKit : GameModule
            {
                public const int Most = 4;

                public const int Least = 1;

                public const int Kept = 2;

                public const int Shown = 3;
            }
            """);
        Write("Engine/Source/Kits/Narrative/Quests/Content/Mark.slmat", "{ \"note\": \"Straylight.Kits.Quests\" }");
        Write("Engine/Source/Kits/Protagonist/Perks/Straylight.Kits.Perks.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="../../Narrative/Quests/Straylight.Kits.Quests.csproj" />
              </ItemGroup>
            </Project>
            """);
        Write("Engine/Source/Kits/Protagonist/Perks/PerksKit.cs", "using Straylight.Kits.Quests;\n\nnamespace Straylight.Kits.Perks;\n");
        Write("Harbour/Source/Game/Harbour.Game.csproj", "<Project />");
        Git("init", "--quiet");
        Commit();
    }

    public ProjectCatalog Kits
    {
        get
        {
            return new ProjectCatalog(Path.Combine(_root, "Engine"), ProjectCatalog.Kits);
        }
    }

    public GameFolder Game
    {
        get
        {
            return GameFolder.Find(Path.Combine(_root, "Harbour"))!;
        }
    }

    public string GetPath(string path)
    {
        return Path.Combine(_root, path);
    }

    public string Read(string path)
    {
        return File.ReadAllText(GetPath(path));
    }

    public void Write(string path, string text)
    {
        string full = GetPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    public void Replace(string path, string old, string text)
    {
        string changed = Read(path).Replace(old, text, StringComparison.Ordinal);
        Write(path, changed);
    }

    /// <summary>Copies the kit into the game; gives the names of all that were copied.</summary>
    public List<string> Copy(string kit)
    {
        KitCopier copier = new KitCopier(Kits);
        List<string> copied = new List<string>();
        copier.Copy(Game, kit, copied);
        return copied;
    }

    /// <summary>Commits the engine as it is; gives the commit.</summary>
    public string Commit()
    {
        Git("add", "--all");
        Git("-c", "user.name=Test", "-c", "user.email=test@example.com", "-c", "commit.gpgsign=false", "commit", "--quiet", "--allow-empty", "--message", "Kits");
        return Git("rev-parse", "HEAD").Trim();
    }

    /// <summary>Lays the patch on the game's files, as <c>git apply</c> does by hand.</summary>
    public void Apply(string patch)
    {
        Write("Harbour/kit.patch", patch);
        GitCommand.Run(GetPath("Harbour"), 0, "apply", "--ignore-whitespace", "kit.patch").Should().NotBeNull();
    }

    public void Dispose()
    {
        // Git writes its objects read-only, which Windows doesn't delete.
        foreach (string file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_root, true);
    }

    private string Git(params string[] arguments)
    {
        string? output = GitCommand.Run(GetPath("Engine"), 0, arguments);
        output.Should().NotBeNull();
        return output!;
    }
}
