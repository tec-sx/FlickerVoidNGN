using System.ComponentModel;

using Arch.Core;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EditorLegacy.Assets.Characters;
using FlickerVoid.EditorLegacy.Core.Characters;
using FlickerVoid.EditorLegacy.Core.Setups;
using FlickerVoid.EditorLegacy.Core.Setups.Graphs;
using FlickerVoid.EditorLegacy.Core.Setups.Live;
using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

namespace FlickerVoid.EditorLegacy;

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

    /// <summary>The Character Tool whose sections name the nodes of the setup played beside it.</summary>
    private CharacterToolViewModel? _setupTool;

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
        _setupTool = tool;
        editor.Graph.Changed += ShowCharacterSetupNodes;
        tool.Nodes.Chosen += HandleCharacterNodeChosen;
        tool.Nodes.Adding += HandleCharacterNodeAdding;
        tool.Document.Changed += MarkCharacterSetupProblems;
        editor.Graph.MarkProblems(node => CharacterSetupNodes.FindMissing(node, tool.Document.File));
        editor.Graph.LightNodes(tool.Nodes.IsLit);
        ShowCharacterSetupNodes();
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
        editor.Graph.Changed -= ShowCharacterSetupNodes;
        if (_setupTool is { } tool)
        {
            tool.Nodes.Chosen -= HandleCharacterNodeChosen;
            tool.Nodes.Adding -= HandleCharacterNodeAdding;
            tool.Document.Changed -= MarkCharacterSetupProblems;
            tool.Nodes.Clear();
            _setupTool = null;
        }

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

    /// <summary>
    /// A node chosen in the setup's graph opens the section of the character it reads, such as IK for a look node; one under the pointer
    /// lights that section and its bones.
    /// </summary>
    private void HandleCharacterSetupGraphChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SetupGraphViewModel.Hovered) && sender is SetupGraphViewModel hovered && Character is { } lit)
        {
            CharacterLight? light = hovered.Hovered is { } over ? CharacterSetupNodes.FindLight(over.Node) : null;
            lit.Nodes.Light(light);
            return;
        }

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

    /// <summary>Names the setup's nodes on the sections of the character they read.</summary>
    private void ShowCharacterSetupNodes()
    {
        if (CharacterSetup is { } editor && _setupTool is { } tool)
        {
            tool.Nodes.Show([.. editor.Graph.Nodes.Select(static node => node.Node)]);
        }
    }

    /// <summary>Lights the setup's nodes what the pointer is over falls on.</summary>
    private void LightCharacterSetupNodes()
    {
        if (CharacterSetup is { } editor && _setupTool is { } tool)
        {
            editor.Graph.LightNodes(tool.Nodes.IsLit);
        }
    }

    /// <summary>Marks again the nodes naming what the character has not, after its file changed.</summary>
    private void MarkCharacterSetupProblems()
    {
        if (CharacterSetup is { } editor && _setupTool is { } tool)
        {
            editor.Graph.MarkProblems(node => CharacterSetupNodes.FindMissing(node, tool.Document.File));
        }
    }

    /// <summary>A node's name on a section selects the node in the setup's graph.</summary>
    private void HandleCharacterNodeChosen(string id)
    {
        if (CharacterSetup is { } editor)
        {
            SetupGraphNode? node = editor.Graph.Find(id);
            editor.Graph.Select(node);
        }
    }

    /// <summary>A section no node reads adds its node to the setup, on the wire into the output.</summary>
    private void HandleCharacterNodeAdding(string type, Action<GraphNode>? set) => CharacterSetup?.Graph.AddBeforeOutput(type, set);

    /// <summary>Shows the setup beside the character again after an undo or redo changed its file, on the same page, view and side tab.</summary>
    private void ReshowCharacterSetup(string fullPath)
    {
        if (CharacterSetup is not { } setup || !IsPath(setup.Path, fullPath))
        {
            return;
        }

        SetupView view = setup.View;
        int side = SideTab;
        ShowCharacterSetup();
        if (CharacterSetup is { } shown)
        {
            shown.View = view;
            shown.Graph.View.ShowAs(setup.Graph.View);
            shown.States.View.ShowAs(setup.States.View);
        }

        SideTab = side;
    }
}
