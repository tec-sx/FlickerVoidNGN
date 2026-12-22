using CommunityToolkit.Mvvm.ComponentModel;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Extensions.Gameplay.Character.Styles;

using Straylight.Editor.Core.Characters;
using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

namespace Straylight.Editor.Assets.Characters;

/// <summary>
/// The nodes of the setup the character plays beside its tool, by the section of the Character tab each reads: a section's header
/// names them, one no node reads is dimmed and offers its node, and a node naming a limb or chain the character has not is marked.
/// </summary>
public sealed partial class CharacterSetupNodes : ObservableObject
{
    private readonly CharacterDocument _document;
    private readonly CharacterIkViewModel _ik;
    private readonly CharacterJiggleViewModel _jiggle;
    private IReadOnlyList<GraphNode>? _nodes;

    public CharacterSetupNodes(CharacterDocument document, CharacterIkViewModel ik, CharacterJiggleViewModel jiggle)
    {
        _document = document;
        _ik = ik;
        _jiggle = jiggle;
        Limbs = new CharacterSectionNodes(CharacterSetupSection.Limbs, Choose, Add);
        Look = new CharacterSectionNodes(CharacterSetupSection.Look, Choose, Add);
        Feet = new CharacterSectionNodes(CharacterSetupSection.Feet, Choose, Add);
        Chains = new CharacterSectionNodes(CharacterSetupSection.Chains, Choose, Add);
        Impulses = new CharacterSectionNodes(CharacterSetupSection.Impulses, Choose, Add);
        document.Changed += Refresh;
    }

    /// <summary>Told the id of a node chosen by its name.</summary>
    public event Action<string>? Chosen;

    /// <summary>Told the type of a node to add to the setup, with what fills its settings.</summary>
    public event Action<string, Action<GraphNode>?>? Adding;

    /// <summary>Told when what is lit changed.</summary>
    public event Action? LitChanged;

    public bool HasSetup => _nodes is not null;

    /// <summary>What the pointer is over, lit in the graph, on the sections and on the bones; null for nothing.</summary>
    public CharacterLight? Lit { get; private set; }

    public CharacterSectionNodes Limbs { get; }

    public CharacterSectionNodes Look { get; }

    public CharacterSectionNodes Feet { get; }

    public CharacterSectionNodes Chains { get; }

    public CharacterSectionNodes Impulses { get; }

    /// <summary>What the node names that the character has not, such as <c>No limb Arm.Right</c>; empty for nothing.</summary>
    public static string FindMissing(GraphNode node, CharacterFile file)
    {
        switch (node)
        {
            case LimbIkNode limbIk:
                return FindLimb(limbIk.Limb, file);
            case LocomotionStyleNode style:
                string left = FindLimb(style.LeftArm, file);
                return left.Length > 0 ? left : FindLimb(style.RightArm, file);
            case JiggleNode jiggle when jiggle.Chain.Length == 0:
                return "No chain";
            case JiggleNode jiggle when !file.Jiggle.ContainsKey(jiggle.Chain):
                return $"No chain {jiggle.Chain}";
            case FeetNode when file.Ik.Feet.Left.Length == 0 && file.Ik.Feet.Right.Length == 0:
                return "No feet";
            case ImpulseNode when file.Impulses.Count == 0:
                return "No impulses";
            default:
                return "";
        }
    }

    /// <summary>The section the node reads, or null for a node reading none.</summary>
    public static CharacterSetupSection? FindSection(GraphNode node)
    {
        if (node is LimbIkNode || node is LocomotionStyleNode)
        {
            return CharacterSetupSection.Limbs;
        }

        if (node is LookNode)
        {
            return CharacterSetupSection.Look;
        }

        if (node is FeetNode)
        {
            return CharacterSetupSection.Feet;
        }

        if (node is JiggleNode)
        {
            return CharacterSetupSection.Chains;
        }

        if (node is ImpulseNode)
        {
            return CharacterSetupSection.Impulses;
        }

        return null;
    }

    /// <summary>The section the node reads and the limbs or chains of it the node names; null for a node reading none.</summary>
    public static CharacterLight? FindLight(GraphNode node)
    {
        if (FindSection(node) is not { } section)
        {
            return null;
        }

        string[] names = node switch
        {
            LimbIkNode limbIk => [limbIk.Limb],
            LocomotionStyleNode style => [style.LeftArm, style.RightArm],
            JiggleNode jiggle => [jiggle.Chain],
            _ => [],
        };
        return new CharacterLight(section, names);
    }

    /// <summary>Lights what the pointer is over, or nothing.</summary>
    public void Light(CharacterLight? light)
    {
        if (Equals(light, Lit))
        {
            return;
        }

        Lit = light;
        Refresh();
        OnPropertyChanged(nameof(Lit));
        LitChanged?.Invoke();
    }

    /// <summary>Whether the light falls on the node: it reads the lit section and names what is lit, or the whole section is lit.</summary>
    public bool IsLit(GraphNode node)
    {
        if (Lit is not { } light || FindLight(node) is not { } own || own.Section != light.Section)
        {
            return false;
        }

        return own.Names.Count == 0 || own.Names.Any(light.Covers);
    }

    /// <summary>Shows the setup's nodes on the sections they read.</summary>
    public void Show(IReadOnlyList<GraphNode> nodes)
    {
        _nodes = nodes;
        Refresh();
    }

    /// <summary>Shows no setup.</summary>
    public void Clear()
    {
        _nodes = null;
        Refresh();
    }

    private void Choose(string id) => Chosen?.Invoke(id);

    private void Add(CharacterSetupSection section)
    {
        switch (section)
        {
            case CharacterSetupSection.Limbs:
                string limb = _ik.SelectedLimb?.Name ?? _ik.Limbs.FirstOrDefault()?.Name ?? "";
                Adding?.Invoke("limbIk", node => ((LimbIkNode)node).Limb = limb);
                break;
            case CharacterSetupSection.Look:
                Adding?.Invoke("look", null);
                break;
            case CharacterSetupSection.Feet:
                Adding?.Invoke("feet", null);
                break;
            case CharacterSetupSection.Chains:
                string chain = _jiggle.Selected?.Name ?? _jiggle.Chains.FirstOrDefault()?.Name ?? "";
                Adding?.Invoke("jiggle", node => ((JiggleNode)node).Chain = chain);
                break;
            case CharacterSetupSection.Impulses:
                Adding?.Invoke("impulse", null);
                break;
            default:
                break;
        }
    }

    private static string FindLimb(string limb, CharacterFile file)
    {
        if (limb.Length == 0)
        {
            return "No limb";
        }

        return file.Ik.Limbs.ContainsKey(limb) ? "" : $"No limb {limb}";
    }

    private void Refresh()
    {
        Dictionary<CharacterSetupSection, List<CharacterNodeLink>> links = [];
        foreach (GraphNode node in _nodes ?? [])
        {
            if (FindSection(node) is not { } section)
            {
                continue;
            }

            string problem = FindMissing(node, _document.File);
            bool lit = IsLit(node);
            CharacterNodeLink link = new(node.Id, problem, lit);
            if (!links.TryGetValue(section, out List<CharacterNodeLink>? list))
            {
                list = [];
                links[section] = list;
            }

            list.Add(link);
        }

        foreach (CharacterSectionNodes shown in (CharacterSectionNodes[])[Limbs, Look, Feet, Chains, Impulses])
        {
            IReadOnlyList<CharacterNodeLink> found = links.GetValueOrDefault(shown.Section) ?? [];
            shown.Show(HasSetup, found, Lit);
        }

        OnPropertyChanged(nameof(HasSetup));
    }
}
