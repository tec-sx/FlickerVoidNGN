using System;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Scenes;
using Straylight.Extensions.Architect;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Entities;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Architect;

/// <content>The storey the tools work on: going from one to another, and adding, copying and taking out storeys, each one undo step.</content>
public sealed partial class ArchitectMode
{
    private bool _cutsLikeGame;

    private int _storeyId;

    /// <summary>The place of the storey the tools work on, 0 the lowest.</summary>
    public int StoreyIndex { get; private set; }

    /// <summary>Goes to the storey at the place: the tools work on it, and what is over it is not drawn.</summary>
    public void ChooseStorey(int index)
    {
        int wanted = Math.Clamp(index, 0, _plan.Storeys.Count - 1);
        if (wanted == StoreyIndex && _plan.Storeys[wanted].Id == _storeyId)
        {
            return;
        }

        CancelDrag();
        GoTo(wanted);
        Reported?.Invoke(_plan.GetName(wanted) + ".");
    }

    public void StepStorey(int by)
    {
        ChooseStorey(StoreyIndex + by);
    }

    /// <summary>Puts a storey of the same outside walls on this one and goes there; the roof goes up with it.</summary>
    public void AddStorey()
    {
        if (!HasRoomForStorey())
        {
            return;
        }

        CancelDrag();
        int added = PlanStoreys.AddAbove(_plan, StoreyIndex);
        WriteStep("Add a storey");
        GoTo(added);
        Reported?.Invoke("Added " + _plan.GetName(added) + ".");
    }

    public void AddCellar()
    {
        if (!HasRoomForStorey())
        {
            return;
        }

        CancelDrag();
        int added = PlanStoreys.AddCellar(_plan);
        WriteStep("Add a cellar");
        GoTo(added);
        Reported?.Invoke("Added " + _plan.GetName(added) + ".");
    }

    /// <summary>Puts a copy of this storey on it, with doors and windows of its own from the same templates.</summary>
    public void CopyStorey()
    {
        if (!HasRoomForStorey())
        {
            return;
        }

        CancelDrag();
        string problem;
        string text = WritePlan(_plan);
        BuildingPlan? other = ReadPlan(text, out problem);
        if (other is null)
        {
            Refused?.Invoke(problem);
            return;
        }

        bool stairs = Storey.Stairs.Count > 0 && StoreyIndex + 1 == _plan.Storeys.Count;
        PlanStorey copy = other.Storeys[StoreyIndex];
        History.BeginGroup("Copy the storey");
        for (int i = 0; i < copy.Openings.Count; i++)
        {
            CopyFitting(copy.Openings[i]);
        }

        int added = PlanStoreys.AddCopy(_plan, StoreyIndex, copy);
        Write();
        History.EndGroup();
        GoTo(added);
        string done = "Added " + _plan.GetName(added) + ".";
        if (stairs)
        {
            done += " Its stairs were left out: there is nothing above.";
        }

        Reported?.Invoke(done);
    }

    /// <summary>Takes this storey out with its doors and windows; the last one is kept.</summary>
    public void DeleteStorey()
    {
        if (_plan.Storeys.Count == 1)
        {
            Refused?.Invoke("A building keeps one storey.");
            return;
        }

        CancelDrag();
        PlanStorey gone = Storey;
        string name = _plan.GetName(StoreyIndex);
        int index = StoreyIndex;
        History.BeginGroup("Delete " + name);
        PlanStoreys.Remove(_plan, index);
        StoreyIndex = Math.Max(index - 1, 0);
        _storeyId = _plan.Storeys[StoreyIndex].Id;
        Write();
        for (int i = 0; i < gone.Openings.Count; i++)
        {
            DestroyFitting(gone.Openings[i]);
        }

        History.EndGroup();
        GoTo(StoreyIndex);
        Reported?.Invoke("Deleted " + name + ".");
    }

    /// <summary>Names the storey; an empty name gives it back the one the building makes.</summary>
    public void RenameStorey(string name)
    {
        string wanted = name.Trim();
        if (wanted == Storey.Name || (Storey.Name.Length == 0 && wanted == _plan.GetName(StoreyIndex)))
        {
            return;
        }

        Storey.Name = wanted;
        Apply("Rename the storey");
    }

    private bool HasRoomForStorey()
    {
        if (_plan.Storeys.Count < PlanJson.MostStoreys)
        {
            return true;
        }

        Refused?.Invoke("A building has 16 storeys at most.");
        return false;
    }

    private void GoTo(int index)
    {
        StoreyIndex = index;
        _storeyId = _plan.Storeys[index].Id;
        _hover = PlanPick.None;
        _hasWallStart = false;
        Select(PlanPartType.None, -1);
    }

    private void WriteStep(string name)
    {
        History.BeginGroup(name);
        Write();
        History.EndGroup();
    }

    // After an undo the storey may be gone or moved: the same one again, else the one at its place.
    private void KeepStorey()
    {
        int index = _plan.IndexOf(_storeyId);
        if (index < 0)
        {
            index = Math.Clamp(StoreyIndex, 0, _plan.Storeys.Count - 1);
        }

        StoreyIndex = index;
        _storeyId = _plan.Storeys[index].Id;
        ShowStorey();
    }

    // The building is drawn up to the storey worked on, and whole while its roof is.
    private void ShowStorey()
    {
        // A roof is worked on with the whole house shown, so what the game would open is closed for it.
        if (_tool == ArchitectToolType.Roof || SelectedType == PlanPartType.Roof)
        {
            _cutsLikeGame = false;
            ShowUpTo(-1);
            return;
        }

        ShowUpTo(_storeyId);
    }

    /// <summary>Whether the house shows as the game opens it for somebody on the storey, in place of all of it up to the storey.</summary>
    public bool CutsLikeGame
    {
        get { return _cutsLikeGame; }
        set
        {
            if (value && _tool == ArchitectToolType.Roof)
            {
                Tool = ArchitectToolType.Select;
            }

            if (value && SelectedType == PlanPartType.Roof)
            {
                Select(PlanPartType.None, -1);
            }

            _cutsLikeGame = value;
            ShowStorey();
            Changed?.Invoke();
        }
    }

    // The storey is an id, -1 for the whole building; what the game cuts follows the storey's place.
    private void ShowUpTo(int storey)
    {
        ArchitectExtension? extension;
        _scene.Game.Modules.TryGet(out extension);
        if (extension is null)
        {
            return;
        }

        bool cuts = _cutsLikeGame && storey >= 0;
        if (cuts)
        {
            storey = -1;
        }

        EntityId id = EntityId.Parse(_building.Id);
        Straylight.Framework.Entities.Entity building = _scene.Game.Names.Find(id);
        if (!building.IsNone && extension.Buildings.Has(building))
        {
            extension.Buildings.ShowUpTo(building, storey);
            if (cuts)
            {
                extension.View.Show(building, StoreyIndex);
            }
            else
            {
                extension.View.Show(Straylight.Framework.Entities.Entity.None, -1);
            }
        }
    }

    private void CopyFitting(PlanOpening opening)
    {
        if (opening.Fitting.IsNone)
        {
            return;
        }

        string id = opening.Fitting.ToString();
        Entity? fitting = _scene.FindById(id);
        opening.Fitting = EntityId.None;
        JsonNode? template = null;
        if (fitting is not null)
        {
            template = fitting.Entry[EditorScene.TemplateKey];
        }

        if (template is null)
        {
            return;
        }

        string kind = fitting!.Name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' ');
        JsonObject entry = new JsonObject();
        entry[Entity.NameKey] = NextFittingName(kind);
        entry[EditorScene.TemplateKey] = template.DeepClone();
        Entity placed = _scene.AddEntity(entry);
        _scene.SetParent(placed, _building);
        opening.Fitting = EntityId.Parse(placed.Id);
    }
}
