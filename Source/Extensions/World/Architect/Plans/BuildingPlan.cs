using System.Collections.Generic;
using System.Globalization;

namespace Straylight.Extensions.Architect.Plans;

/// <summary>
/// A building as its scene row keeps it: the walls' and floors' thickness, the parts' material, its storeys from the lowest up, each a
/// plan standing on the one before, the lifts through them, the roofs, and what it does to the ground. It is all that is saved; the
/// parts are made from it. Pattern: the plan is the model, the parts a view of it.
/// </summary>
public sealed class BuildingPlan
{
    public float Wall = 0.3f;
    public float Floor = 0.2f;

    /// <summary>The material of the outside, and of every part no other is named for; empty for the default.</summary>
    public string Material = string.Empty;

    /// <summary>The material of the walls' room sides, of the walls between rooms and of the ceilings; empty for <see cref="Material"/>.</summary>
    public string InsideMaterial = string.Empty;

    /// <summary>The material of the floors and the stairs; empty for <see cref="Material"/>.</summary>
    public string FloorMaterial = string.Empty;

    /// <summary>The material of the doors, the frames and the rails; empty for <see cref="Material"/>.</summary>
    public string TrimMaterial = string.Empty;
    public readonly List<PlanStorey> Storeys = new List<PlanStorey>();
    public readonly List<PlanElevator> Elevators = new List<PlanElevator>();
    public readonly List<PlanRoof> Roofs = new List<PlanRoof>();
    public readonly PlanSite Site = new PlanSite();

    /// <summary>The material named, or the building's own for none.</summary>
    public string GetMaterial(string named)
    {
        if (named.Length > 0)
        {
            return named;
        }

        return Material;
    }

    /// <summary>The storey's place among them, or -1 when none has the id.</summary>
    public int IndexOf(int storey)
    {
        for (int i = 0; i < Storeys.Count; i++)
        {
            if (Storeys[i].Id == storey)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The place of the ground storey: the lowest that does not lie under the ground, or the top one of a building all under it.</summary>
    public int GetGround()
    {
        for (int i = 0; i < Storeys.Count; i++)
        {
            if (Storeys[i].Level >= -0.01f)
            {
                return i;
            }
        }

        return Storeys.Count - 1;
    }

    /// <summary>What a storey is called: its own name, else Ground, Storey 1 and up, Cellar and down.</summary>
    public string GetName(int index)
    {
        if (Storeys[index].Name.Length > 0)
        {
            return Storeys[index].Name;
        }

        int over = index - GetGround();
        if (over == 0)
        {
            return "Ground";
        }

        if (over > 0)
        {
            return "Storey " + over.ToString(CultureInfo.InvariantCulture);
        }

        if (over == -1)
        {
            return "Cellar";
        }

        int down = -over;
        return "Cellar " + down.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The storey whose name, its own or made, is the text; -1 when none is.</summary>
    public int FindStorey(string name)
    {
        for (int i = 0; i < Storeys.Count; i++)
        {
            if (GetName(i) == name)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The height the storey's floor stands at on the one before it: its walls' top and a floor's thickness over that.</summary>
    public float GetStacked(int index)
    {
        PlanStorey under = Storeys[index - 1];
        return under.Level + under.Height + Floor;
    }

    /// <summary>Stands every storey on the one before it, the lowest where it is.</summary>
    public void Stack()
    {
        for (int i = 1; i < Storeys.Count; i++)
        {
            Storeys[i].Level = GetStacked(i);
        }
    }

    public PlanElevator? FindElevator(int id)
    {
        for (int i = 0; i < Elevators.Count; i++)
        {
            if (Elevators[i].Id == id)
            {
                return Elevators[i];
            }
        }

        return null;
    }

    public PlanRoof? FindRoof(int id)
    {
        for (int i = 0; i < Roofs.Count; i++)
        {
            if (Roofs[i].Id == id)
            {
                return Roofs[i];
            }
        }

        return null;
    }

    /// <summary>A wall's thickness: its own, or the building's.</summary>
    public float GetThickness(PlanWall wall)
    {
        if (wall.Thickness > 0)
        {
            return wall.Thickness;
        }

        return Wall;
    }

    /// <summary>A wall's height above its storey's floor: its own, or the storey's.</summary>
    public static float GetHeight(PlanStorey storey, PlanWall wall)
    {
        if (wall.Height > 0)
        {
            return wall.Height;
        }

        return storey.Height;
    }
}
