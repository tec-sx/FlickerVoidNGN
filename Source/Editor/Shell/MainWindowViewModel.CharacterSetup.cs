using System.ComponentModel;

using Arch.Core;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Assets.Characters;
using FlickerVoid.Editor.Core.Setups;
using FlickerVoid.Editor.Core.Setups.Graphs;
using FlickerVoid.Editor.Core.Setups.Live;
using FlickerVoid.Engine.Animation.Animators;
using FlickerVoid.Engine.Animation.Graphs.Nodes;

namespace FlickerVoid.Editor;

public sealed partial class MainWindowViewModel
{
    /// <summary>The context panel's Setup tab, shown while the Character Tool's explorer has a setup chosen.</summary>
    public const int SetupTab = 8;

    /// <summary>
    /// The setup chosen in the Character Tool's explorer, edited over the viewport's left side while the character plays it live
    /// beside it, its parameters and tags held from the Setup tab; null for none.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCharacterSetup), nameof(NeedsFrames))]
    public partial SetupEditorViewModel? CharacterSetup { get; private set; }

    public bool HasCharacterSetup => CharacterSetup is not null;

    public bool ShowsSetup => _contextTabs.Contains(SetupTab);

    /// <summary>Plays the setup the explorer chose on the character and shows its editor beside it, or takes them away.</summary>
    private void ShowCharacterSetup()
    {
        string? path = Character?.SetupPath;
        StopCharacterSetup();
        if (Character is not { } tool || path is null || Viewport.Creator is not { } creator)
        {
            return;
        }

        World world = Viewport.Scene.Game.World;
        Entity body = creator.Root;
        if (world.Has<Animator>(body))
        {
            world.Remove<Animator>(body);
        }

        Animator animator = new() { Character = tool.Document.Path, Setup = path, MeasureMotion = false };
        world.Add(body, animator);
        BodyLiveCharacters characters = new(Viewport.Scene, body, tool.Name);
        if (CreateSetupEditor(path, characters) is not { } editor)
        {
            world.Remove<Animator>(body);
            return;
        }

        editor.IsBesideCharacter = true;
        editor.Graph.PropertyChanged += HandleCharacterSetupGraphChanged;
        CharacterSetup = editor;
        editor.Live.Refresh();
        editor.Live.IsLive = editor.Live.CanGoLive;
        Viewport.IsBesideGraph = true;
        ShowContext(SetupTab);
    }

    /// <summary>Takes the setup's editor away and lets the character go back to its take.</summary>
    private void StopCharacterSetup()
    {
        if (CharacterSetup is not { } editor)
        {
            return;
        }

        editor.Live.IsLive = false;
        editor.Graph.PropertyChanged -= HandleCharacterSetupGraphChanged;
        CharacterSetup = null;
        HideContext(SetupTab);
        Viewport.IsBesideGraph = HasBlendSpace;
        if (Viewport.Creator is not { } creator)
        {
            return;
        }

        World world = Viewport.Scene.Game.World;
        if (world.IsAlive(creator.Root) && world.TryGet(creator.Root, out Animator playing) && playing.Setup == editor.Path)
        {
            world.Remove<Animator>(creator.Root);
        }
    }

    /// <summary>A node chosen in the setup's graph opens the section of the character it reads, such as IK for a look node.</summary>
    private void HandleCharacterSetupGraphChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SetupGraphViewModel.Selected) || sender is not SetupGraphViewModel graph || Character is not { } tool)
        {
            return;
        }

        if (graph.Selected?.Node is not { } node || CharacterNodeCategories.Find(node) is not { } category)
        {
            return;
        }

        tool.Category = category;
        SideTab = CharacterTab;
        if (node is JiggleNode jiggle && tool.Jiggle.Chains.FirstOrDefault(row => row.Name == jiggle.Chain) is { } chain)
        {
            tool.Jiggle.Selected = chain;
        }

        if (node is LimbIkNode limbIk && tool.Ik.Limbs.FirstOrDefault(row => row.Name == limbIk.Limb) is { } limb)
        {
            tool.Ik.SelectedLimb = limb;
        }
    }
}
