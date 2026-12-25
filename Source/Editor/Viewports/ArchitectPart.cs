using Avalonia;
using Avalonia.Media;

using Straylight.Editor.Core.Architect;

namespace Straylight.Editor.Viewports;

/// <summary>One line of the Parts list: the building, a room, a wall, an opening, a pillar, stairs, an elevator, a hole or a roof, indented under the building.</summary>
public sealed class ArchitectPart
{
    private const double Indent = 14;

    public ArchitectPart(PlanPartType type, int id, string name, string kind, int depth)
    {
        Type = type;
        Id = id;
        Name = name;
        Kind = kind;
        Depth = depth;
    }

    public PlanPartType Type { get; }

    public int Id { get; }

    public string Name { get; }

    public string Kind { get; }

    public int Depth { get; }

    public Thickness Margin
    {
        get { return new Thickness(Depth * Indent, 0, 0, 0); }
    }

    public Geometry Icon
    {
        get
        {
            if (Type == PlanPartType.Room)
            {
                return LucideIcons.Grid;
            }

            if (Type == PlanPartType.Wall)
            {
                return LucideIcons.Wall;
            }

            if (Type == PlanPartType.Opening)
            {
                return LucideIcons.Door;
            }

            if (Type == PlanPartType.Pillar)
            {
                return LucideIcons.Pillar;
            }

            if (Type == PlanPartType.Stairs)
            {
                return LucideIcons.Steps;
            }

            if (Type == PlanPartType.Elevator)
            {
                return LucideIcons.Elevator;
            }

            if (Type == PlanPartType.Hole)
            {
                return LucideIcons.GroundHole;
            }

            if (Type == PlanPartType.Roof)
            {
                return LucideIcons.Roof;
            }

            return LucideIcons.Building;
        }
    }

    /// <summary>Whether the line shows the same part under the same name.</summary>
    public bool Matches(ArchitectPart other)
    {
        return other.Type == Type && other.Id == Id && other.Name == Name && other.Kind == Kind;
    }
}
